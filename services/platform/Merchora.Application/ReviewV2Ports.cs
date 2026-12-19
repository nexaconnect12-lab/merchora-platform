using System.Collections.Immutable;
using Merchora.Domain;

namespace Merchora.Application.ReviewV2;

public enum ReviewV2PortStatus { Available, Missing, Denied, Stale, Unavailable }
public sealed class ReviewV2PortResult<T> where T : class
{
    public ReviewV2PortStatus Status { get; }
    public T? Facts { get; }
    private ReviewV2PortResult(ReviewV2PortStatus status, T? facts) => (Status, Facts) = (status, facts);
    public static ReviewV2PortResult<T> Available(T facts) { ArgumentNullException.ThrowIfNull(facts); return new(ReviewV2PortStatus.Available, facts); }
    public static ReviewV2PortResult<T> Failure(ReviewV2PortStatus status) => Enum.IsDefined(status) && status != ReviewV2PortStatus.Available
        ? new(status, null) : throw new ArgumentException("A failure status is required.");
    public override string ToString() => nameof(ReviewV2PortResult<T>);
}
// Trusted INTERNAL facts/ports, not wire DTOs or cryptographic proof. No default implementation is supplied.
// Future implementations must validate signatures, human/source enrollment and transactional locks/consumption.
public sealed record ReviewV2CallerFacts(IdentityKey Actor, ReviewV2Purpose Purpose, string Client, string Audience, string SessionDigest,
    string Assurance, DateTimeOffset AuthenticatedAt, DateTimeOffset IssuedAt, DateTimeOffset ExpiresAt, ReviewV2RoleSet Roles)
{
    public override string ToString() => nameof(ReviewV2CallerFacts);
}
public sealed record ReviewV2AuthorityQuery(ReviewV2Route Route, ReviewV2CallerFacts Caller, DateTimeOffset Now, string? OperationBindingDigest)
{
    public override string ToString() => nameof(ReviewV2AuthorityQuery);
}
public sealed record ReviewV2AuthorityFacts(ReviewV2Purpose Purpose, ReviewAuthority Authority, ReviewV2CaseDecisionPermission GrantedDecisions,
    Guid TenantId, Guid SellerId, Guid CaseId, ReviewV2AuthorityPins Pins)
{
    public override string ToString() => nameof(ReviewV2AuthorityFacts);
}
public interface IReviewAuthorityLoader
{
    // Must resolve scope/tenant from trusted roots and current rows; caller supplies no scope override.
    Task<ReviewV2PortResult<ReviewV2AuthorityFacts>> LoadAsync(ReviewV2AuthorityQuery query, CancellationToken ct);
}
public sealed record ReviewV2ProofBinding(IdentityKey Operator, string OperatorSessionDigest, IdentityKey Target, Guid HumanReference, Guid ScopeId,
    Guid EnrollmentId, long Generation, long ExpectedRevision, string AuthorityBindingDigest, Guid OperationId, ReviewerLifecycleAction Action, string CommandDigest)
{
    public override string ToString() => nameof(ReviewV2ProofBinding);
}
public sealed record ReviewV2AttestationQuery(ReviewV2AttestationReference Reference, ReviewV2ProofBinding Binding, DateTimeOffset Now, DateTimeOffset? ReauthenticateAfter)
{
    public override string ToString() => nameof(ReviewV2AttestationQuery);
}
public sealed record ReviewV2IdentityAttestation(ReviewV2ProofBinding Binding, Guid ProvenanceId, Guid SourceEnrollmentId,
    DateTimeOffset ValidFrom, DateTimeOffset ValidUntil, bool Withdrawn)
{
    public override string ToString() => nameof(ReviewV2IdentityAttestation);
}
// Deliberately distinct from VerificationAuthentication: candidate aud/azp are never rewritten into acting-manager claims.
public sealed record ReviewV2TargetMfaAttestation(ReviewV2ProofBinding Binding, Guid ProvenanceId, string SourceClient, string SourceAudience,
    string Assurance, DateTimeOffset AuthenticatedAt, DateTimeOffset SourceExpiresAt, DateTimeOffset IssuedAt, DateTimeOffset ValidUntil, bool Withdrawn)
{
    public override string ToString() => nameof(ReviewV2TargetMfaAttestation);
}
public interface IReviewAttestationResolver
{
    // ResolveForCommit must participate in the command transaction/operation reservation and consume at most once.
    // These signatures do not implement or prove atomicity; no public JSON endpoint may manufacture these facts.
    Task<ReviewV2PortResult<ReviewV2IdentityAttestation>> ResolveIdentityForCommitAsync(ReviewV2AttestationQuery query, CancellationToken ct);
    Task<ReviewV2PortResult<ReviewV2TargetMfaAttestation>> ResolveTargetMfaForCommitAsync(ReviewV2AttestationQuery query, CancellationToken ct);
}
public sealed record ReviewV2SupplierQuery(IdentityKey EnrolledService, Guid ServiceEnrollmentId, long ServiceGeneration, Guid ScopeId,
    Guid SourceEventId, long SourceVersion, Guid SellerId, Guid CaseId, Guid TenantId, long ExpectedSellerRevision, long ExpectedInputRevision)
{
    public override string ToString() => nameof(ReviewV2SupplierQuery);
}
public sealed record ReviewV2SuppliedEvidence(Guid PublicReference, ReviewEvidenceReference Evidence)
{
    public override string ToString() => nameof(ReviewV2SuppliedEvidence);
}
public sealed class ReviewV2SupplierProjection
{
    public ReviewV2SupplierQuery Source { get; }
    public ImmutableArray<ReviewV2SuppliedEvidence> Evidence { get; }
    public DateTimeOffset ValidUntil { get; }
    public ReviewV2SupplierProjection(ReviewV2SupplierQuery source, IEnumerable<ReviewV2SuppliedEvidence> evidence, DateTimeOffset validUntil)
    {
        ArgumentNullException.ThrowIfNull(source); ArgumentNullException.ThrowIfNull(evidence);
        var items = evidence.Take(33).ToArray();
        if (items.Length > 32 || items.Any(x => x is null || x.Evidence is null || x.PublicReference == Guid.Empty) ||
            items.Select(x => x.PublicReference).Distinct().Count() != items.Length) throw new ArgumentException("Bounded distinct supplied references required.");
        Source = source; Evidence = items.OrderBy(x => x.Evidence.CriterionCode, StringComparer.Ordinal).ThenBy(x => x.PublicReference).ToImmutableArray(); ValidUntil = validUntil;
    }
    public override string ToString() => nameof(ReviewV2SupplierProjection);
}
public interface IReviewInputSupplier
{
    // Must authenticate the enrolled service/private channel and establish source/case/tenant ownership before returning facts.
    // This projection does not write inputs or evidence, reserve IDs, or dispatch provider/reconciliation work.
    Task<ReviewV2PortResult<ReviewV2SupplierProjection>> ResolveAsync(ReviewV2SupplierQuery query, CancellationToken ct);
}
public static class ReviewV2PortChecks
{
    private static bool Identity(IdentityKey? actor) => actor is not null && UserProfile.IsValidIdentity(actor.Issuer, actor.Subject);
    public static bool AuthorityQuery(ReviewV2AuthorityQuery? query)
    {
        if (query?.Caller is not { } caller || query.Route is null || !Identity(caller.Actor) || !ReviewV2Syntax.Digest(caller.SessionDigest) ||
            caller.Roles is null || caller.Purpose != query.Route.Purpose || caller.Roles.Purpose != caller.Purpose ||
            caller.Assurance != VerificationDecisionPolicy.RequiredAssurance || caller.IssuedAt - query.Now > VerificationDecisionPolicy.ClockTolerance ||
            caller.ExpiresAt <= caller.IssuedAt || caller.ExpiresAt - caller.IssuedAt > VerificationDecisionPolicy.TokenLifetime ||
            query.Now - caller.ExpiresAt > VerificationDecisionPolicy.ClockTolerance || caller.AuthenticatedAt - query.Now > VerificationDecisionPolicy.ClockTolerance ||
            caller.AuthenticatedAt - caller.IssuedAt > VerificationDecisionPolicy.ClockTolerance ||
            query.Now - caller.AuthenticatedAt > VerificationDecisionPolicy.AuthenticationLifetime + VerificationDecisionPolicy.ClockTolerance ||
            caller.Purpose == ReviewV2Purpose.CandidateAttestation) return false;
        var profile = ReviewV2Profile.For(caller.Purpose);
        return profile.Client == caller.Client && profile.Audience == caller.Audience &&
            (query.Route.IsPost ? ReviewV2Syntax.Digest(query.OperationBindingDigest) : query.OperationBindingDigest is null);
    }
    private static bool ProofBinding(ReviewV2AttestationQuery query) => query.Binding is not null && query.Reference.IsInitialized && Identity(query.Binding.Operator) && Identity(query.Binding.Target) &&
        query.Binding.Operator.Issuer == query.Binding.Target.Issuer && query.Binding.HumanReference != Guid.Empty && query.Binding.ScopeId != Guid.Empty &&
        query.Binding.EnrollmentId != Guid.Empty && query.Binding.OperationId != Guid.Empty && query.Binding.Generation > 0 &&
        query.Binding.ExpectedRevision is >= 0 and < long.MaxValue && ReviewV2Syntax.Digest(query.Binding.AuthorityBindingDigest) &&
        ReviewV2Syntax.Digest(query.Binding.CommandDigest) && ReviewV2Syntax.Digest(query.Binding.OperatorSessionDigest) && Enum.IsDefined(query.Binding.Action);
    public static bool IdentityAttestation(ReviewV2AttestationQuery? query, ReviewV2IdentityAttestation? fact) => query is not null && fact is not null &&
        ProofBinding(query) && query.Binding.Action == ReviewerLifecycleAction.BindIdentity && fact.Binding == query.Binding && fact.ProvenanceId != Guid.Empty &&
        fact.SourceEnrollmentId != Guid.Empty && !fact.Withdrawn && ReviewValues.Window(fact.ValidFrom, fact.ValidUntil, query.Now);
    public static bool TargetMfa(ReviewV2AttestationQuery? query, ReviewV2TargetMfaAttestation? fact)
    {
        if (query is null || fact is null || !ProofBinding(query) || query.Binding.Action is not (ReviewerLifecycleAction.ValidateMfa or ReviewerLifecycleAction.Review or ReviewerLifecycleAction.Activate) ||
            fact.Binding != query.Binding || fact.ProvenanceId == Guid.Empty || fact.Withdrawn || fact.Assurance != VerificationDecisionPolicy.RequiredAssurance ||
            !ReviewValues.Window(fact.IssuedAt, fact.ValidUntil, query.Now) || fact.ValidUntil > fact.SourceExpiresAt ||
            fact.AuthenticatedAt > fact.IssuedAt || fact.AuthenticatedAt > query.Now || query.Now - fact.AuthenticatedAt > VerificationDecisionPolicy.AuthenticationLifetime ||
            fact.ValidUntil - fact.IssuedAt > TimeSpan.FromMinutes(2) ||
            query.ReauthenticateAfter is { } deniedAt && fact.AuthenticatedAt <= deniedAt) return false;
        var profile = ReviewV2Profile.For(ReviewV2Purpose.CandidateAttestation);
        return fact.SourceClient == profile.Client && fact.SourceAudience == profile.Audience &&
            ReviewValues.Deadline(fact.AuthenticatedAt, VerificationDecisionPolicy.AuthenticationLifetime) is { } assuranceUntil && fact.ValidUntil <= assuranceUntil;
    }
    public static bool SupplierQuery(ReviewV2SupplierQuery? query) => query is not null && Identity(query.EnrolledService) && query.ServiceEnrollmentId != Guid.Empty &&
        query.ServiceGeneration > 0 && query.ScopeId != Guid.Empty && query.SourceEventId != Guid.Empty && query.SourceVersion > 0 && query.SellerId != Guid.Empty &&
        query.CaseId != Guid.Empty && query.TenantId != Guid.Empty && query.ExpectedSellerRevision >= 0 && query.ExpectedInputRevision is >= 0 and < long.MaxValue;
}
