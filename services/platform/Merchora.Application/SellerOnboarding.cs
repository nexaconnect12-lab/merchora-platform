namespace Merchora.Application;

public sealed record SellerOnboardingView(Guid SellerProfileId, Guid TenantId, string BusinessName, string VerificationStatus, DateTimeOffset CreatedAt);
public sealed record TenantView(Guid Id, string BusinessName, DateTimeOffset CreatedAt);
public enum OnboardingError { ProfileRequired, BusinessNameConflict, AccessDenied }
public sealed record OnboardingResult(SellerOnboardingView? Value, OnboardingError? Error);

public interface ISellerOnboarding
{
    Task<SellerOnboardingView?> FindAsync(IdentityKey identity, CancellationToken ct);
    Task<OnboardingResult> OnboardAsync(IdentityKey identity, string businessName, CancellationToken ct);
    Task<TenantView?> FindOwnedTenantAsync(IdentityKey identity, Guid tenantId, CancellationToken ct);
}
