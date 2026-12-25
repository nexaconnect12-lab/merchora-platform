namespace Merchora.Application;

public sealed record StoreView(Guid Id, Guid TenantId, string Name, string Slug, string PublicationStatus, DateTimeOffset CreatedAt);
public enum StoreCreationError { AccessDenied, Conflict }
public sealed record StoreCreationResult(StoreView? Value, StoreCreationError? Error);
public interface IStores
{
    Task<StoreCreationResult> CreateAsync(IdentityKey identity, Guid tenantId, string name, string slug, CancellationToken ct);
    Task<StoreView?> FindAsync(IdentityKey identity, Guid tenantId, Guid storeId, CancellationToken ct);
}
