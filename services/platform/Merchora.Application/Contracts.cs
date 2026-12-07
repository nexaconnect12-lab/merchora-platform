using Merchora.Domain;

namespace Merchora.Application;

public sealed record IdentityKey(string Issuer, string Subject);
public enum StorePermission { EditProducts, ApproveProducts }
public interface IStoreAuthorization
{
    Task<bool> AllowsAsync(IdentityKey identity, Guid tenantId, Guid storeId, StorePermission permission, CancellationToken ct);
}
public sealed record MediaAsset(Guid Id, Guid TenantId, Guid StoreId, string ObjectKey,
    string ContentType, long Length, string Sha256, Guid? OriginalAssetId, int Version, DateTimeOffset CreatedAt);
// Original object keys are immutable. Access must be separately authorized; object keys are never public URLs.
public sealed record AiUsage(string Provider, string Model, TimeSpan Duration, decimal EstimatedCost,
    string Currency, decimal? Confidence, int Attempts, string? Error);
public sealed record RecognitionResult(IReadOnlyDictionary<string, ProductFact> Facts, bool NeedsMoreEvidence, AiUsage Usage);
public interface IProductRecognitionProvider
{
    Task<RecognitionResult> RecognizeAsync(MediaAsset asset, CancellationToken ct);
}
public interface IOcrProvider { Task<RecognitionResult> ExtractAsync(MediaAsset asset, CancellationToken ct); }
public interface IProductInformationProvider { Task<RecognitionResult> SuggestAsync(IReadOnlyDictionary<string, ProductFact> facts, CancellationToken ct); }
public interface IProductReferenceProvider { Task<RecognitionResult> VerifyAsync(string identifier, CancellationToken ct); }
public interface IPhotoProcessingProvider
{
    Task<MediaAsset> ProcessAsync(MediaAsset original, string preset, CancellationToken ct);
}
public interface ISubscriptionEntitlements
{
    Task<bool> CanProcessAsync(Guid tenantId, CancellationToken ct);
}
