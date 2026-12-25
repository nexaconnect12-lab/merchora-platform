namespace Merchora.Domain;

public enum StorePublicationStatus { Unpublished }

public sealed class Store
{
    public Guid Id { get; private set; }
    public Guid TenantId { get; private set; }
    public string Name { get; private set; } = "";
    public string Slug { get; private set; } = "";
    public StorePublicationStatus PublicationStatus { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    private Store() { }
    public Store(Guid tenantId, string name, string slug, DateTimeOffset now)
    {
        if (tenantId == Guid.Empty || !Tenant.TryNormalizeName(name, out var normalizedName) || !TryNormalizeSlug(slug, out var normalizedSlug))
            throw new ArgumentException("A tenant, valid store name and slug are required.");
        Id = Guid.NewGuid(); TenantId = tenantId; Name = normalizedName; Slug = normalizedSlug;
        PublicationStatus = StorePublicationStatus.Unpublished; CreatedAt = now.ToUniversalTime();
    }
    public static bool TryNormalizeSlug(string? value, out string slug)
    {
        slug = "";
        if (value == null || value.Length > 63) return false;
        var candidate = value.Trim().ToLowerInvariant();
        if (candidate.Length is < 3 or > 63 || candidate[0] == '-' || candidate[^1] == '-' || candidate.Contains("--")) return false;
        if (candidate.Any(c => c != '-' && !(c is >= 'a' and <= 'z') && !(c is >= '0' and <= '9'))) return false;
        slug = candidate; return true;
    }
}

public sealed class StoreMember
{
    public Guid TenantId { get; set; }
    public Guid StoreId { get; set; }
    public Guid UserProfileId { get; set; }
    public bool CanEditProducts { get; set; }
    public bool CanApproveProducts { get; set; }
}
