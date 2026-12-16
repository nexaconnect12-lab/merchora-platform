using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text.Json;
using Merchora.Domain;

namespace Merchora.Application;

// Trusted offline snapshots, NOT HTTP DTOs, JWT validation or persisted authority.
// A future adapter must establish authenticity, scope and transactional freshness.
[Flags]
public enum ReviewCapability { None = 0, Read = 1, Complete = 2, Decide = 4, ManageEnrollment = 8, ApproveEnrollment = 16, SuspendAuthority = 32 }
public enum ReviewerEnrollmentState { Requested, IdentityBound, MfaValidated, IndependentlyReviewed, Active, Suspended, Revoked }
public enum ReviewFindingOutcome { Satisfied, Unsatisfied, Unresolved }
public enum ReviewPolicyState { Draft, Approved, Active, Retired }
public enum ReviewCompletionState { Missing, Effective, Stale, Expired, Withdrawn }
public enum ReviewEligibilityError { InvalidInput, PolicyUnavailable, AuthorityDenied, ConflictDenied, BindingConflict, FindingsIncomplete, EvidenceUnavailable, CompletionUnavailable, IndependenceRequired }

public sealed record ReviewCriterion(string Code, string EvidenceType, string RetentionClass, TimeSpan MaximumAge)
{
    public override string ToString() => nameof(ReviewCriterion);
}

public sealed class OfflineReviewPolicy
{
    public Guid Id { get; }
    public long Version { get; }
    public Guid ScopeId { get; }
    public TimeSpan CompletionLifetime { get; }
    public bool IndependentHumansRequired { get; }
    public ImmutableArray<ReviewCriterion> Criteria { get; }
    public VerificationReasonCatalog Reasons { get; }
    public string Digest { get; }
    public OfflineReviewPolicy(Guid id, long version, Guid scopeId, TimeSpan completionLifetime,
        bool independentHumansRequired, IEnumerable<ReviewCriterion> criteria, IEnumerable<VerificationReasonRule> reasons)
    {
        ArgumentNullException.ThrowIfNull(criteria); ArgumentNullException.ThrowIfNull(reasons);
        var items = criteria.Take(33).ToArray(); var codes = reasons.Take(129).ToArray();
        if (id == Guid.Empty || version < 1 || scopeId == Guid.Empty || completionLifetime <= TimeSpan.Zero ||
            items.Length is < 1 or > 32 || items.Any(x => x is null || !ReviewValues.Code(x.Code) || !ReviewValues.Code(x.EvidenceType) ||
                !ReviewValues.Code(x.RetentionClass) || x.MaximumAge <= TimeSpan.Zero) ||
            items.Select(x => x.Code).Distinct(StringComparer.Ordinal).Count() != items.Length || codes.Length is < 1 or > 128)
            throw new ArgumentException("Explicit bounded policy configuration is required.");
        Id = id; Version = version; ScopeId = scopeId; CompletionLifetime = completionLifetime; IndependentHumansRequired = independentHumansRequired;
        Criteria = items.OrderBy(x => x.Code, StringComparer.Ordinal).ToImmutableArray(); Reasons = new(codes);
        Digest = ReviewValues.Hash(new { Id, Version, ScopeId, lifetime = CompletionLifetime.Ticks, IndependentHumansRequired,
            criteria = Criteria.Select(x => new { x.Code, x.EvidenceType, x.RetentionClass, age = x.MaximumAge.Ticks }),
            reasons = codes.OrderBy(x => x.Code, StringComparer.Ordinal).Select(x => new { x.Code, x.Command }) });
    }
    public override string ToString() => nameof(OfflineReviewPolicy);
}

public sealed record ReviewPolicySelection(Guid PolicyId, string PolicyDigest, Guid ScopeId, long Revision,
    ReviewPolicyState State, DateTimeOffset ValidFrom, DateTimeOffset ValidUntil)
{
    public override string ToString() => nameof(ReviewPolicySelection);
}
public sealed record ReviewEvidenceReference(Guid Id, string CriterionCode, string EvidenceType, string RetentionClass,
    Guid ObjectVersion, string Digest, Guid ProvenanceId, DateTimeOffset CapturedAt, DateTimeOffset ExpiresAt,
    DateTimeOffset RetainUntil, bool Withdrawn)
{
    public override string ToString() => nameof(ReviewEvidenceReference);
}
public sealed record ReviewFinding(string CriterionCode, ReviewFindingOutcome Outcome, Guid EvidenceId)
{
    public override string ToString() => nameof(ReviewFinding);
}
public sealed record ReviewBinding(Guid SellerId, Guid CaseId, Guid TenantId, long SellerRevision, long InputRevision,
    Guid PolicyId, long PolicyVersion, long SelectionRevision, string PolicyDigest, string BundleDigest)
{
    public override string ToString() => nameof(ReviewBinding);
}
public sealed class ReviewInputBundle
{
    public Guid ScopeId { get; }
    public VerificationCase Target { get; }
    public long InputRevision { get; }
    public ImmutableArray<ReviewEvidenceReference> Evidence { get; }
    public ReviewInputBundle(Guid scopeId, VerificationCase target, long inputRevision, IEnumerable<ReviewEvidenceReference> evidence)
    {
        ArgumentNullException.ThrowIfNull(target); ArgumentNullException.ThrowIfNull(evidence);
        var items = evidence.Take(33).ToArray();
        if (items.Length > 32 || items.Any(x => x is null)) throw new ArgumentException("Bounded evidence references are required.");
        ScopeId = scopeId; Target = target; InputRevision = inputRevision;
        Evidence = items.OrderBy(x => x.CriterionCode, StringComparer.Ordinal).ThenBy(x => x.Id).ToImmutableArray();
    }
    public ReviewBinding Binding(OfflineReviewPolicy policy, ReviewPolicySelection selection) => new(Target.SellerId, Target.CaseId,
        Target.TenantId, Target.Revision, InputRevision, policy.Id, policy.Version, selection.Revision, policy.Digest,
        ReviewValues.Hash(new { ScopeId, target = new { Target.SellerId, Target.CaseId, Target.TenantId, Target.OwnerProfileId,
            Target.SubmitterProfileId, Target.Status, Target.Revision, Target.Eligible }, InputRevision,
            evidence = Evidence.Select(e => new { e.Id, e.CriterionCode, e.EvidenceType, e.RetentionClass, e.ObjectVersion, e.Digest, e.ProvenanceId,
                captured = e.CapturedAt.ToUniversalTime(), expires = e.ExpiresAt.ToUniversalTime(), retained = e.RetainUntil.ToUniversalTime(), e.Withdrawn }) }));
    public override string ToString() => nameof(ReviewInputBundle);
}

public sealed record ReviewAuthority(IdentityKey Actor, Guid HumanReference, Guid ScopeId, ReviewerEnrollmentState State,
    bool Active, ReviewCapability Capabilities, long GrantRevision, long LifecycleRevision, DateTimeOffset ValidFrom,
    DateTimeOffset ValidUntil, DateTimeOffset CoverageValidUntil, VerificationConflictDeclaration Conflicts, Guid EnrollmentId, long Generation,
    Guid ConflictReviewerHumanReference)
{
    public override string ToString() => nameof(ReviewAuthority);
}
public sealed record ReviewParticipant(VerificationAuthentication Authentication, ReviewCapability SignedCapabilities, ReviewAuthority Authority)
{
    public override string ToString() => nameof(ReviewParticipant);
}
public sealed class ReviewCompletionRequest
{
    public Guid OperationId { get; }
    public Guid CompletionId { get; }
    public ReviewBinding Expected { get; }
    public ImmutableArray<ReviewFinding> Findings { get; }
    public ReviewCompletionRequest(Guid operationId, Guid completionId, ReviewBinding expected, IEnumerable<ReviewFinding> findings)
    {
        ArgumentNullException.ThrowIfNull(expected); ArgumentNullException.ThrowIfNull(findings);
        var items = findings.Take(33).ToArray();
        if (items.Length > 32 || items.Any(x => x is null)) throw new ArgumentException("Bounded findings are required.");
        OperationId = operationId; CompletionId = completionId; Expected = expected;
        Findings = items.OrderBy(x => x.CriterionCode, StringComparer.Ordinal).ToImmutableArray();
    }
    public override string ToString() => nameof(ReviewCompletionRequest);
}
public sealed record ReviewCompletion(Guid OperationId, Guid Id, ReviewBinding Binding, IdentityKey Actor, Guid HumanReference,
    long GrantRevision, long LifecycleRevision, Guid EnrollmentId, long Generation, long ConflictRevision, string Assurance, DateTimeOffset AuthenticatedAt,
    DateTimeOffset CompletedAt, DateTimeOffset ValidUntil, ImmutableArray<ReviewFinding> Findings, string FindingsDigest, bool Withdrawn)
{
    public override string ToString() => nameof(ReviewCompletion);
}
public sealed record ReviewCompletionEvaluation(ReviewEligibilityError? Error, ReviewCompletion? Proposal)
{
    public bool Allowed => Error is null && Proposal is not null;
}

internal static class ReviewValues
{
    internal const ReviewCapability All = ReviewCapability.Read | ReviewCapability.Complete | ReviewCapability.Decide |
        ReviewCapability.ManageEnrollment | ReviewCapability.ApproveEnrollment | ReviewCapability.SuspendAuthority;
    internal static bool Code(string? value) => value is { Length: > 0 and <= 64 } && char.IsAsciiLetterLower(value[0]) &&
        value.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '_');
    internal static bool Digest(string? value) => value is { Length: 64 } && value.All(c => c is >= 'a' and <= 'f' or >= '0' and <= '9');
    internal static bool Known(ReviewCapability value) => (value & ~All) == 0;
    // Digest format 1: fixed JSON property order, ordinal collections, UTC instants, integral enums/ticks.
    internal static string Hash<T>(T value) => Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { format = 1, value })));
    internal static bool Window(DateTimeOffset from, DateTimeOffset until, DateTimeOffset now) => from <= now && now < until && from < until;
    internal static DateTimeOffset? Deadline(DateTimeOffset from, TimeSpan lifetime)
        => lifetime <= TimeSpan.Zero || lifetime.Ticks > DateTimeOffset.MaxValue.UtcTicks - from.UtcTicks ? null : from.ToUniversalTime().Add(lifetime);
}
