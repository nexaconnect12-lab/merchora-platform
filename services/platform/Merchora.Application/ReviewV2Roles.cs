namespace Merchora.Application.ReviewV2;

public sealed record ReviewV2Profile(string Client, string Audience, string Scheme)
{
    public static ReviewV2Profile For(ReviewV2Purpose purpose) => purpose switch
    {
        ReviewV2Purpose.BusinessReview => new("fixture-review-web-v2", "merchora-review-api-v2", "VerificationReviewV2"),
        ReviewV2Purpose.SecurityManagement => new("fixture-review-security-web-v2", "merchora-review-security-api-v2", "VerificationReviewSecurityV2"),
        ReviewV2Purpose.CandidateAttestation => new("fixture-review-enrollment-v2", "merchora-review-enrollment-proof-v2", "VerificationEnrollmentProofV2"),
        _ => throw new ArgumentException("Unknown purpose.")
    };
}
public sealed class ReviewV2RoleSet
{
    public ReviewV2Purpose Purpose { get; }
    public ReviewCapability Capabilities { get; }
    public ReviewV2CaseDecisionPermission DecisionPermissions { get; }
    internal ReviewV2RoleSet(ReviewV2Purpose purpose, ReviewCapability capabilities, ReviewV2CaseDecisionPermission decisions)
        => (Purpose, Capabilities, DecisionPermissions) = (purpose, capabilities, decisions);
    public override string ToString() => nameof(ReviewV2RoleSet);
}
public static class ReviewV2RoleMapping
{
    // Caller must first validate the signature/exact purpose/client/audience and select ONLY that resource's role array.
    // This pure mapper is not a JWT/principal parser or authorization decision.
    public static bool TryMap(ReviewV2Purpose purpose, IEnumerable<string>? roles, out ReviewV2RoleSet? mapped)
    {
        mapped = null;
        if (purpose is not (ReviewV2Purpose.BusinessReview or ReviewV2Purpose.SecurityManagement) || roles is null) return false;
        var names = roles.Take(33).ToArray();
        if (names.Length is < 1 or > 32 || names.Distinct(StringComparer.Ordinal).Count() != names.Length) return false;
        var capabilities = ReviewCapability.None; var decisions = ReviewV2CaseDecisionPermission.None;
        foreach (var name in names)
        {
            if (purpose == ReviewV2Purpose.BusinessReview)
            {
                switch (name)
                {
                    case "review.read": capabilities |= ReviewCapability.Read; break;
                    case "review.complete": capabilities |= ReviewCapability.Complete; break;
                    case "review.decide": capabilities |= ReviewCapability.Decide; break;
                    case "review.decision.suspend": decisions |= ReviewV2CaseDecisionPermission.Suspend; break;
                    case "review.decision.reopen": decisions |= ReviewV2CaseDecisionPermission.Reopen; break;
                    default: return false;
                }
            }
            else
            {
                switch (name)
                {
                    case "review.enrollment.manage": capabilities |= ReviewCapability.ManageEnrollment; break;
                    case "review.enrollment.approve": capabilities |= ReviewCapability.ApproveEnrollment; break;
                    case "review.authority.deny": capabilities |= ReviewCapability.SuspendAuthority; break;
                    default: return false;
                }
            }
        }
        mapped = new(purpose, capabilities, decisions); return true;
    }
}
