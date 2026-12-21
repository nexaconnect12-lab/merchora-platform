using Merchora.Application;
using Merchora.Domain;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed class StudioDraft
{
    public Guid TenantId { get; init; }
    public Guid StoreId { get; init; }
    public Guid Id { get; init; }
    public string Name { get; set; } = "";
    public bool Confirmed { get; set; }
    public int Revision { get; set; }
    public byte[]? Capture { get; init; }
}

public sealed partial class Studio(PlatformDbContext db, IUserProfiles profiles, ICaptureSuggestions mock, IPrivateObjects objects) : IStudio, IOriginals
{
    private IQueryable<StoreMember> Editors(IdentityKey actor, Guid tenant, Guid store)
        => StoreAuthorization.ScopedMembers(db, actor, tenant, store).Where(m => m.CanEditProducts);

    private IQueryable<StudioDraft> Scoped(IdentityKey actor, Guid tenant, Guid store)
    {
        var editors = Editors(actor, tenant, store);
        return db.Set<StudioDraft>().Where(d => d.TenantId == tenant && d.StoreId == store && editors.Any());
    }

    public async Task<DraftSummary[]?> List(IdentityKey actor, Guid tenant, Guid store, CancellationToken ct)
    {
        if (!await Editors(actor, tenant, store).AnyAsync(ct)) return null;
        return await Scoped(actor, tenant, store).OrderBy(d => d.Name).ThenBy(d => d.Id)
            .Select(d => new DraftSummary(d.Id, d.Name, d.Revision)).ToArrayAsync(ct);
    }

    private DraftView View(StudioDraft d) => new(d.Id, d.Name, d.Confirmed, d.Revision, d.Capture, mock.Suggest(d.Capture));

    public async Task<DraftView?> Read(IdentityKey actor, Guid tenant, Guid store, Guid id, CancellationToken ct)
    {
        var data = await Scoped(actor, tenant, store).AsNoTracking().Where(d => d.Id == id)
            .Select(d => new { Draft = d, Bound = db.Set<StudioOriginal>().Any(o =>
                o.TenantId == tenant && o.StoreId == store && o.DraftId == d.Id) }).SingleOrDefaultAsync(ct);
        return data == null ? null : View(data.Draft) with { StorageEnabled = objects.Enabled, OriginalBound = data.Bound };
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

    public async Task<(bool Allowed, DraftView? Saved)> Save(IdentityKey actor, Guid tenant, Guid store, Guid id, SaveDraft input, CancellationToken ct)
    {
        if (!input.Valid || id == Guid.Empty) return (false, null);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (!await LockEditor(actor, tenant, store, ct)) return (false, null);
        var row = await Scoped(actor, tenant, store).AsTracking().SingleOrDefaultAsync(d => d.Id == id, ct);
        if ((row?.Revision ?? 0) != input.ExpectedRevision) return (true, null);
        var draft = new ProductDraft(tenant, store);
        if (row != null) draft.SetFact("name", new(row.Name, row.Confirmed ? Provenance.UserConfirmed : Provenance.UserEntered));
        if (input.Apply(draft) is not { } fact) return (true, null);
        if (row == null)
        {
            row = new() { TenantId = tenant, StoreId = store, Id = id, Capture = input.Capture };
            db.Add(row);
        }
        row.Name = fact.Value;
        row.Confirmed = fact.Source == Provenance.UserConfirmed;
        row.Revision++;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return (true, View(row));
    }
}
