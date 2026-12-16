using System.Buffers;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Merchora.Domain;

namespace Merchora.Application.ReviewV2;

public sealed record ReviewV2AuthorityPins(string ContextDigest, string ProspectiveGrantDigest)
{
    public override string ToString() => nameof(ReviewV2AuthorityPins);
}
public static class ReviewV2Canonical
{
    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
    private static string Id(Guid value) => value.ToString("D");
    private static object Actor(IdentityKey actor) => new { issuer = actor.Issuer, subject = actor.Subject };
    private static bool Identity(IdentityKey? actor) => actor is not null && UserProfile.IsValidIdentity(actor.Issuer, actor.Subject);
    private static object? Independent(ReviewerIndependentReview? value) => value is null ? null : new { actor = Actor(value.Actor), human = Id(value.HumanReference),
        grant = Number(value.GrantRevision), lifecycle = Number(value.LifecycleRevision), conflicts = Number(value.ConflictRevision), revision = Number(value.EnrollmentRevision),
        value.BindingDigest, proposerGrant = Number(value.ProposerGrantRevision), proposerLifecycle = Number(value.ProposerLifecycleRevision), proposerConflicts = Number(value.ProposerConflictRevision),
        reviewerEnrollment = Id(value.ReviewerEnrollmentId), reviewerGeneration = Number(value.ReviewerGeneration), proposerEnrollment = Id(value.ProposerEnrollmentId),
        proposerGeneration = Number(value.ProposerGeneration), reviewedUtcTicks = Number(value.ReviewedAt.UtcTicks), untilUtcTicks = Number(value.ValidUntil.UtcTicks) };
    private static string Hash<T>(string format, T value)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer)) JsonSerializer.Serialize(writer, new { format, value });
        return Convert.ToHexStringLower(SHA256.HashData(buffer.WrittenSpan));
    }
    private static object Binding(ReviewV2Binding value) => new { sellerRevision = Number(value.SellerRevision), inputRevision = Number(value.InputRevision),
        policyId = Id(value.PolicyId), policyVersion = Number(value.PolicyVersion), selectionRevision = Number(value.SelectionRevision),
        policyDigest = value.PolicyDigest, bundleDigest = value.BundleDigest };

    // Domain-separated from internal JSONB and legacy digests. Proof handles are replaceable preconditions, not immutable command fields.
    public static bool TryCommand(ReviewV2Command? command, IdentityKey? actor, out string? digest)
    {
        digest = null; if (command is null || !Identity(actor)) return false;
        var route = command.Route; var profile = ReviewV2Profile.For(route.Purpose);
        var root = new { contractVersion = "2", purpose = route.Purpose.ToString(), profile.Client, profile.Audience,
            actor = Actor(actor!), operationId = Id(command.OperationId), sellerId = Id(route.SellerId), caseId = Id(route.CaseId), enrollmentId = Id(route.EnrollmentId) };
        digest = command switch
        {
            ReviewV2CompletionCommand value => Hash("merchora-review-v2/command/1", new { root, family = "Completion", completionId = Id(value.CompletionId),
                binding = Binding(value.Binding), findings = value.Findings.Select(x => new { criterionCode = x.CriterionCode, outcome = "Satisfied", evidenceRef = Id(x.EvidenceReference) }) }),
            ReviewV2DecisionCommand value => Hash("merchora-review-v2/command/1", new { root, family = "Decision", binding = Binding(value.Binding),
                command = value.Command.ToString(), reasonCode = value.ReasonCode, completionId = value.CompletionId is { } id ? Id(id) : null }),
            ReviewV2LifecycleCommand value => Hash("merchora-review-v2/command/1", new { root, family = "Lifecycle", expectedRevision = Number(value.ExpectedRevision),
                generation = Number(value.Generation), authorityBindingDigest = value.AuthorityBindingDigest, action = value.Action.ToString(), reasonCode = value.ReasonCode }),
            _ => null
        };
        return digest is not null;
    }
    public static bool TryAuthority(ReviewerEnrollment? enrollment, ReviewAuthority? authority, ReviewV2CaseDecisionPermission decisions, out ReviewV2AuthorityPins? pins)
    {
        pins = null;
        if (enrollment is null || authority is null || authority.Conflicts is not { } conflicts || !Identity(authority.Actor) ||
            !Identity(conflicts.ReviewedBy) || !Identity(enrollment.ProposedBy) || authority.HumanReference == Guid.Empty || authority.ConflictReviewerHumanReference == Guid.Empty ||
            authority.EnrollmentId == Guid.Empty || authority.ScopeId == Guid.Empty || authority.Generation < 1 || authority.GrantRevision < 0 || authority.LifecycleRevision < 0 ||
            !Enum.IsDefined(authority.State) || authority.Active && authority.State != ReviewerEnrollmentState.Active ||
            !ReviewValues.Known(authority.Capabilities) || !Known(decisions) || conflicts.Revision < 0 || conflicts.Actor != authority.Actor ||
            conflicts.PublicProfileIds.Contains(Guid.Empty) || conflicts.RelatedSellerIds.Contains(Guid.Empty) || authority.ValidFrom >= authority.ValidUntil ||
            authority.CoverageValidUntil <= authority.ValidFrom || enrollment.Id != authority.EnrollmentId || enrollment.Actor != authority.Actor || enrollment.HumanReference != authority.HumanReference ||
            enrollment.ScopeId != authority.ScopeId || enrollment.Generation != authority.Generation || enrollment.State != authority.State || enrollment.Revision != authority.LifecycleRevision ||
            enrollment.ProposerHumanReference == Guid.Empty || enrollment.IndependentReview is { } reviewed && (!Identity(reviewed.Actor) || reviewed.HumanReference == Guid.Empty ||
                reviewed.GrantRevision < 0 || reviewed.LifecycleRevision < 0 || reviewed.ConflictRevision < 0 || reviewed.EnrollmentRevision < 0 ||
                !ReviewV2Syntax.Digest(reviewed.BindingDigest) || reviewed.ProposerGrantRevision < 0 || reviewed.ProposerLifecycleRevision < 0 || reviewed.ProposerConflictRevision < 0 ||
                reviewed.ReviewerEnrollmentId == Guid.Empty || reviewed.ProposerEnrollmentId == Guid.Empty || reviewed.ReviewerGeneration < 1 || reviewed.ProposerGeneration < 1 ||
                reviewed.ReviewedAt >= reviewed.ValidUntil)) return false;
        var grant = new { target = Actor(authority.Actor), human = Id(authority.HumanReference), scope = Id(authority.ScopeId), enrollmentId = Id(authority.EnrollmentId),
            generation = Number(authority.Generation), grantRevision = Number(authority.GrantRevision), capabilities = Number((long)authority.Capabilities),
            decisionPermissions = Number((long)decisions), fromUtcTicks = Number(authority.ValidFrom.UtcTicks), untilUtcTicks = Number(authority.ValidUntil.UtcTicks),
            coverageUntilUtcTicks = Number(authority.CoverageValidUntil.UtcTicks), conflictRevision = Number(conflicts.Revision), conflicts.Active, conflicts.CoverageReviewed,
            reviewedBy = Actor(conflicts.ReviewedBy), reviewedHuman = Id(authority.ConflictReviewerHumanReference),
            profiles = conflicts.PublicProfileIds.Select(Id).Order(StringComparer.Ordinal), sellers = conflicts.RelatedSellerIds.Select(Id).Order(StringComparer.Ordinal) };
        var prospective = Hash("merchora-review-v2/prospective-grant/1", grant);
        var context = Hash("merchora-review-v2/authority-context/1", new { prospective, revision = Number(enrollment.Revision), state = enrollment.State.ToString(), authority.Active,
            proposer = Actor(enrollment.ProposedBy), proposerHuman = Id(enrollment.ProposerHumanReference),
            mfaUtcTicks = enrollment.MfaValidatedAt is { } mfa ? Number(mfa.UtcTicks) : null,
            recoveryUtcTicks = enrollment.ReauthenticateAfter is { } recovery ? Number(recovery.UtcTicks) : null, independentReview = Independent(enrollment.IndependentReview) });
        pins = new(context, prospective); return true;
    }
    public static bool Known(ReviewV2CaseDecisionPermission value) => (value & ~(ReviewV2CaseDecisionPermission.Suspend | ReviewV2CaseDecisionPermission.Reopen)) == 0;
}
