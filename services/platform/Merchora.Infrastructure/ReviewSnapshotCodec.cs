using System.Security.Cryptography;
using System.Text.Json;
using Merchora.Application;
using Merchora.Domain;

namespace Merchora.Infrastructure;

// Internal database format, never an HTTP contract. No authentication token is persisted.
public static class ReviewSnapshotCodec
{
    private sealed record Envelope<T>(int Format, T Value);
    private sealed record PolicyData(Guid Id, long Version, Guid ScopeId, long LifetimeTicks, bool Independent,
        ReviewCriterion[] Criteria, VerificationReasonRule[] Reasons);
    private sealed record AuthorityData(IdentityKey Actor, Guid HumanReference, Guid ScopeId, ReviewCapability Capabilities,
        long GrantRevision, DateTimeOffset ValidFrom, DateTimeOffset ValidUntil, DateTimeOffset CoverageValidUntil,
        IdentityKey ReviewedBy, bool ConflictActive, bool CoverageReviewed, long ConflictRevision, Guid[] Profiles, Guid[] Sellers,
        Guid EnrollmentId, long Generation, Guid ConflictReviewerHumanReference);
    public static string Write<T>(T value)
    {
        var text = JsonSerializer.Serialize(new Envelope<T>(1, value));
        if (System.Text.Encoding.UTF8.GetByteCount(text) > 24000) throw new ArgumentException("Snapshot exceeds the storage bound.");
        return text;
    }
    public static T Read<T>(string text)
    {
        var data = JsonSerializer.Deserialize<Envelope<T>>(text) ?? throw new InvalidOperationException("Invalid stored snapshot.");
        if (data.Format != 1 || data.Value is null) throw new InvalidOperationException("Invalid stored snapshot.");
        return data.Value;
    }
    public static string Digest<T>(T value) => Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Write(value))));
    public static string Policy(OfflineReviewPolicy policy) => Write(new PolicyData(policy.Id, policy.Version, policy.ScopeId,
        policy.CompletionLifetime.Ticks, policy.IndependentHumansRequired, policy.Criteria.ToArray(),
        Enum.GetValues<VerificationCommand>().SelectMany(command => policy.Reasons.CodesFor(command).Select(code => new VerificationReasonRule(code, command))).ToArray()));
    public static OfflineReviewPolicy Policy(string text)
    {
        var p = Read<PolicyData>(text);
        return new(p.Id, p.Version, p.ScopeId, TimeSpan.FromTicks(p.LifetimeTicks), p.Independent, p.Criteria, p.Reasons);
    }
    public static string Authority(ReviewAuthority authority) => Write(new AuthorityData(authority.Actor, authority.HumanReference, authority.ScopeId,
        authority.Capabilities, authority.GrantRevision, authority.ValidFrom, authority.ValidUntil, authority.CoverageValidUntil,
        authority.Conflicts.ReviewedBy, authority.Conflicts.Active, authority.Conflicts.CoverageReviewed, authority.Conflicts.Revision,
        authority.Conflicts.PublicProfileIds.Order().ToArray(), authority.Conflicts.RelatedSellerIds.Order().ToArray(),
        authority.EnrollmentId, authority.Generation, authority.ConflictReviewerHumanReference));
    public static ReviewAuthority Authority(ReviewAuthorityRow row)
    {
        var a = Read<AuthorityData>(row.GrantPayload);
        if (a.Actor.Issuer != row.Issuer || a.Actor.Subject != row.Subject || a.ScopeId != row.ScopeId ||
            a.EnrollmentId != row.EnrollmentId || a.Generation != row.Generation) throw new InvalidOperationException("Authority binding mismatch.");
        return new(a.Actor, a.HumanReference, a.ScopeId, (ReviewerEnrollmentState)row.State, row.Active, a.Capabilities, a.GrantRevision,
            row.LifecycleRevision, a.ValidFrom, a.ValidUntil, a.CoverageValidUntil,
            new(a.Actor, a.ReviewedBy, a.ConflictActive, a.CoverageReviewed, a.ConflictRevision, a.Profiles, a.Sellers),
            a.EnrollmentId, a.Generation, a.ConflictReviewerHumanReference);
    }
}
