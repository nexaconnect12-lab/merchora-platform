namespace Merchora.Application;

public sealed record StoreSummary(Guid Id, Guid TenantId, string Name, string Slug, string PublicationStatus,
    DateTimeOffset CreatedAt, bool IsConfigured, long ConfigurationRevision);
public sealed record StorePage(IReadOnlyList<StoreSummary> Items, string? NextAfterSlug);
public sealed record StoreDashboardSummary(int TotalStores, int ConfiguredStores, int UnconfiguredStores);
public interface IStoreDiscovery
{
    Task<StorePage> ListAsync(IdentityKey identity, int pageSize, string? afterSlug, CancellationToken ct);
    Task<StoreDashboardSummary> SummarizeAsync(IdentityKey identity, CancellationToken ct);
}
