using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Merchora.Application;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

internal sealed class SourceDocument
{
    public Guid TenantId { get; init; }
    public Guid StoreId { get; init; }
    public Guid DraftId { get; init; }
    public Guid ShopId { get; init; }
    public Guid Id { get; init; }
    public Guid ObjectId { get; init; } = Guid.NewGuid();
    public required string Kind { get; init; }
    public required string Type { get; init; }
    public required byte[] Digest { get; init; }
    public int Length { get; init; }
    public DateTimeOffset Added { get; init; } = DateTimeOffset.UtcNow;
    public bool Delivered { get; set; }
    public bool Archived { get; set; }
    public int Revision { get; set; } = 1;

    public bool Matches(byte[] bytes) => bytes.Length == Length && SHA256.HashData(bytes).SequenceEqual(Digest);
}

public sealed partial class Studio : ISourceDocuments
{
    private IQueryable<SourceDocument> DocumentsFor(IdentityKey actor, Guid tenant, Guid store, Guid draft)
    {
        var permitted = Scoped(actor,tenant,store).Where(d => d.Id == draft);
        return db.Set<SourceDocument>().Where(f => f.TenantId == tenant && f.StoreId == store &&
            f.DraftId == draft && permitted.Any() && db.Set<SourceLink>().Any(l => l.TenantId == tenant &&
                l.StoreId == store && l.DraftId == draft && l.ShopId == f.ShopId));
    }

    public Task<DocumentsView?> Documents(IdentityKey actor, Guid tenant, Guid store, Guid draft, CancellationToken ct)
    {
        var enabled = objects.Enabled;
        return (from d in Scoped(actor,tenant,store).AsNoTracking()
            where d.Id == draft
            join l in db.Set<SourceLink>() on new { d.TenantId,d.StoreId,DraftId=d.Id }
                equals new { l.TenantId,l.StoreId,l.DraftId }
            join s in db.Set<SourceShop>() on new { l.TenantId,l.StoreId,l.ShopId }
                equals new { s.TenantId,s.StoreId,ShopId=s.Id }
            select new DocumentsView(d.Name,d.Revision,l.Revision,
                new ShopInfo(s.Id,s.Revision,s.Name,s.Branch,s.Country,s.Currency),enabled,
                db.Set<SourceDocument>().Where(f => f.TenantId == d.TenantId && f.StoreId == d.StoreId &&
                    f.DraftId == d.Id && f.ShopId == s.Id)
                    .OrderByDescending(f => f.Revision).ThenBy(f => f.Id)
                    .Select(f => new DocumentInfo(f.Id,f.Kind,f.Type,f.Length,f.Added,f.Delivered,f.Archived,f.Revision))
                    .ToArray())).SingleOrDefaultAsync(ct);
    }

    private async Task<OriginalResult> LockDocuments(IdentityKey actor, Guid tenant, Guid store, Guid draft,
        DocumentScope scope, CancellationToken ct)
    {
        var revision = await LockSourcing(actor,tenant,store,draft,ct);
        if (revision == null) return OriginalResult.Missing;
        if (revision != scope.DraftRevision || !await db.Set<SourceLink>().AnyAsync(l => l.TenantId == tenant &&
            l.StoreId == store && l.DraftId == draft && l.ShopId == scope.ShopId && l.Revision == scope.SourceRevision,ct)
            || !await db.Set<SourceShop>().AnyAsync(s => s.TenantId == tenant && s.StoreId == store &&
                s.Id == scope.ShopId && s.Revision == scope.ShopRevision,ct)) return OriginalResult.Conflict;
        return OriginalResult.Saved;
    }

    // Conservative format checks for classic, unencrypted PDFs. Never render a PDF in the app.
    // This is not malware scanning or a guarantee that an uploaded document is safe to open.
    private static bool DocumentPdf(byte[] bytes)
    {
        if (!bytes.AsSpan().StartsWith("%PDF-1."u8) || bytes[7] is < 48 or > 55 ||
            bytes[8] is not (10 or 13)) return false;
        var text = Encoding.Latin1.GetString(bytes);
        const RegexOptions options = RegexOptions.NonBacktracking | RegexOptions.CultureInvariant;
        if (Regex.IsMatch(text,@"/(?:Encrypt|JavaScript|JS|Launch|OpenAction|AA|EmbeddedFile|RichMedia|XFA|ObjStm|Filespec|AcroForm)|/[a-zA-Z]*#[0-9a-fA-F]{2}",options) ||
            !Regex.IsMatch(text,@"/Type\s*/Page[\s/>]",options) || !Regex.IsMatch(text,@"/Type\s*/Catalog[\s/>]",options))
            return false;
        var end = text.AsSpan().TrimEnd();
        if (!end.EndsWith("%%EOF")) return false;
        var marker = end.LastIndexOf("startxref",StringComparison.Ordinal);
        if (marker < 1) return false;
        var number = end[(marker+9)..^5].Trim();
        if (number.Length is < 1 or > 8 || !int.TryParse(number,System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture,out var offset) || offset <= 0 || offset >= marker) return false;
        var table = end[offset..marker];
        return (table.StartsWith("xref\n") || table.StartsWith("xref\r")) &&
            table.Contains("trailer",StringComparison.Ordinal) && table.Contains("/Root",StringComparison.Ordinal);
    }

    public async Task<OriginalResult> UploadDocument(IdentityKey actor, Guid tenant, Guid store, Guid draft,
        DocumentScope scope, Guid id, string kind, string type, byte[] bytes, CancellationToken ct)
    {
        if (id == Guid.Empty || !scope.Valid() || kind is not ("receipt" or "supporting" or "authenticity") ||
            bytes.Length is < 12 or > OriginalLimits.Bytes) return OriginalResult.Invalid;
        if (!objects.Enabled) return OriginalResult.Unavailable;
        if (!await Scoped(actor,tenant,store).AnyAsync(d => d.Id == draft,ct)) return OriginalResult.Missing;
        if (!await Decoders.WaitAsync(0,ct)) return OriginalResult.Unavailable;
        try
        {
            if (!(type == "application/pdf" ? DocumentPdf(bytes) : ValidImage(type,bytes))) return OriginalResult.Invalid;
        }
        finally { Decoders.Release(); }

        // A storage timeout leaves an immutable pending binding. Reuse its ID and exact file to recover.
        SourceDocument slot;
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            var result = await LockDocuments(actor,tenant,store,draft,scope,ct);
            if (result != OriginalResult.Saved) return result;
            var rows = DocumentsFor(actor,tenant,store,draft).AsNoTracking();
            var existing = await rows.SingleOrDefaultAsync(f => f.Id == id,ct);
            if (existing == null)
            {
                var digest = SHA256.HashData(bytes);
                // A download URL must never resolve to a different object after switching shops.
                if (await db.Set<SourceDocument>().AnyAsync(f => f.TenantId == tenant && f.StoreId == store &&
                        f.DraftId == draft && f.Id == id,ct) ||
                    await rows.CountAsync(ct) >= 100 || await rows.AnyAsync(f => f.Digest == digest,ct))
                    return OriginalResult.Conflict;
                slot = new SourceDocument { TenantId=tenant,StoreId=store,DraftId=draft,ShopId=scope.ShopId,
                    Id=id,Kind=kind,Type=type,Length=bytes.Length,Digest=digest };
                db.Add(slot);
                await db.SaveChangesAsync(ct);
                db.Entry(slot).State = EntityState.Detached;
            }
            else
            {
                if (existing.Archived || existing.Kind != kind || existing.Type != type || !existing.Matches(bytes))
                    return OriginalResult.Conflict;
                slot = existing;
            }
            await tx.CommitAsync(ct);
        }
        if (!await objects.CreateOnly(slot.ObjectId,bytes,ct))
        {
            var stored = await objects.Get(slot.ObjectId,slot.Length,ct);
            if (stored == null || !slot.Matches(stored)) return OriginalResult.Unavailable;
        }
        await using var finalize = await db.Database.BeginTransactionAsync(ct);
        var status = await LockDocuments(actor,tenant,store,draft,scope,ct);
        if (status != OriginalResult.Saved) return status;
        var row = await DocumentsFor(actor,tenant,store,draft).AsTracking()
            .SingleOrDefaultAsync(f => f.ObjectId == slot.ObjectId,ct);
        if (row == null || row.Archived) return OriginalResult.Conflict;
        if (!row.Delivered)
        {
            row.Delivered = true;
            row.Revision++;
            await db.SaveChangesAsync(ct);
        }
        await finalize.CommitAsync(ct);
        return OriginalResult.Saved;
    }

    public async Task<(OriginalResult Status, OriginalFile? File)> DownloadDocument(IdentityKey actor, Guid tenant,
        Guid store, Guid draft, Guid id, CancellationToken ct)
    {
        var active = DocumentsFor(actor,tenant,store,draft).AsNoTracking()
            .Where(f => f.Id == id && f.Delivered && !f.Archived);
        var slot = await active.SingleOrDefaultAsync(ct);
        if (slot == null) return (OriginalResult.Missing,null);
        if (!objects.Enabled) return (OriginalResult.Unavailable,null);
        var bytes = await objects.Get(slot.ObjectId,slot.Length,ct);
        if (bytes == null || !slot.Matches(bytes)) return (OriginalResult.Unavailable,null);
        if (!await active.AnyAsync(f => f.ObjectId == slot.ObjectId && f.Revision == slot.Revision,ct))
            return (OriginalResult.Missing,null);
        return (OriginalResult.Saved,new(bytes,slot.Type));
    }

    public async Task<OriginalResult> ArchiveDocument(IdentityKey actor, Guid tenant, Guid store, Guid draft,
        SetArchive input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var status = await LockDocuments(actor,tenant,store,draft,input.Scope,ct);
        if (status != OriginalResult.Saved) return status;
        var row = await DocumentsFor(actor,tenant,store,draft).AsTracking().SingleOrDefaultAsync(f => f.Id == input.Id,ct);
        if (row == null) return OriginalResult.Missing;
        if (row.Revision != input.Revision || row.Archived == input.Archived) return OriginalResult.Conflict;
        row.Archived = input.Archived;
        row.Revision++;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return OriginalResult.Saved;
    }
}
