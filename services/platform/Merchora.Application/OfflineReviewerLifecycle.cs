using Merchora.Domain;

namespace Merchora.Application;

public enum ReviewerLifecycleAction { BindIdentity, ValidateMfa, Review, Activate, Suspend, Revoke }
public enum ReviewerLifecycleError { InvalidInput, RevisionConflict, InvalidTransition, AuthorityDenied, IndependenceRequired, ProofUnavailable }
public sealed record ReviewerIdentityProof(IdentityKey Actor, Guid HumanReference, Guid ScopeId, Guid ProvenanceId,
    DateTimeOffset VerifiedAt, DateTimeOffset ValidUntil)
{
    public override string ToString() => nameof(ReviewerIdentityProof);
}
public sealed record ReviewerIndependentReview(IdentityKey Actor, Guid HumanReference, long GrantRevision, long LifecycleRevision,
    long ConflictRevision, long EnrollmentRevision, string BindingDigest, long ProposerGrantRevision, long ProposerLifecycleRevision,
    long ProposerConflictRevision, Guid ReviewerEnrollmentId, long ReviewerGeneration, Guid ProposerEnrollmentId, long ProposerGeneration,
    DateTimeOffset ReviewedAt, DateTimeOffset ValidUntil)
{
    public override string ToString() => nameof(ReviewerIndependentReview);
}
public sealed record ReviewerEnrollment(Guid Id, long Generation, IdentityKey Actor, Guid HumanReference, Guid ScopeId,
    ReviewerEnrollmentState State, long Revision, IdentityKey ProposedBy, Guid ProposerHumanReference,
    DateTimeOffset? MfaValidatedAt, ReviewerIndependentReview? IndependentReview, DateTimeOffset? ReauthenticateAfter)
{
    public override string ToString() => nameof(ReviewerEnrollment);
}
public sealed record ReviewerLifecycleRequest(Guid OperationId, Guid EnrollmentId, long ExpectedRevision, ReviewerLifecycleAction Action, string ReasonCode)
{
    public override string ToString() => nameof(ReviewerLifecycleRequest);
}
public sealed record ReviewerLifecycleProposal(Guid OperationId, ReviewerEnrollment Previous, ReviewerEnrollment Next,
    IdentityKey Actor, string ReasonCode, DateTimeOffset ProposedAt, bool DisableAuthority, bool ReconcileSessions)
{
    public override string ToString() => nameof(ReviewerLifecycleProposal);
}
public sealed record ReviewerLifecycleEvaluation(ReviewerLifecycleError? Error, ReviewerLifecycleProposal? Proposal)
{
    public bool Allowed => Error is null && Proposal is not null;
}

// Offline proposals only. Does not enroll anyone, change grants, revoke sessions or enqueue work.
public sealed class OfflineReviewerLifecycle
{
    private readonly OfflineReviewTrust trust;
    private readonly TimeSpan independentReviewLifetime;
    private static string Binding(ReviewerEnrollment enrollment) => ReviewValues.Hash(new { enrollment.Id, enrollment.Generation,
        enrollment.Actor, enrollment.HumanReference, enrollment.ScopeId, enrollment.ProposedBy, enrollment.ProposerHumanReference,
        mfa = enrollment.MfaValidatedAt?.ToUniversalTime(), reauthenticate = enrollment.ReauthenticateAfter?.ToUniversalTime() });
    public OfflineReviewerLifecycle(OfflineReviewTrust trust, TimeSpan independentReviewLifetime)
    {
        ArgumentNullException.ThrowIfNull(trust);
        if (independentReviewLifetime <= TimeSpan.Zero) throw new ArgumentException("Explicit finite review lifetime is required.");
        this.trust = trust; this.independentReviewLifetime = independentReviewLifetime;
    }

    public ReviewerLifecycleEvaluation Evaluate(ReviewerEnrollment? enrollment, ReviewerLifecycleRequest? request,
        ReviewParticipant? actor, ReviewerIdentityProof? identityProof, VerificationAuthentication? targetMfa,
        ReviewAuthority? currentProposer, ReviewAuthority? currentIndependentReviewer, DateTimeOffset now)
        => EvaluateVerifiedTarget(enrollment, request, actor, identityProof,
            trust.Fresh(targetMfa, now) && targetMfa!.Actor == enrollment?.Actor ? targetMfa.AuthenticatedAt : null,
            currentProposer, currentIndependentReviewer, now);

    // Assembly-only seam for the v2 purpose/session/proof checker. Never manufactures operator-profile target claims.
    internal ReviewerLifecycleEvaluation EvaluateVerifiedTarget(ReviewerEnrollment? enrollment, ReviewerLifecycleRequest? request,
        ReviewParticipant? actor, ReviewerIdentityProof? identityProof, DateTimeOffset? targetAuthenticatedAt,
        ReviewAuthority? currentProposer, ReviewAuthority? currentIndependentReviewer, DateTimeOffset now)
    {
        static ReviewerLifecycleEvaluation Deny(ReviewerLifecycleError error) => new(error, null);
        if (enrollment is null || request is null || enrollment.Id == Guid.Empty || request.OperationId == Guid.Empty ||
            request.EnrollmentId != enrollment.Id || enrollment.Generation < 1 || enrollment.Revision < 0 || enrollment.Revision == long.MaxValue ||
            !trust.Identity(enrollment.Actor) || !trust.Identity(enrollment.ProposedBy) || enrollment.HumanReference == Guid.Empty ||
            enrollment.ProposerHumanReference == Guid.Empty || enrollment.ScopeId == Guid.Empty || !Enum.IsDefined(enrollment.State) ||
            !Enum.IsDefined(request.Action) || !ReviewValues.Code(request.ReasonCode)) return Deny(ReviewerLifecycleError.InvalidInput);
        if (request.ExpectedRevision != enrollment.Revision) return Deny(ReviewerLifecycleError.RevisionConflict);
        var next = (enrollment.State, request.Action) switch
        {
            (ReviewerEnrollmentState.Requested, ReviewerLifecycleAction.BindIdentity) => ReviewerEnrollmentState.IdentityBound,
            (ReviewerEnrollmentState.IdentityBound or ReviewerEnrollmentState.Suspended, ReviewerLifecycleAction.ValidateMfa) => ReviewerEnrollmentState.MfaValidated,
            (ReviewerEnrollmentState.MfaValidated, ReviewerLifecycleAction.Review) => ReviewerEnrollmentState.IndependentlyReviewed,
            (ReviewerEnrollmentState.IndependentlyReviewed, ReviewerLifecycleAction.Activate) => ReviewerEnrollmentState.Active,
            (ReviewerEnrollmentState.Active, ReviewerLifecycleAction.Suspend) => ReviewerEnrollmentState.Suspended,
            (not ReviewerEnrollmentState.Revoked, ReviewerLifecycleAction.Revoke) => ReviewerEnrollmentState.Revoked,
            _ => (ReviewerEnrollmentState?)null
        };
        if (next is null) return Deny(ReviewerLifecycleError.InvalidTransition);
        var capability = request.Action switch
        {
            ReviewerLifecycleAction.Suspend or ReviewerLifecycleAction.Revoke => ReviewCapability.SuspendAuthority,
            ReviewerLifecycleAction.Review => ReviewCapability.ApproveEnrollment,
            _ => ReviewCapability.ManageEnrollment
        };
        if (!trust.Acting(actor, enrollment.ScopeId, capability, now)) return Deny(ReviewerLifecycleError.AuthorityDenied);
        var denialOnly = request.Action is ReviewerLifecycleAction.Suspend or ReviewerLifecycleAction.Revoke;
        if (!denialOnly && (!OfflineReviewTrust.Distinct(actor!.Authority, enrollment.Actor, enrollment.HumanReference) ||
            enrollment.ProposedBy == enrollment.Actor || enrollment.ProposerHumanReference == enrollment.HumanReference))
            return Deny(ReviewerLifecycleError.IndependenceRequired);
        var candidate = enrollment with { State = next.Value, Revision = enrollment.Revision + 1 };
        if (denialOnly)
        {
            candidate = candidate with { MfaValidatedAt = null, IndependentReview = null, ReauthenticateAfter = now.ToUniversalTime() };
        }
        else
        {
            if (!trust.Current(currentProposer, enrollment.ScopeId, ReviewCapability.ManageEnrollment, now) ||
                currentProposer!.Actor != enrollment.ProposedBy || currentProposer.HumanReference != enrollment.ProposerHumanReference)
                return Deny(ReviewerLifecycleError.AuthorityDenied);
            if (request.Action == ReviewerLifecycleAction.BindIdentity)
            {
                if (identityProof is null || identityProof.Actor != enrollment.Actor || identityProof.HumanReference != enrollment.HumanReference ||
                    identityProof.ScopeId != enrollment.ScopeId || identityProof.ProvenanceId == Guid.Empty ||
                    !ReviewValues.Window(identityProof.VerifiedAt, identityProof.ValidUntil, now)) return Deny(ReviewerLifecycleError.ProofUnavailable);
                candidate = candidate with { MfaValidatedAt = null, IndependentReview = null };
            }
            else
            {
                if (targetAuthenticatedAt is null ||
                    enrollment.ReauthenticateAfter is { } after && targetAuthenticatedAt <= after) return Deny(ReviewerLifecycleError.ProofUnavailable);
                if (request.Action == ReviewerLifecycleAction.ValidateMfa)
                    candidate = candidate with { MfaValidatedAt = targetAuthenticatedAt, IndependentReview = null };
                else
                {
                    if (enrollment.MfaValidatedAt is not { } mfa || mfa > now || now - mfa > VerificationDecisionPolicy.AuthenticationLifetime + VerificationDecisionPolicy.ClockTolerance)
                        return Deny(ReviewerLifecycleError.ProofUnavailable);
                    if (request.Action == ReviewerLifecycleAction.Review)
                    {
                        if (!OfflineReviewTrust.Distinct(actor!.Authority, enrollment.ProposedBy, enrollment.ProposerHumanReference))
                            return Deny(ReviewerLifecycleError.IndependenceRequired);
                        if (ReviewValues.Deadline(now, independentReviewLifetime) is not { } until) return Deny(ReviewerLifecycleError.InvalidInput);
                        until = new[] { until, actor.Authority.ValidUntil, actor.Authority.CoverageValidUntil }.Min();
                        candidate = candidate with { IndependentReview = new(actor.Authority.Actor, actor.Authority.HumanReference,
                            actor.Authority.GrantRevision, actor.Authority.LifecycleRevision, actor.Authority.Conflicts.Revision,
                            candidate.Revision, Binding(candidate), currentProposer.GrantRevision, currentProposer.LifecycleRevision,
                            currentProposer.Conflicts.Revision, actor.Authority.EnrollmentId, actor.Authority.Generation,
                            currentProposer.EnrollmentId, currentProposer.Generation, now.ToUniversalTime(), until.ToUniversalTime()) };
                    }
                    else
                    {
                        var review = enrollment.IndependentReview;
                        if (review is null || review.EnrollmentRevision != enrollment.Revision || review.BindingDigest != Binding(enrollment) ||
                            review.ProposerGrantRevision != currentProposer.GrantRevision || review.ProposerLifecycleRevision != currentProposer.LifecycleRevision ||
                            review.ProposerEnrollmentId != currentProposer.EnrollmentId || review.ProposerGeneration != currentProposer.Generation ||
                            review.ProposerConflictRevision != currentProposer.Conflicts.Revision || !ReviewValues.Window(review.ReviewedAt, review.ValidUntil, now) ||
                            ReviewValues.Deadline(review.ReviewedAt, independentReviewLifetime) is not { } maximum || review.ValidUntil > maximum ||
                            !trust.Current(currentIndependentReviewer, enrollment.ScopeId, ReviewCapability.ApproveEnrollment, now) ||
                            currentIndependentReviewer!.Actor != review.Actor || currentIndependentReviewer.HumanReference != review.HumanReference ||
                            currentIndependentReviewer.EnrollmentId != review.ReviewerEnrollmentId || currentIndependentReviewer.Generation != review.ReviewerGeneration ||
                            currentIndependentReviewer.GrantRevision != review.GrantRevision || currentIndependentReviewer.LifecycleRevision != review.LifecycleRevision ||
                            currentIndependentReviewer.Conflicts.Revision != review.ConflictRevision ||
                            !OfflineReviewTrust.Distinct(currentIndependentReviewer, enrollment.ProposedBy, enrollment.ProposerHumanReference) ||
                            !OfflineReviewTrust.Distinct(currentIndependentReviewer, enrollment.Actor, enrollment.HumanReference))
                            return Deny(ReviewerLifecycleError.ProofUnavailable);
                    }
                }
            }
        }
        return new(null, new(request.OperationId, enrollment, candidate, actor!.Authority.Actor, request.ReasonCode,
            now.ToUniversalTime(), denialOnly, denialOnly));
    }
}
