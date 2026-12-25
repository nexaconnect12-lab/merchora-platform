using Merchora.Application;
using Merchora.Domain;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;

namespace Merchora.Infrastructure;

public sealed class StudioFact
{
    public Guid TenantId { get; init; }
    public Guid StoreId { get; init; }
    public Guid DraftId { get; init; }
    public required string Field { get; init; }
    public required string Value { get; set; }
    public Provenance Source { get; set; }
}

public sealed class StudioDraft
{
    public string? Recognition { get; set; }
    public bool OriginalDelivered { get; set; }
    public string? PhotoOrder { get; set; }
    public int PrimaryPhoto { get; set; }
    public int PhotoRevision { get; set; }

    public int[] OrderedSlots(int count) => PhotoOrder == null
        ? Enumerable.Range(0,count).ToArray()
        : PhotoOrder.Split(',',StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
    public Guid TenantId { get; init; }
    public Guid StoreId { get; init; }
    public Guid Id { get; init; }
    public string Name { get; set; } = "";
    public bool Confirmed { get; set; }
    public int Revision { get; set; }
    public byte[]? Capture { get; set; }
    public List<StudioFact> Facts { get; } = [];
}

public sealed partial class Studio(PlatformDbContext db, IUserProfiles profiles, ICaptureSuggestions mock, IPrivateObjects objects,
    TimeProvider? clock = null) : IStudio, IOriginals
{
    private IQueryable<StoreMember> Editors(IdentityKey actor, Guid tenant, Guid store)
        => StoreAuthorization.ScopedMembers(db, actor, tenant, store).Where(m => m.CanEditProducts);

    private IQueryable<StudioDraft> Scoped(IdentityKey actor, Guid tenant, Guid store)
    {
        var editors = Editors(actor, tenant, store);
        return db.Set<StudioDraft>().Where(d => d.TenantId == tenant && d.StoreId == store && editors.Any());
    }

    // Saved drafts require a name. Field uniqueness and identifier syntax are enforced on write.
    // Project presence and confirmation only, never fact values or image bytes.
    private IQueryable<DraftSummary> Summaries(IQueryable<StudioDraft> drafts)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        return drafts.Select(d => new
        {
            d.Id, d.Name, d.Revision, d.Confirmed, HasPreview = d.Capture != null,
            PhotoHead = db.Set<PhotoVersion>().Where(v => v.TenantId == d.TenantId && v.StoreId == d.StoreId &&
                v.DraftId == d.Id).Max(v => (int?)v.Number) ?? 0,
            Method = db.Set<PhotoVersion>().Where(v => v.TenantId == d.TenantId && v.StoreId == d.StoreId &&
                v.DraftId == d.Id).OrderByDescending(v => v.Number).Select(v => v.Method).FirstOrDefault(),
            ApprovedPhoto = db.Set<PhotoApproval>().Where(a => a.TenantId == d.TenantId && a.StoreId == d.StoreId &&
                a.DraftId == d.Id).Max(a => (int?)a.Number) ?? 0,
            Original = db.Set<StudioOriginal>().Any(o => o.TenantId == d.TenantId && o.StoreId == d.StoreId && o.DraftId == d.Id),
            d.OriginalDelivered,
            Photos = d.PhotoOrder != null ? d.PhotoOrder != "" :
                db.Set<StudioAngle>().Any(a => a.TenantId == d.TenantId && a.StoreId == d.StoreId && a.DraftId == d.Id),
            Pending = db.Set<StudioAngle>().Any(a => a.TenantId == d.TenantId && a.StoreId == d.StoreId &&
                a.DraftId == d.Id && a.Pending != null),
            Partial = db.Set<StudioBlock>().Any(b => b.TenantId == d.TenantId && b.StoreId == d.StoreId &&
                b.DraftId == d.Id && b.Expires > now),
            Recognition = d.Recognition ?? (db.Set<StudioEvidence>().Any(e => e.TenantId == d.TenantId &&
                e.StoreId == d.StoreId && e.DraftId == d.Id && (e.Origin == "Barcode" || e.Origin == "OCR" ||
                e.Origin.StartsWith("Mock "))) ? "evidence" : "none"),
            Brand = d.Facts.Any(f => f.Field == "brand"),
            Category = d.Facts.Any(f => f.Field == "category"),
            Model = d.Facts.Any(f => f.Field == "model"),
            Description = d.Facts.Any(f => f.Field == "description"),
            Identifier = d.Facts.Any(f => f.Field == "sellerSku" || f.Field == "manufacturerSku" || f.Field == "gtin"),
            Unconfirmed = d.Facts.Count(f => f.Source != Provenance.UserConfirmed) + (d.Confirmed ? 0 : 1)
        }).Select(d => new DraftSummary
        {
            Id = d.Id, Name = d.Name, Revision = d.Revision, Confirmed = d.Confirmed, HasPreview = d.HasPreview,
            PhotoHead = d.PhotoHead, ApprovedPhoto = d.ApprovedPhoto,
            ProcessingStatus = d.Method == null ? "none" : d.Method == Restoration ? "restored" :
                d.Method.StartsWith("enhance-") ? "enhanced" : d.Method.StartsWith("edge-cutout-") ? "isolated" : "processed",
            ApprovalStatus = d.PhotoHead == 0 ? "none" : d.ApprovedPhoto == d.PhotoHead ? "approved" :
                d.ApprovedPhoto > 0 ? "prior" : "pending",
            MediaStatus = d.Photos || d.Original ? "photos" : d.HasPreview ? "preview" : "none",
            TransferStatus = d.Pending ? "pending" : d.Partial ? "partial" : d.Original && !d.OriginalDelivered ?
                "original" : d.Original || d.Photos ? "stored" : "none",
            RecognitionStatus = d.Recognition,
            ReviewStatus = !d.Brand || !d.Category || !d.Model || !d.Description || !d.Identifier ?
                "missing" : d.Unconfirmed > 0 ? "confirm" : "complete",
            MissingBrand = !d.Brand, MissingCategory = !d.Category, MissingModel = !d.Model,
            MissingDescription = !d.Description, MissingIdentifier = !d.Identifier, UnconfirmedCount = d.Unconfirmed,
            Ready = d.Brand && d.Category && d.Model && d.Description && d.Identifier && d.Unconfirmed == 0
        });
    }

    public async Task<DraftSummary[]?> ReviewSelection(IdentityKey actor, Guid tenant, Guid store, GallerySelection selection, CancellationToken ct)
    {
        if (!selection.Valid) throw new ArgumentException("Invalid draft selection.");
        var requested = selection.Items!;
        var ids = requested.Select(x => x.Id).ToArray();
        // One scoped statement checks membership and projects current facts at the same snapshot.
        var rows = await Summaries(Scoped(actor, tenant, store).AsNoTracking().Where(d => ids.Contains(d.Id)))
            .ToDictionaryAsync(d => d.Id, ct);
        if (rows.Count != ids.Length) return null;
        if (requested.Any(x => rows[x.Id].Revision != x.Revision)) return [];
        return requested.Select(x => rows[x.Id]).ToArray();
    }

    public async Task<GalleryPage?> Browse(IdentityKey actor, Guid tenant, Guid store, GalleryQuery query, CancellationToken ct)
    {
        if (!query.Valid) throw new ArgumentException("Invalid gallery query.");
        if (!await Editors(actor, tenant, store).AnyAsync(ct)) return null;
        var drafts = Scoped(actor, tenant, store);
        var term = query.Search!.Trim().ToLowerInvariant();
        if (term.Length > 0) drafts = drafts.Where(d => d.Name.ToLower().Contains(term));
        if (query.Confirmed is bool confirmed) drafts = drafts.Where(d => d.Confirmed == confirmed);
        if (query.HasPreview is bool preview) drafts = drafts.Where(d => (d.Capture != null) == preview);
        var summaries = Summaries(drafts);
        if (query.Ready is bool ready) summaries = summaries.Where(d => d.Ready == ready);
        if (query.MediaStatus != null) summaries = summaries.Where(d => d.MediaStatus == query.MediaStatus);
        if (query.TransferStatus != null) summaries = summaries.Where(d => d.TransferStatus == query.TransferStatus);
        if (query.RecognitionStatus != null) summaries = summaries.Where(d => d.RecognitionStatus == query.RecognitionStatus);
        if (query.ReviewStatus != null) summaries = summaries.Where(d => d.ReviewStatus == query.ReviewStatus);
        if (query.ProcessingStatus != null) summaries = summaries.Where(d => d.ProcessingStatus == query.ProcessingStatus);
        if (query.ApprovalStatus != null) summaries = summaries.Where(d => d.ApprovalStatus == query.ApprovalStatus);
        var total = await summaries.CountAsync(ct);
        var ordered = query.Order == "nameDesc"
            ? summaries.OrderByDescending(d => d.Name)
            : summaries.OrderBy(d => d.Name);
        var items = await ordered.ThenBy(d => d.Id)
            .Skip((query.Page - 1) * GalleryQuery.PageSize).Take(GalleryQuery.PageSize)
            .ToArrayAsync(ct);
        return new(items, query.Page, total, GalleryQuery.PageSize);
    }

    public async Task<byte[]?> Preview(IdentityKey actor, Guid tenant, Guid store, Guid id, bool thumbnail, CancellationToken ct)
    {
        var rgb = await Scoped(actor, tenant, store).Where(d => d.Id == id)
            .Select(d => d.Capture).SingleOrDefaultAsync(ct);
        if (rgb is not { Length: 256 * 256 * 3 }) return null;

        // Encode only the normalized RGB capture. Original metadata never enters the gallery.
        using var bitmap = new SKBitmap(256, 256, SKColorType.Rgba8888, SKAlphaType.Opaque);
        var pixels = bitmap.GetPixelSpan();
        for (int i = 0, j = 0; i < rgb.Length; i += 3, j += 4)
        {
            pixels[j] = rgb[i];
            pixels[j + 1] = rgb[i + 1];
            pixels[j + 2] = rgb[i + 2];
            pixels[j + 3] = 255;
        }
        using var small = thumbnail ? bitmap.Resize(new SKImageInfo(128, 128), new SKSamplingOptions(SKFilterMode.Linear)) : null;
        using var png = (small ?? bitmap).Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    private DraftView View(StudioDraft d)
    {
        var facts = d.Facts.ToDictionary(f => f.Field, f => new SavedFact(f.Value, f.Source.ToString()));
        facts["name"] = new(d.Name, (d.Confirmed ? Provenance.UserConfirmed : Provenance.UserEntered).ToString());
        return new(d.Id, d.Name, d.Confirmed, d.Revision, d.Capture, mock.Suggest(d.Capture), facts, Recognition:d.Recognition);
    }

    public async Task<DraftView?> Read(IdentityKey actor, Guid tenant, Guid store, Guid id, CancellationToken ct)
    {
        var data = await Scoped(actor, tenant, store).Include(d => d.Facts).AsNoTracking().Where(d => d.Id == id)
            .Select(d => new { Draft = d, Count = db.Set<StudioAngle>().Count(a =>
                a.TenantId == tenant && a.StoreId == store && a.DraftId == d.Id), Bound = db.Set<StudioOriginal>().Any(o =>
                o.TenantId == tenant && o.StoreId == store && o.DraftId == d.Id) }).SingleOrDefaultAsync(ct);
        return data == null ? null : View(data.Draft) with { History = await History(data.Draft,ct), StorageEnabled = objects.Enabled, OriginalBound = data.Bound, AngleCount = data.Draft.OrderedSlots(data.Count).Length, PrimaryPhoto = data.Draft.PrimaryPhoto };
    }

    private async Task<bool> LockEditor(IdentityKey actor, Guid tenant, Guid store, CancellationToken ct)
    {
        var profile = await profiles.FindAsync(actor, ct);
        if (profile == null) return false;
        if (db.Database.IsNpgsql())
        {
            // Serialize with grant revocation and competing creates in the same ownership order as settings.
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"TenantMembers\" WHERE \"TenantId\" = {tenant} AND \"UserProfileId\" = {profile.Id} FOR UPDATE", ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"StoreMembers\" WHERE \"TenantId\" = {tenant} AND \"StoreId\" = {store} AND \"UserProfileId\" = {profile.Id} FOR UPDATE", ct);
        }
        return await Editors(actor, tenant, store).AnyAsync(ct);
    }

    public async Task<DraftSaveResult> Save(IdentityKey actor, Guid tenant, Guid store, Guid id, SaveDraft input, CancellationToken ct)
    {
        if (!input.Valid || id == Guid.Empty) return new(false, null);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await LockEditor(actor, tenant, store, ct)) return new(false, null);
        if (input.Changes?.Any(c => c.Field == "sellerSku") == true) await LockSkuDirectory(tenant,store,ct);
        var row = await Scoped(actor, tenant, store).Include(d => d.Facts).AsTracking().SingleOrDefaultAsync(d => d.Id == id, ct);
        if ((row?.Revision ?? 0) != input.ExpectedRevision) return new(true, null);
        if (row?.Capture != null && input.Capture != null) return new(true, null);
        var draft = new ProductDraft(tenant, store);
        if (row != null)
        {
            draft.SetFact("name", new(row.Name, row.Confirmed ? Provenance.UserConfirmed : Provenance.UserEntered));
            foreach (var saved in row.Facts) draft.SetFact(saved.Field, new(saved.Value, saved.Source));
        }
        if (input.Apply(draft) is not { } fact) return new(true, null);
        // Check after authorization and revision validation, under the same store grant lock as other saves.
        foreach (var edit in input.Changes ?? [])
        {
            if (!draft.Facts.TryGetValue(edit.Field, out var identifier)) continue;
            if (edit.Field == "gtin")
            {
                var canonical = identifier.Value.PadLeft(14, '0');
                if (await db.Set<StudioFact>().AnyAsync(f => f.TenantId == tenant && f.StoreId == store &&
                    f.DraftId != id && EF.Property<string>(f, "GtinKey") == canonical, ct))
                    return new(true, null, "gtin");
                continue;
            }
            if (!edit.IsSku()) continue;
            var key = identifier.Value.ToUpperInvariant();
            if (edit.Field == "sellerSku" && await db.Set<ProductVariant>().AnyAsync(v =>
                v.TenantId == tenant && v.StoreId == store && v.SkuKey == key,ct)) return new(true,null,edit.Field);
            if (await db.Set<StudioFact>().AnyAsync(f => f.TenantId == tenant && f.StoreId == store &&
                f.Field == edit.Field && f.DraftId != id && EF.Property<string>(f, "SkuKey") == key, ct))
                return new(true, null, edit.Field);
        }
        if (row == null)
        {
            row = new() { TenantId = tenant, StoreId = store, Id = id };
            db.Add(row);
        }
        row.Capture ??= input.Capture;
        foreach (var edit in input.Changes ?? [])
        {
            var saved = row.Facts.SingleOrDefault(f => f.Field == edit.Field);
            var next = draft.Facts.GetValueOrDefault(edit.Field);
            Record(row,edit.Field,saved?.Value,next?.Value,saved?.Source == Provenance.UserConfirmed,
                next?.Source == Provenance.UserConfirmed,edit.Origin,edit.Evidence);
            if (next is not { } updated)
            {
                if (saved != null)
                {
                    row.Facts.Remove(saved);
                    db.Remove(saved);
                }
            }
            else if (saved == null)
                row.Facts.Add(new StudioFact { TenantId = tenant, StoreId = store, DraftId = id,
                    Field = edit.Field, Value = updated.Value, Source = updated.Source });
            else
            {
                saved.Value = updated.Value;
                saved.Source = updated.Source;
            }
        }
        Record(row,"name",row.Revision == 0 ? null : row.Name,fact.Value,row.Confirmed,
            fact.Source == Provenance.UserConfirmed,input.NameOrigin);
        row.Recognition = input.Recognition ?? row.Recognition;
        row.Name = fact.Value;
        row.Confirmed = fact.Source == Provenance.UserConfirmed;
        row.Revision++;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException error) when (error.InnerException is Npgsql.PostgresException
            { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation, ConstraintName: "UX_StudioFacts_StoreSku" or "UX_StudioFacts_StoreGtin" } violation)
        {
            // The unique index also protects against writers outside this transaction's lock protocol.
            return new(true, null, violation.ConstraintName == "UX_StudioFacts_StoreGtin" ? "gtin" : "sku");
        }
        var result = View(row) with { History = await History(row,ct) };
        await transaction.CommitAsync(ct);
        return new(true, result);
    }
}
