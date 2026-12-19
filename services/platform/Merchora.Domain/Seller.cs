namespace Merchora.Domain;

public enum SellerVerificationStatus { PendingVerification, Verified, Rejected, Suspended }
public enum TenantRole { Owner }

public sealed class SellerProfile
{
    public Guid Id { get; private set; }
    public Guid UserProfileId { get; private set; }
    public SellerVerificationStatus VerificationStatus { get; private set; }
    public long VerificationRevision { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    private SellerProfile() { }
    public SellerProfile(Guid userProfileId, DateTimeOffset createdAt)
    {
        if (userProfileId == Guid.Empty) throw new ArgumentException("An existing user profile is required.");
        Id = Guid.NewGuid(); UserProfileId = userProfileId;
        VerificationStatus = SellerVerificationStatus.PendingVerification;
        CreatedAt = createdAt.ToUniversalTime();
    }
}

public sealed class Tenant
{
    public const int MaxBusinessNameLength = 160;
    public Guid Id { get; private set; }
    public Guid SellerProfileId { get; private set; }
    public string BusinessName { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }
    private Tenant() { }
    public Tenant(Guid sellerProfileId, string businessName, DateTimeOffset createdAt)
    {
        if (sellerProfileId == Guid.Empty) throw new ArgumentException("A seller profile is required.");
        if (!TryNormalizeName(businessName, out var normalized)) throw new ArgumentException("Business name must contain 1–160 characters without control characters.");
        Id = Guid.NewGuid(); SellerProfileId = sellerProfileId; BusinessName = normalized; CreatedAt = createdAt.ToUniversalTime();
    }
    public static bool TryNormalizeName(string? input, out string name)
    {
        name = "";
        if (string.IsNullOrWhiteSpace(input) || input.Length > MaxBusinessNameLength || input.Any(char.IsControl)) return false;
        name = input.Trim();
        return name.Length > 0;
    }
}

public sealed class TenantMember
{
    public Guid TenantId { get; private set; }
    public Guid UserProfileId { get; private set; }
    public TenantRole Role { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    private TenantMember() { }
    public TenantMember(Guid tenantId, Guid userProfileId, DateTimeOffset createdAt)
    {
        if (tenantId == Guid.Empty || userProfileId == Guid.Empty) throw new ArgumentException("Tenant and user profile are required.");
        TenantId = tenantId; UserProfileId = userProfileId; Role = TenantRole.Owner; CreatedAt = createdAt.ToUniversalTime();
    }
}
