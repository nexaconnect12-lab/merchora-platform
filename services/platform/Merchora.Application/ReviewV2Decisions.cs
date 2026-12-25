using Merchora.Domain;

namespace Merchora.Application.ReviewV2;

public static class ReviewV2Decisions
{
    public static bool Matches(ReviewV2Binding expected, ReviewBinding current) => expected.SellerRevision == current.SellerRevision &&
        expected.InputRevision == current.InputRevision && expected.PolicyId == current.PolicyId && expected.PolicyVersion == current.PolicyVersion &&
        expected.SelectionRevision == current.SelectionRevision && expected.PolicyDigest == current.PolicyDigest && expected.BundleDigest == current.BundleDigest;

    // Trusted current snapshots only. Persistence must lock/reload every dependency before invoking this evaluator.
    public static ReviewEligibilityError? Evaluate(OfflineReviewTrust trust, OfflineReviewPolicy policy, ReviewPolicySelection selection,
        ReviewInputBundle input, ReviewV2DecisionCommand command, ReviewV2CallerFacts caller, ReviewAuthority authority,
        ReviewV2CaseDecisionPermission granted, ReviewCompletion? completion, ReviewAuthority? completer, DateTimeOffset now)
    {
        var auth = new VerificationAuthentication(caller.Actor, caller.Audience, caller.Client, caller.Assurance, caller.AuthenticatedAt,
            caller.IssuedAt, caller.ExpiresAt, true, true, VerificationPermission.None);
        var participant = new ReviewParticipant(auth, caller.Roles.Capabilities, authority); var eligibility = new OfflineReviewEligibility(trust);
        if (caller.Purpose != ReviewV2Purpose.BusinessReview || caller.Roles.Purpose != caller.Purpose || !ReviewV2Canonical.Known(granted) ||
            !trust.Acting(participant, policy.ScopeId, ReviewCapability.Read, now)) return ReviewEligibilityError.AuthorityDenied;
        if (!OfflineReviewTrust.Target(authority, input.Target)) return ReviewEligibilityError.ConflictDenied;
        if (!Matches(command.Binding, input.Binding(policy, selection)) || input.Target.SellerId != command.Route.SellerId || input.Target.CaseId != command.Route.CaseId ||
            input.Target.Revision == long.MaxValue) return ReviewEligibilityError.BindingConflict;
        if (eligibility.InspectInputs(policy, selection, input, now) is { } error) return error;
        if (!policy.Reasons.Supports(command.ReasonCode, command.Command) || SellerVerificationTransitions.Target(input.Target.Status, command.Command) is null)
            return ReviewEligibilityError.BindingConflict;
        var permission = command.Command switch { VerificationCommand.Suspend => ReviewV2CaseDecisionPermission.Suspend,
            VerificationCommand.Reopen => ReviewV2CaseDecisionPermission.Reopen, _ => ReviewV2CaseDecisionPermission.None };
        if (permission != ReviewV2CaseDecisionPermission.None)
        {
            if ((granted & caller.Roles.DecisionPermissions & permission) != permission) return ReviewEligibilityError.AuthorityDenied;
        }
        else if (!trust.Acting(participant, policy.ScopeId, ReviewCapability.Read | ReviewCapability.Decide, now)) return ReviewEligibilityError.AuthorityDenied;
        if (command.Command == VerificationCommand.Approve)
        {
            if (completion?.Id != command.CompletionId) return ReviewEligibilityError.CompletionUnavailable;
            return eligibility.Approve(policy, selection, input, input.Binding(policy, selection), completion, completer, participant, command.ReasonCode, now);
        }
        return command.CompletionId is null ? null : ReviewEligibilityError.InvalidInput;
    }
}
