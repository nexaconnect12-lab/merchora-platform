using Merchora.Domain;

namespace Merchora.Application;

public sealed class OfflineReviewTrust
{
    private readonly string issuer, audience, client;
    public OfflineReviewTrust(string administratorIssuer, string publicIssuer, string audience, string client)
    {
        // Reuse the shipped profile's configuration validation; no services or token parsing.
        _ = new VerificationDecisionPolicy(administratorIssuer, publicIssuer, audience, client, VerificationReasonCatalog.Empty);
        issuer = administratorIssuer; this.audience = audience; this.client = client;
    }
    internal bool Identity(IdentityKey? actor) => actor is not null && actor.Issuer == issuer && UserProfile.IsValidIdentity(actor.Issuer, actor.Subject);
    public bool Fresh(VerificationAuthentication? auth, DateTimeOffset now) => auth is not null && Identity(auth.Actor) &&
        auth.Audience == audience && auth.AuthorizedParty == client && auth.HumanBrowserAuthentication && auth.UnambiguousClaims &&
        auth.Assurance == VerificationDecisionPolicy.RequiredAssurance && auth.AuthenticatedAt is { } authenticated &&
        auth.IssuedAt is { } issued && auth.ExpiresAt is { } expires &&
        issued - now <= VerificationDecisionPolicy.ClockTolerance && expires > issued &&
        expires - issued <= VerificationDecisionPolicy.TokenLifetime && now - expires <= VerificationDecisionPolicy.ClockTolerance &&
        authenticated - now <= VerificationDecisionPolicy.ClockTolerance && authenticated - issued <= VerificationDecisionPolicy.ClockTolerance &&
        now - authenticated <= VerificationDecisionPolicy.AuthenticationLifetime + VerificationDecisionPolicy.ClockTolerance;

    public bool Current(ReviewAuthority? authority, Guid scope, ReviewCapability required, DateTimeOffset now)
    {
        if (authority is null || scope == Guid.Empty || !Identity(authority.Actor) || authority.HumanReference == Guid.Empty ||
            authority.ScopeId != scope || authority.State != ReviewerEnrollmentState.Active || !authority.Active ||
            authority.GrantRevision < 0 || authority.LifecycleRevision < 0 || authority.EnrollmentId == Guid.Empty || authority.Generation < 1 ||
            authority.ConflictReviewerHumanReference == Guid.Empty || authority.ConflictReviewerHumanReference == authority.HumanReference ||
            !ReviewValues.Known(required) || required == ReviewCapability.None ||
            !ReviewValues.Known(authority.Capabilities) || (authority.Capabilities & required) != required ||
            !ReviewValues.Window(authority.ValidFrom, authority.ValidUntil, now) || authority.CoverageValidUntil <= now) return false;
        var conflicts = authority.Conflicts;
        return conflicts is not null && conflicts.Actor == authority.Actor && Identity(conflicts.ReviewedBy) &&
            conflicts.ReviewedBy != authority.Actor && conflicts.Active && conflicts.CoverageReviewed && conflicts.Revision >= 0 &&
            !conflicts.PublicProfileIds.Contains(Guid.Empty) && !conflicts.RelatedSellerIds.Contains(Guid.Empty);
    }
    public bool Acting(ReviewParticipant? actor, Guid scope, ReviewCapability required, DateTimeOffset now) => actor is not null &&
        Fresh(actor.Authentication, now) && actor.Authentication.Actor == actor.Authority?.Actor &&
        ReviewValues.Known(actor.SignedCapabilities) && (actor.SignedCapabilities & required) == required && Current(actor.Authority, scope, required, now);
    internal static bool Target(ReviewAuthority authority, VerificationCase target) =>
        !authority.Conflicts.PublicProfileIds.Contains(target.OwnerProfileId) && !authority.Conflicts.PublicProfileIds.Contains(target.SubmitterProfileId) &&
        !authority.Conflicts.RelatedSellerIds.Contains(target.SellerId);
    internal static bool Distinct(ReviewAuthority first, IdentityKey second, Guid secondHuman) =>
        first.Actor != second && first.HumanReference != secondHuman && secondHuman != Guid.Empty;
}

// A positive eligibility result/proposal has no business effects. All facts are trusted snapshots.
public sealed class OfflineReviewEligibility
{
    private readonly OfflineReviewTrust trust;
    public OfflineReviewEligibility(OfflineReviewTrust trust) { ArgumentNullException.ThrowIfNull(trust); this.trust = trust; }
    public ReviewEligibilityError? InspectInputs(OfflineReviewPolicy? policy, ReviewPolicySelection? selection, ReviewInputBundle? bundle, DateTimeOffset now)
        => Inputs(policy, selection, bundle, now, forCompletion: false);
    private static ReviewEligibilityError? Inputs(OfflineReviewPolicy? policy, ReviewPolicySelection? selection, ReviewInputBundle? bundle, DateTimeOffset now, bool forCompletion = true)
    {
        if (policy is null || selection is null || selection.State != ReviewPolicyState.Active || selection.PolicyId != policy.Id ||
            selection.PolicyDigest != policy.Digest || selection.ScopeId != policy.ScopeId || selection.Revision < 0 ||
            !ReviewValues.Window(selection.ValidFrom, selection.ValidUntil, now)) return ReviewEligibilityError.PolicyUnavailable;
        if (bundle is null || bundle.ScopeId != policy.ScopeId || bundle.InputRevision < 0) return ReviewEligibilityError.InvalidInput;
        var target = bundle.Target;
        if (target.SellerId == Guid.Empty || target.CaseId == Guid.Empty || target.TenantId == Guid.Empty || target.OwnerProfileId == Guid.Empty ||
            target.SubmitterProfileId == Guid.Empty || target.Revision < 0 || !target.Eligible || !Enum.IsDefined(target.Status) ||
            forCompletion && (target.Revision == long.MaxValue || target.Status != SellerVerificationStatus.PendingVerification)) return ReviewEligibilityError.BindingConflict;
        if (bundle.Evidence.Length != policy.Criteria.Length || bundle.Evidence.Select(x => x.Id).Distinct().Count() != bundle.Evidence.Length ||
            bundle.Evidence.Select(x => x.CriterionCode).Distinct(StringComparer.Ordinal).Count() != bundle.Evidence.Length)
            return ReviewEligibilityError.EvidenceUnavailable;
        foreach (var criterion in policy.Criteria)
        {
            var evidence = bundle.Evidence.SingleOrDefault(x => x.CriterionCode == criterion.Code);
            if (evidence is null || evidence.Id == Guid.Empty || evidence.ObjectVersion == Guid.Empty || evidence.ProvenanceId == Guid.Empty ||
                !ReviewValues.Digest(evidence.Digest) || evidence.EvidenceType != criterion.EvidenceType || evidence.RetentionClass != criterion.RetentionClass ||
                evidence.Withdrawn || !ReviewValues.Window(evidence.CapturedAt, evidence.ExpiresAt, now) ||
                evidence.RetainUntil < evidence.ExpiresAt || now - evidence.CapturedAt >= criterion.MaximumAge)
                return ReviewEligibilityError.EvidenceUnavailable;
        }
        return null;
    }
    private static bool Findings(OfflineReviewPolicy policy, ReviewInputBundle bundle, System.Collections.Immutable.ImmutableArray<ReviewFinding> findings) =>
        !findings.IsDefault && findings.Length == policy.Criteria.Length && findings.All(x => x is not null) &&
        findings.Select(x => x.CriterionCode).Distinct(StringComparer.Ordinal).Count() == findings.Length &&
        policy.Criteria.All(criterion => findings.Any(f => f.CriterionCode == criterion.Code && f.Outcome == ReviewFindingOutcome.Satisfied &&
            bundle.Evidence.Any(e => e.CriterionCode == f.CriterionCode && e.Id == f.EvidenceId)));

    public ReviewCompletionEvaluation Complete(OfflineReviewPolicy? policy, ReviewPolicySelection? selection, ReviewInputBundle? bundle,
        ReviewCompletionRequest? request, ReviewParticipant? actor, DateTimeOffset now)
    {
        static ReviewCompletionEvaluation Deny(ReviewEligibilityError error) => new(error, null);
        if (Inputs(policy, selection, bundle, now) is { } inputError) return Deny(inputError);
        if (request is null || request.OperationId == Guid.Empty || request.CompletionId == Guid.Empty) return Deny(ReviewEligibilityError.InvalidInput);
        if (!trust.Acting(actor, policy!.ScopeId, ReviewCapability.Read | ReviewCapability.Complete, now)) return Deny(ReviewEligibilityError.AuthorityDenied);
        if (!OfflineReviewTrust.Target(actor!.Authority, bundle!.Target)) return Deny(ReviewEligibilityError.ConflictDenied);
        var binding = bundle.Binding(policy, selection!);
        if (binding != request.Expected) return Deny(ReviewEligibilityError.BindingConflict);
        if (!Findings(policy, bundle, request.Findings)) return Deny(ReviewEligibilityError.FindingsIncomplete);
        if (ReviewValues.Deadline(now, policy.CompletionLifetime) is not { } deadline) return Deny(ReviewEligibilityError.InvalidInput);
        deadline = new[] { deadline, selection!.ValidUntil, actor.Authority.ValidUntil, actor.Authority.CoverageValidUntil,
            bundle.Evidence.Min(e => e.ExpiresAt), bundle.Evidence.Min(e => ReviewValues.Deadline(e.CapturedAt,
                policy.Criteria.Single(c => c.Code == e.CriterionCode).MaximumAge) ?? DateTimeOffset.MaxValue) }.Min();
        return new(null, new(request.OperationId, request.CompletionId, binding, actor.Authority.Actor, actor.Authority.HumanReference,
            actor.Authority.GrantRevision, actor.Authority.LifecycleRevision, actor.Authority.EnrollmentId, actor.Authority.Generation, actor.Authority.Conflicts.Revision,
            actor.Authentication.Assurance, actor.Authentication.AuthenticatedAt!.Value.ToUniversalTime(), now.ToUniversalTime(), deadline.ToUniversalTime(),
            request.Findings, ReviewValues.Hash(request.Findings), false));
    }

    public ReviewCompletionState CompletionState(OfflineReviewPolicy? policy, ReviewPolicySelection? selection, ReviewInputBundle? bundle,
        ReviewCompletion? completion, ReviewAuthority? currentCompleter, DateTimeOffset now)
    {
        if (completion is null) return ReviewCompletionState.Missing;
        if (completion.Withdrawn) return ReviewCompletionState.Withdrawn;
        if (completion.ValidUntil <= now) return ReviewCompletionState.Expired;
        if (Inputs(policy, selection, bundle, now) is not null || completion.Binding != bundle!.Binding(policy!, selection!) ||
            completion.Id == Guid.Empty || completion.OperationId == Guid.Empty || completion.CompletedAt > now ||
            completion.Assurance != VerificationDecisionPolicy.RequiredAssurance ||
            completion.AuthenticatedAt - completion.CompletedAt > VerificationDecisionPolicy.ClockTolerance ||
            completion.CompletedAt - completion.AuthenticatedAt > VerificationDecisionPolicy.AuthenticationLifetime + VerificationDecisionPolicy.ClockTolerance ||
            !trust.Current(currentCompleter, policy!.ScopeId, ReviewCapability.Read | ReviewCapability.Complete, now) ||
            currentCompleter!.Actor != completion.Actor || currentCompleter.HumanReference != completion.HumanReference ||
            currentCompleter.GrantRevision != completion.GrantRevision || currentCompleter.LifecycleRevision != completion.LifecycleRevision ||
            currentCompleter.EnrollmentId != completion.EnrollmentId || currentCompleter.Generation != completion.Generation ||
            currentCompleter.Conflicts.Revision != completion.ConflictRevision || !OfflineReviewTrust.Target(currentCompleter, bundle.Target) ||
            !Findings(policy, bundle, completion.Findings) || completion.FindingsDigest != ReviewValues.Hash(completion.Findings) ||
            ReviewValues.Deadline(completion.CompletedAt, policy.CompletionLifetime) is not { } maximum || completion.ValidUntil > maximum ||
            completion.ValidUntil <= completion.CompletedAt || completion.CompletedAt < selection!.ValidFrom ||
            completion.CompletedAt < currentCompleter.ValidFrom || completion.ValidUntil > selection.ValidUntil ||
            completion.ValidUntil > currentCompleter.ValidUntil || completion.ValidUntil > currentCompleter.CoverageValidUntil ||
            bundle.Evidence.Any(e => completion.ValidUntil > e.ExpiresAt ||
                ReviewValues.Deadline(e.CapturedAt, policy.Criteria.Single(c => c.Code == e.CriterionCode).MaximumAge) is { } age && completion.ValidUntil > age))
            return ReviewCompletionState.Stale;
        return ReviewCompletionState.Effective;
    }

    public ReviewEligibilityError? Approve(OfflineReviewPolicy? policy, ReviewPolicySelection? selection, ReviewInputBundle? bundle,
        ReviewBinding? expected, ReviewCompletion? completion, ReviewAuthority? currentCompleter, ReviewParticipant? decider, string reasonCode, DateTimeOffset now)
    {
        if (Inputs(policy, selection, bundle, now) is { } inputError) return inputError;
        // Independence is an explicit synthetic configuration choice; unresolved/disabled separation fails closed for this slice.
        if (!policy!.IndependentHumansRequired) return ReviewEligibilityError.IndependenceRequired;
        if (!policy.Reasons.Supports(reasonCode, VerificationCommand.Approve)) return ReviewEligibilityError.PolicyUnavailable;
        if (!trust.Acting(decider, policy.ScopeId, ReviewCapability.Read | ReviewCapability.Decide, now)) return ReviewEligibilityError.AuthorityDenied;
        if (!OfflineReviewTrust.Target(decider!.Authority, bundle!.Target)) return ReviewEligibilityError.ConflictDenied;
        if (expected != bundle.Binding(policy, selection!)) return ReviewEligibilityError.BindingConflict;
        if (CompletionState(policy, selection, bundle, completion, currentCompleter, now) != ReviewCompletionState.Effective)
            return ReviewEligibilityError.CompletionUnavailable;
        return OfflineReviewTrust.Distinct(decider.Authority, completion!.Actor, completion.HumanReference) ? null : ReviewEligibilityError.IndependenceRequired;
    }
}
