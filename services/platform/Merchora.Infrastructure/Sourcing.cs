using Merchora.Application;
using Merchora.Domain;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

internal sealed class SourceShop
{
    public Guid TenantId { get; init; }
    public Guid StoreId { get; init; }
    public Guid Id { get; init; }
    public int Revision { get; set; }
    public string Name { get; set; } = "";
    public string Branch { get; set; } = "";
    public string Country { get; set; } = "";
    public string Currency { get; set; } = "";
}

internal sealed class SourceLink
{
    public Guid TenantId { get; init; }
    public Guid StoreId { get; init; }
    public Guid DraftId { get; init; }
    public Guid ShopId { get; set; }
    public int Revision { get; set; }
    public string SupplierReference { get; set; } = "";
    public string Notes { get; set; } = "";
}

public sealed partial class Studio : ISourcing
{
    public Task<SourcingView?> Sourcing(IdentityKey actor, Guid tenant, Guid store, Guid draft, CancellationToken ct) =>
        Scoped(actor,tenant,store).AsNoTracking().Where(d => d.Id == draft)
            .Select(d => new SourcingView(d.Name,d.Revision,
                db.Set<SourceShop>().Where(s => s.TenantId == d.TenantId && s.StoreId == d.StoreId)
                    .OrderBy(s => s.Name).ThenBy(s => s.Branch).ThenBy(s => s.Id)
                    .Select(s => new ShopInfo(s.Id,s.Revision,s.Name,s.Branch,s.Country,s.Currency)).ToArray(),
                db.Set<SourceLink>().Where(l => l.TenantId == d.TenantId && l.StoreId == d.StoreId && l.DraftId == d.Id)
                    .Select(l => new DraftSource(l.ShopId,l.Revision,l.SupplierReference,l.Notes)).SingleOrDefault()))
            .SingleOrDefaultAsync(ct);

    // Different editors hold different grant locks. Serialize the shared shop directory and
    // pin the current draft through commit without updating its revision or image columns.
    private async Task<int?> LockSourcing(IdentityKey actor, Guid tenant, Guid store, Guid draft, CancellationToken ct)
    {
        if (!await LockEditor(actor,tenant,store,ct)) return null;
        if (db.Database.IsNpgsql())
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Stores\" WHERE \"TenantId\"={tenant} AND \"Id\"={store} FOR NO KEY UPDATE",ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"StudioDrafts\" WHERE \"TenantId\"={tenant} AND \"StoreId\"={store} AND \"Id\"={draft} FOR UPDATE",ct);
        }
        return await Scoped(actor,tenant,store).Where(d => d.Id == draft).Select(d => (int?)d.Revision).SingleOrDefaultAsync(ct);
    }

    public async Task<SourceResult> SaveShop(IdentityKey actor, Guid tenant, Guid store, Guid draft, SaveShop input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await LockSourcing(actor,tenant,store,draft,ct) == null) return SourceResult.Missing;
        var shops = db.Set<SourceShop>().Where(s => s.TenantId == tenant && s.StoreId == store);
        var shop = await shops.AsTracking().SingleOrDefaultAsync(s => s.Id == input.Id,ct);
        if ((shop?.Revision ?? 0) != input.ExpectedRevision) return SourceResult.Conflict;
        if (await shops.AnyAsync(s => s.Id != input.Id && s.Country == input.Country &&
            s.Name == input.Name && s.Branch == input.Branch,ct)) return SourceResult.Conflict;
        if (shop == null)
        {
            shop = new SourceShop { TenantId = tenant, StoreId = store, Id = input.Id };
            db.Add(shop);
        }
        shop.Name = input.Name;
        shop.Branch = input.Branch;
        shop.Country = input.Country;
        shop.Currency = input.Currency;
        shop.Revision++;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return SourceResult.Saved;
    }

    public async Task<SourceResult> SaveSource(IdentityKey actor, Guid tenant, Guid store, Guid draft, SaveSource input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var revision = await LockSourcing(actor,tenant,store,draft,ct);
        if (revision == null) return SourceResult.Missing;
        var shop = await db.Set<SourceShop>().SingleOrDefaultAsync(s => s.TenantId == tenant &&
            s.StoreId == store && s.Id == input.ShopId,ct);
        if (shop == null) return SourceResult.Missing;
        var link = await db.Set<SourceLink>().AsTracking().SingleOrDefaultAsync(l => l.TenantId == tenant &&
            l.StoreId == store && l.DraftId == draft,ct);
        if (revision != input.DraftRevision || shop.Revision != input.ShopRevision ||
            (link?.Revision ?? 0) != input.ExpectedRevision) return SourceResult.Conflict;
        if (link == null)
        {
            link = new SourceLink { TenantId = tenant, StoreId = store, DraftId = draft };
            db.Add(link);
        }
        link.ShopId = shop.Id;
        link.SupplierReference = input.SupplierReference;
        link.Notes = input.Notes;
        link.Revision++;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return SourceResult.Saved;
    }
}
