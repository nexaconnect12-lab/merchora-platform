using Merchora.Domain;

namespace Merchora.Application;

public sealed record StoreConfigurationView(Guid TenantId, Guid StoreId, string Description, string BusinessCountry,
    string DefaultCurrency, string PreferredLanguage, string DeliveryPolicy, string ReturnPolicy, string CancellationPolicy,
    long Revision, DateTimeOffset? UpdatedAt);
public enum ConfigurationError { AccessDenied, RevisionConflict }
public sealed record ConfigurationResult(StoreConfigurationView? Value, ConfigurationError? Error);
public interface IStoreConfigurations
{
    Task<StoreConfigurationView?> FindAsync(IdentityKey identity, Guid tenantId, Guid storeId, CancellationToken ct);
    Task<ConfigurationResult> ReplaceAsync(IdentityKey identity, Guid tenantId, Guid storeId, long expectedRevision, StoreConfigurationInput input, CancellationToken ct);
}
