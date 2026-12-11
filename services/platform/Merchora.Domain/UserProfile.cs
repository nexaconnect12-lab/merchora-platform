namespace Merchora.Domain;

// A shared identity reference, never a seller entitlement or store membership.
public sealed class UserProfile
{
    public const int MaxIssuerLength = 500;
    public const int MaxSubjectLength = 200;
    public Guid Id { get; private set; }
    public string Issuer { get; private set; } = "";
    public string Subject { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }

    private UserProfile() { } // EF materialization.
    public UserProfile(string issuer, string subject, DateTimeOffset createdAt)
    {
        if (!IsValidIdentity(issuer, subject)) throw new ArgumentException("A bounded, nonempty issuer and subject are required.");
        Id = Guid.NewGuid(); Issuer = issuer; Subject = subject; CreatedAt = createdAt.ToUniversalTime();
    }
    public static bool IsValidIdentity(string? issuer, string? subject) => Valid(issuer, MaxIssuerLength) && Valid(subject, MaxSubjectLength);
    private static bool Valid(string? value, int limit) => !string.IsNullOrWhiteSpace(value) && value.Length <= limit &&
        value == value.Trim() && !value.Any(char.IsControl);
}
