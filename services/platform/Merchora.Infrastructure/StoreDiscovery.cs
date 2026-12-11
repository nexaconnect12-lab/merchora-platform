using Merchora.Application;
using Merchora.Domain;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed class StoreDiscovery(PlatformDbContext db) : IStoreDiscovery
{
    public async Task<StorePage> ListAsync(IdentityKey identity, int pageSize, string? afterSlug, CancellationToken ct)
    {
        if (pageSize is < 1 or > 100 || (afterSlug != null &&
            (!Store.TryNormalizeSlug(afterSlug, out var normalized) || normalized != afterSlug))) throw new ArgumentException("Invalid pagination.");
        var query = VisibleStores(identity);
        if (afterSlug != null) query = query.Where(x => string.Compare(x.Store.Slug, afterSlug) > 0);
        var rows = await query.OrderBy(x => x.Store.Slug).Take(pageSize + 1).ToListAsync(ct);
        var hasMore = rows.Count > pageSize;
        var items = rows.Take(pageSize).Select(x => new StoreSummary(x.Store.Id, x.Store.TenantId, x.Store.Name,
            x.Store.Slug, x.Store.PublicationStatus.ToString(), x.Store.CreatedAt, x.ConfigurationRevision > 0, x.ConfigurationRevision)).ToArray();
        return new(items, hasMore ? items[^1].Slug : null);
    }

    public async Task<StoreDashboardSummary> SummarizeAsync(IdentityKey identity, CancellationToken ct)
        => await VisibleStores(identity).GroupBy(_ => 1)
            .Select(group => new StoreDashboardSummary(group.Count(), group.Count(x => x.ConfigurationRevision > 0), group.Count(x => x.ConfigurationRevision == 0)))
            .SingleOrDefaultAsync(ct) ?? new(0, 0, 0);

    private sealed class DiscoveryRow
    {
        public Store Store { get; init; } = null!;
        public long ConfigurationRevision { get; init; }
    }

    private IQueryable<DiscoveryRow> VisibleStores(IdentityKey identity)
        => from member in StoreAuthorization.OwnedMembers(db, identity)
           join store in db.Stores.AsNoTracking() on new { member.TenantId, Id = member.StoreId } equals new { store.TenantId, store.Id }
           join config in db.StoreConfigurations.AsNoTracking() on new { store.TenantId, StoreId = store.Id } equals new { config.TenantId, config.StoreId } into configurations
           from config in configurations.DefaultIfEmpty()
           select new DiscoveryRow { Store = store, ConfigurationRevision = config == null ? 0 : config.Revision };
}
