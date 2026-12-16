using Merchora.Application;
using Merchora.Domain;
using Xunit;

namespace Merchora.Tests;

public sealed class OfflineReviewEligibilityTests
{
    internal const string Issuer = "https://identity.test/realms/offline-admin", PublicIssuer = "https://identity.test/realms/offline-public";
    internal static readonly DateTimeOffset Now = new(2026, 12, 16, 0, 0, 0, TimeSpan.Zero);
    internal static Guid G(int value) => Guid.Parse($"00000000-0000-0000-0000-{value:000000000000}");
    internal static IdentityKey Identity(string subject) => new(Issuer, subject);
    internal const ReviewCapability All = ReviewCapability.Read | ReviewCapability.Complete | ReviewCapability.Decide |
        ReviewCapability.ManageEnrollment | ReviewCapability.ApproveEnrollment | ReviewCapability.SuspendAuthority;
    internal static OfflineReviewTrust Trust() => new(Issuer, PublicIssuer, "fixture-api", "fixture-web");
    internal static VerificationAuthentication Auth(IdentityKey actor, DateTimeOffset? clock = null)
    {
        var now = clock ?? Now;
        return new(actor, "fixture-api", "fixture-web", VerificationDecisionPolicy.RequiredAssurance,
            now.AddMinutes(-1), now.AddMinutes(-1), now.AddMinutes(4), true, true, VerificationPermission.None);
    }
    internal static VerificationConflictDeclaration Conflicts(IdentityKey actor, long revision = 7, Guid[]? profiles = null, Guid[]? sellers = null,
        bool reviewed = true) => new(actor, Identity("independent-conflict-peer"), true, reviewed, revision, profiles ?? [], sellers ?? []);
    internal static ReviewAuthority Authority(string subject = "completer", int human = 50) => new(Identity(subject), G(human), G(1),
        ReviewerEnrollmentState.Active, true, All, 3, 4, Now.AddDays(-1), Now.AddHours(2), Now.AddHours(2), Conflicts(Identity(subject)), G(human + 100), 1, G(200));
    internal static ReviewParticipant Participant(ReviewAuthority authority, DateTimeOffset? clock = null) => new(Auth(authority.Actor, clock), All, authority);
    internal static OfflineReviewPolicy Policy(bool independent = true, TimeSpan? lifetime = null, long version = 1) => new(G(2), version, G(1),
        lifetime ?? TimeSpan.FromHours(1), independent, [new("fixture_identity", "fixture_record", "fixture_retention", TimeSpan.FromHours(3))],
        [new("fixture_approve", VerificationCommand.Approve)]);
    internal static ReviewPolicySelection Selection(OfflineReviewPolicy policy) => new(policy.Id, policy.Digest, policy.ScopeId, 8,
        ReviewPolicyState.Active, Now.AddHours(-1), Now.AddHours(2));
    internal static ReviewEvidenceReference Evidence() => new(G(3), "fixture_identity", "fixture_record", "fixture_retention", G(4), new('a', 64),
        G(5), Now.AddMinutes(-2), Now.AddHours(3), Now.AddDays(1), false);
    internal static VerificationCase Target() => new(G(6), G(7), G(8), G(9), G(10), SellerVerificationStatus.PendingVerification, 12, true, false);
    internal static ReviewInputBundle Bundle(VerificationCase? target = null, long revision = 13, params ReviewEvidenceReference[] evidence)
        => new(G(1), target ?? Target(), revision, evidence.Length == 0 ? [Evidence()] : evidence);
    private static ReviewCompletionRequest Request(OfflineReviewPolicy policy, ReviewPolicySelection selection, ReviewInputBundle bundle,
        params ReviewFinding[] findings) => new(G(11), G(12), bundle.Binding(policy, selection), findings.Length == 0 ? [new("fixture_identity", ReviewFindingOutcome.Satisfied, G(3))] : findings);
    private static ReviewCompletion Complete(OfflineReviewPolicy? policy = null, ReviewInputBundle? bundle = null)
    {
        policy ??= Policy(); bundle ??= Bundle(); var selection = Selection(policy);
        var result = new OfflineReviewEligibility(Trust()).Complete(policy, selection, bundle, Request(policy, selection, bundle), Participant(Authority()), Now);
        Assert.True(result.Allowed); return Assert.IsType<ReviewCompletion>(result.Proposal);
    }

    [Fact]
    public void ExplicitCompletionIsDeterministicAndDoesNotRequireLegacyReadyFlag()
    {
        var policy = Policy(); var selection = Selection(policy); var bundle = Bundle(); var request = Request(policy, selection, bundle); var actor = Participant(Authority());
        var evaluator = new OfflineReviewEligibility(Trust()); var first = evaluator.Complete(policy, selection, bundle, request, actor, Now);
        Assert.Equal(first, evaluator.Complete(policy, selection, bundle, request, actor, Now));
        Assert.True(first.Allowed); var completion = Assert.IsType<ReviewCompletion>(first.Proposal);
        Assert.Equal(request.Expected, completion.Binding); Assert.Equal(Now.AddHours(1), completion.ValidUntil);
        Assert.Equal(actor.Authority.Actor, completion.Actor); Assert.Equal(3, completion.GrantRevision); Assert.Equal(4, completion.LifecycleRevision);
        Assert.Equal(7, completion.ConflictRevision); Assert.False(bundle.Target.ReviewCompleted); Assert.Equal(12, bundle.Target.Revision);
        Assert.Equal(SellerVerificationStatus.PendingVerification, bundle.Target.Status);
        Assert.Equal(ReviewCompletionState.Effective, evaluator.CompletionState(policy, selection, bundle, completion, Authority(), Now));
    }

    [Theory]
    [InlineData(ReviewPolicyState.Draft)] [InlineData(ReviewPolicyState.Approved)] [InlineData(ReviewPolicyState.Retired)] [InlineData((ReviewPolicyState)99)]
    public void NonactivePolicyNeverCompletes(ReviewPolicyState state)
    {
        var policy = Policy(); var selection = Selection(policy) with { State = state }; var bundle = Bundle();
        var result = new OfflineReviewEligibility(Trust()).Complete(policy, selection, bundle, Request(policy, selection, bundle), Participant(Authority()), Now);
        Assert.Equal(ReviewEligibilityError.PolicyUnavailable, result.Error); Assert.Null(result.Proposal);
    }

    [Fact]
    public void MissingExpiredAmbiguousOrChangedPolicyBindingDenies()
    {
        var policy = Policy(); var selection = Selection(policy); var bundle = Bundle(); var evaluator = new OfflineReviewEligibility(Trust());
        Assert.False(evaluator.Complete(null, selection, bundle, Request(policy, selection, bundle), Participant(Authority()), Now).Allowed);
        foreach (var bad in new[] { selection with { PolicyId = G(90) }, selection with { PolicyDigest = new('b', 64) }, selection with { ScopeId = G(90) },
            selection with { Revision = -1 }, selection with { ValidUntil = Now }, selection with { ValidFrom = Now.AddTicks(1) } })
            Assert.Equal(ReviewEligibilityError.PolicyUnavailable, evaluator.Complete(policy, bad, bundle, Request(policy, bad, bundle), Participant(Authority()), Now).Error);
    }

    [Theory]
    [InlineData("withdrawn")] [InlineData("expired")] [InlineData("future")] [InlineData("age")] [InlineData("retention")]
    [InlineData("digest")] [InlineData("version")] [InlineData("provenance")] [InlineData("type")] [InlineData("criterion")]
    public void UnsuitableEvidenceCannotEstablishReadiness(string fault)
    {
        var evidence = Evidence(); evidence = fault switch
        {
            "withdrawn" => evidence with { Withdrawn = true }, "expired" => evidence with { ExpiresAt = Now },
            "future" => evidence with { CapturedAt = Now.AddTicks(1) }, "age" => evidence with { CapturedAt = Now.AddHours(-3) },
            "retention" => evidence with { RetainUntil = Now }, "digest" => evidence with { Digest = "untrusted" },
            "version" => evidence with { ObjectVersion = Guid.Empty }, "provenance" => evidence with { ProvenanceId = Guid.Empty },
            "type" => evidence with { EvidenceType = "wrong_type" }, _ => evidence with { CriterionCode = "unrecognized" }
        };
        var policy = Policy(); var selection = Selection(policy); var bundle = Bundle(evidence: [evidence]);
        var result = new OfflineReviewEligibility(Trust()).Complete(policy, selection, bundle, Request(policy, selection, bundle), Participant(Authority()), Now);
        Assert.Equal(ReviewEligibilityError.EvidenceUnavailable, result.Error); Assert.Null(result.Proposal);
    }

    [Fact]
    public void MissingDuplicateUnknownAndUnsatisfiedFindingsDeny()
    {
        var policy = Policy(); var selection = Selection(policy); var bundle = Bundle(); var evaluator = new OfflineReviewEligibility(Trust());
        ReviewFinding good = new("fixture_identity", ReviewFindingOutcome.Satisfied, G(3));
        foreach (var findings in new ReviewFinding[][] { [], [good, good], [good with { CriterionCode = "unknown" }], [good with { EvidenceId = G(99) }],
            [good with { Outcome = ReviewFindingOutcome.Unresolved }], [good with { Outcome = ReviewFindingOutcome.Unsatisfied }], [good with { Outcome = (ReviewFindingOutcome)99 }] })
        {
            var request = new ReviewCompletionRequest(G(11), G(12), bundle.Binding(policy, selection), findings);
            Assert.Equal(ReviewEligibilityError.FindingsIncomplete, evaluator.Complete(policy, selection, bundle, request, Participant(Authority()), Now).Error);
        }
        var duplicated = Bundle(evidence: [Evidence(), Evidence()]);
        Assert.Equal(ReviewEligibilityError.EvidenceUnavailable, evaluator.Complete(policy, selection, duplicated,
            Request(policy, selection, duplicated), Participant(Authority()), Now).Error);
    }

    [Fact]
    public void AuthenticationAndSeparateSignedCapabilitiesAreBothRequired()
    {
        var policy = Policy(); var selection = Selection(policy); var bundle = Bundle(); var evaluator = new OfflineReviewEligibility(Trust()); var actor = Participant(Authority());
        var auth = actor.Authentication;
        foreach (var bad in new[] { actor with { SignedCapabilities = ReviewCapability.Read | ReviewCapability.Decide }, actor with { SignedCapabilities = (ReviewCapability)128 },
            actor with { Authentication = auth with { Actor = new(PublicIssuer, auth.Actor.Subject) } }, actor with { Authentication = auth with { Actor = Identity("other") } },
            actor with { Authentication = auth with { Audience = "seller-api" } }, actor with { Authentication = auth with { AuthorizedParty = "other-client" } },
            actor with { Authentication = auth with { Assurance = "password" } }, actor with { Authentication = auth with { HumanBrowserAuthentication = false } },
            actor with { Authentication = auth with { UnambiguousClaims = false } }, actor with { Authentication = auth with { AuthenticatedAt = Now.AddSeconds(-331) } },
            actor with { Authentication = auth with { AuthenticatedAt = Now.AddSeconds(31) } }, actor with { Authentication = auth with { ExpiresAt = Now.AddHours(1) } } })
            Assert.Equal(ReviewEligibilityError.AuthorityDenied, evaluator.Complete(policy, selection, bundle, Request(policy, selection, bundle), bad, Now).Error);
        Assert.True(evaluator.Complete(policy, selection, bundle, Request(policy, selection, bundle), actor, Now).Allowed);
        // No new capability is inferred from the shipped four-bit permission enum.
        Assert.Equal(VerificationPermission.None, auth.ClientPermissions);
    }

    [Fact]
    public void CurrentFiniteScopedAuthorityAndReviewedConflictsAreRequired()
    {
        var policy = Policy(); var selection = Selection(policy); var bundle = Bundle(); var evaluator = new OfflineReviewEligibility(Trust()); var authority = Authority();
        foreach (var bad in new[] { authority with { Active = false }, authority with { State = ReviewerEnrollmentState.Suspended },
            authority with { ScopeId = G(99) }, authority with { HumanReference = Guid.Empty }, authority with { ValidUntil = Now },
            authority with { ValidFrom = Now.AddTicks(1) }, authority with { CoverageValidUntil = Now }, authority with { Capabilities = ReviewCapability.Read },
            authority with { Capabilities = (ReviewCapability)128 }, authority with { GrantRevision = -1 }, authority with { LifecycleRevision = -1 },
            authority with { Conflicts = Conflicts(authority.Actor, reviewed: false) }, authority with { Conflicts = Conflicts(Identity("other")) },
            authority with { ConflictReviewerHumanReference = authority.HumanReference }, authority with { ConflictReviewerHumanReference = Guid.Empty } })
            Assert.Equal(ReviewEligibilityError.AuthorityDenied, evaluator.Complete(policy, selection, bundle, Request(policy, selection, bundle), Participant(bad), Now).Error);
        foreach (var conflicts in new[] { Conflicts(authority.Actor, profiles: [bundle.Target.OwnerProfileId]),
            Conflicts(authority.Actor, profiles: [bundle.Target.SubmitterProfileId]), Conflicts(authority.Actor, sellers: [bundle.Target.SellerId]) })
            Assert.Equal(ReviewEligibilityError.ConflictDenied, evaluator.Complete(policy, selection, bundle,
                Request(policy, selection, bundle), Participant(authority with { Conflicts = conflicts }), Now).Error);
    }

    [Fact]
    public void PreparedBindingsNeverRebaseAndReopenInvalidatesCompletion()
    {
        var policy = Policy(); var selection = Selection(policy); var bundle = Bundle(); var evaluator = new OfflineReviewEligibility(Trust()); var request = Request(policy, selection, bundle);
        foreach (var changed in new[] { Bundle(revision: 14), Bundle(Target() with { Revision = 13 }), Bundle(Target() with { CaseId = G(98) }),
            Bundle(Target() with { TenantId = G(98) }), Bundle(evidence: [Evidence() with { Digest = new('b', 64) }]) })
            Assert.Equal(ReviewEligibilityError.BindingConflict, evaluator.Complete(policy, selection, changed, request, Participant(Authority()), Now).Error);
        var completion = Complete();
        Assert.Equal(ReviewCompletionState.Stale, evaluator.CompletionState(policy, selection, Bundle(Target() with { Revision = 14 }), completion, Authority(), Now));
        foreach (var state in new[] { SellerVerificationStatus.Verified, SellerVerificationStatus.Rejected, SellerVerificationStatus.Suspended })
            Assert.False(evaluator.Complete(policy, selection, Bundle(Target() with { Status = state }), request, Participant(Authority()), Now).Allowed);
    }

    [Fact]
    public void ApprovalNeedsFreshDistinctHumanButDoesNotDemandNewMfaFromCompleter()
    {
        var policy = Policy(); var selection = Selection(policy); var bundle = Bundle(); var completion = Complete(); var evaluator = new OfflineReviewEligibility(Trust());
        var later = Now.AddMinutes(10); var decider = Participant(Authority("decider", 51), later);
        Assert.False(Trust().Fresh(Auth(completion.Actor), later));
        Assert.Null(evaluator.Approve(policy, selection, bundle, completion.Binding, completion, Authority(), decider, "fixture_approve", later));
        Assert.Equal(ReviewEligibilityError.AuthorityDenied, evaluator.Approve(policy, selection, bundle, completion.Binding, completion, Authority(),
            decider with { Authentication = Auth(decider.Authority.Actor) }, "fixture_approve", later));
        foreach (var bad in new[] { Participant(Authority(), later), Participant(Authority("second-account-same-person", 50), later) })
            Assert.Equal(ReviewEligibilityError.IndependenceRequired, evaluator.Approve(policy, selection, bundle, completion.Binding,
                completion, Authority(), bad, "fixture_approve", later));
        Assert.Equal(ReviewEligibilityError.PolicyUnavailable, evaluator.Approve(policy, selection, bundle, completion.Binding, completion, Authority(), decider, "fixture_reject", later));
        var unresolved = Policy(independent: false);
        Assert.Equal(ReviewEligibilityError.IndependenceRequired, evaluator.Approve(unresolved, Selection(unresolved), bundle,
            bundle.Binding(unresolved, Selection(unresolved)), completion, Authority(), decider, "fixture_approve", later));
    }

    [Fact]
    public void CompletionCannotSurviveChangedOrRevokedAuthorityOrCoverage()
    {
        var policy = Policy(); var selection = Selection(policy); var bundle = Bundle(); var completion = Complete(); var evaluator = new OfflineReviewEligibility(Trust());
        var authority = Authority();
        foreach (var bad in new[] { authority with { GrantRevision = 4 }, authority with { LifecycleRevision = 5 }, authority with { HumanReference = G(99) },
            authority with { Active = false }, authority with { State = ReviewerEnrollmentState.Revoked }, authority with { Capabilities = ReviewCapability.Read },
            authority with { EnrollmentId = G(99) }, authority with { Generation = 2 },
            authority with { Conflicts = Conflicts(authority.Actor, revision: 8) }, authority with { Conflicts = Conflicts(authority.Actor, profiles: [bundle.Target.OwnerProfileId]) } })
            Assert.Equal(ReviewCompletionState.Stale, evaluator.CompletionState(policy, selection, bundle, completion, bad, Now));
        Assert.Equal(ReviewCompletionState.Stale, evaluator.CompletionState(policy, selection with { Revision = 9 }, bundle, completion, authority, Now));
        var changed = Policy(version: 2);
        Assert.Equal(ReviewCompletionState.Stale, evaluator.CompletionState(changed, Selection(changed), bundle, completion, authority, Now));
    }

    [Fact]
    public void CompletionStatesAndExactDeadlineAreExplicit()
    {
        var policy = Policy(); var selection = Selection(policy); var bundle = Bundle(); var completion = Complete(); var evaluator = new OfflineReviewEligibility(Trust());
        Assert.Equal(ReviewCompletionState.Missing, evaluator.CompletionState(policy, selection, bundle, null, Authority(), Now));
        Assert.Equal(ReviewCompletionState.Withdrawn, evaluator.CompletionState(policy, selection, bundle, completion with { Withdrawn = true }, Authority(), Now));
        Assert.Equal(ReviewCompletionState.Effective, evaluator.CompletionState(policy, selection, bundle, completion, Authority(), completion.ValidUntil.AddTicks(-1)));
        Assert.Equal(ReviewCompletionState.Expired, evaluator.CompletionState(policy, selection, bundle, completion, Authority(), completion.ValidUntil));
        Assert.Equal(ReviewCompletionState.Stale, evaluator.CompletionState(policy, selection, bundle, completion with { FindingsDigest = new('b', 64) }, Authority(), Now));
        Assert.Equal(ReviewCompletionState.Stale, evaluator.CompletionState(policy, selection, bundle, completion with { ValidUntil = Now.AddHours(2) }, Authority(), Now));
        var shortly = Bundle(evidence: [Evidence() with { ExpiresAt = Now.AddMinutes(2) }]);
        Assert.Equal(Now.AddMinutes(2), Complete(bundle: shortly).ValidUntil);
    }

    [Fact]
    public void CollectionsAndDigestsAreImmutableCanonicalAndUtcNormalized()
    {
        ReviewCriterion[] criteria = [new("fixture_identity", "fixture_record", "fixture_retention", TimeSpan.FromHours(3))];
        VerificationReasonRule[] reasons = [new("fixture_approve", VerificationCommand.Approve)];
        var policy = new OfflineReviewPolicy(G(2), 1, G(1), TimeSpan.FromHours(1), true, criteria, reasons);
        criteria[0] = criteria[0] with { Code = "tampered" }; reasons[0] = reasons[0] with { Code = "tampered" };
        Assert.Equal(Policy().Digest, policy.Digest); Assert.True(policy.Reasons.Supports("fixture_approve", VerificationCommand.Approve));
        var evidence = Evidence(); ReviewEvidenceReference[] source = [evidence]; var bundle = new ReviewInputBundle(G(1), Target(), 13, source);
        source[0] = evidence with { Withdrawn = true }; Assert.False(bundle.Evidence[0].Withdrawn);
        var shifted = evidence with { CapturedAt = evidence.CapturedAt.ToOffset(TimeSpan.FromHours(8)), ExpiresAt = evidence.ExpiresAt.ToOffset(TimeSpan.FromHours(8)), RetainUntil = evidence.RetainUntil.ToOffset(TimeSpan.FromHours(8)) };
        Assert.Equal(bundle.Binding(policy, Selection(policy)), Bundle(evidence: [shifted]).Binding(policy, Selection(policy)));
        ReviewFinding[] findings = [new("fixture_identity", ReviewFindingOutcome.Satisfied, G(3))];
        var request = new ReviewCompletionRequest(G(11), G(12), bundle.Binding(policy, Selection(policy)), findings);
        findings[0] = findings[0] with { Outcome = ReviewFindingOutcome.Unsatisfied }; Assert.Equal(ReviewFindingOutcome.Satisfied, request.Findings[0].Outcome);
    }

    [Fact]
    public void ConfigurationAndNumericBoundsFailClosedWithoutRounding()
    {
        var criterion = new ReviewCriterion("fixture_identity", "fixture_record", "fixture_retention", TimeSpan.FromHours(1));
        foreach (var items in new ReviewCriterion[][] { [], [criterion, criterion], [criterion with { Code = "Bad" }], [criterion with { MaximumAge = TimeSpan.Zero }] })
            Assert.Throws<ArgumentException>(() => new OfflineReviewPolicy(G(2), 1, G(1), TimeSpan.FromHours(1), true, items, [new("fixture_approve", VerificationCommand.Approve)]));
        Assert.Throws<ArgumentException>(() => new OfflineReviewPolicy(G(2), 1, G(1), TimeSpan.Zero, true, [criterion], [new("fixture_approve", VerificationCommand.Approve)]));
        Assert.Throws<ArgumentException>(() => new OfflineReviewPolicy(G(2), 1, G(1), TimeSpan.FromHours(1), true, [criterion], []));
        Assert.Throws<ArgumentException>(() => new OfflineReviewPolicy(G(2), 1, G(1), TimeSpan.FromHours(1), true, [criterion], [new("x", VerificationCommand.Approve), new("x", VerificationCommand.Reject)]));
        Assert.Throws<ArgumentException>(() => Bundle(evidence: Enumerable.Repeat(Evidence(), 33).ToArray()));
        const long large = 9007199254740993; var bundle = Bundle(Target() with { Revision = large }, large + 1);
        var completion = Complete(bundle: bundle); Assert.Equal(large, completion.Binding.SellerRevision); Assert.Equal(large + 1, completion.Binding.InputRevision);
        var policy = Policy(lifetime: TimeSpan.MaxValue); var selection = Selection(policy); bundle = Bundle();
        Assert.Equal(ReviewEligibilityError.InvalidInput, new OfflineReviewEligibility(Trust()).Complete(policy, selection, bundle,
            Request(policy, selection, bundle), Participant(Authority()), Now).Error);
    }

    [Fact]
    public void DiagnosticsDoNotRenderPrivateSnapshotValues()
    {
        var policy = Policy(); var selection = Selection(policy); var bundle = Bundle(); var authority = Authority();
        foreach (var value in new object[] { policy, policy.Criteria[0], selection, Evidence(), new ReviewFinding("private_fixture", ReviewFindingOutcome.Satisfied, G(3)),
            bundle, bundle.Binding(policy, selection), authority, Participant(authority), Request(policy, selection, bundle), Complete() })
        {
            var text = value.ToString()!; Assert.DoesNotContain(Issuer, text); Assert.DoesNotContain("fixture_", text); Assert.DoesNotContain(new string('a', 64), text);
            Assert.DoesNotContain(G(1).ToString(), text);
        }
    }

    [Fact]
    public void PolicyDigestIsOrderIndependentAndChangesWhenCriteriaOrReasonMeaningChanges()
    {
        ReviewCriterion first = new("fixture_a", "fixture_record", "fixture_retention", TimeSpan.FromMinutes(10));
        var second = first with { Code = "fixture_b" };
        VerificationReasonRule approve = new("fixture_approve", VerificationCommand.Approve), reject = new("fixture_reject", VerificationCommand.Reject);
        OfflineReviewPolicy Make(ReviewCriterion[] criteria, VerificationReasonRule[] reasons) => new(G(2), 1, G(1), TimeSpan.FromHours(1), true, criteria, reasons);
        var baseline = Make([first, second], [approve, reject]);
        Assert.Equal(baseline.Digest, Make([second, first], [reject, approve]).Digest);
        Assert.NotEqual(baseline.Digest, Make([first with { MaximumAge = TimeSpan.FromMinutes(11) }, second], [approve, reject]).Digest);
        Assert.NotEqual(baseline.Digest, Make([first, second], [approve with { Command = VerificationCommand.Suspend }, reject]).Digest);
    }

    [Fact]
    public void MfaFreshnessAndClockToleranceHaveExactKnownBoundaries()
    {
        var auth = Auth(Identity("reviewer")); var trust = Trust();
        Assert.True(trust.Fresh(auth with { AuthenticatedAt = Now.AddSeconds(-330) }, Now));
        Assert.False(trust.Fresh(auth with { AuthenticatedAt = Now.AddSeconds(-330).AddTicks(-1) }, Now));
        Assert.True(trust.Fresh(auth with { AuthenticatedAt = Now.AddSeconds(30), IssuedAt = Now, ExpiresAt = Now.AddMinutes(5) }, Now));
        Assert.False(trust.Fresh(auth with { AuthenticatedAt = Now.AddSeconds(30).AddTicks(1), IssuedAt = Now, ExpiresAt = Now.AddMinutes(5) }, Now));
        Assert.True(trust.Fresh(auth with { ExpiresAt = Now.AddSeconds(-30) }, Now));
        Assert.False(trust.Fresh(auth with { ExpiresAt = Now.AddSeconds(-30).AddTicks(-1) }, Now));
        Assert.False(trust.Fresh(auth with { AuthenticatedAt = null }, Now));
        Assert.False(trust.Fresh(auth with { IssuedAt = null }, Now));
        Assert.False(trust.Fresh(auth with { ExpiresAt = null }, Now));
    }

    [Fact]
    public void PartialAndRevokedEnrollmentCannotBecomeAuthorityFromSignedRolesAlone()
    {
        var authority = Authority(); var trust = Trust();
        foreach (var state in Enum.GetValues<ReviewerEnrollmentState>().Where(x => x != ReviewerEnrollmentState.Active))
            Assert.False(trust.Acting(Participant(authority with { State = state }), G(1), ReviewCapability.Complete, Now));
        Assert.False(trust.Acting(Participant(authority with { EnrollmentId = Guid.Empty }), G(1), ReviewCapability.Complete, Now));
        Assert.False(trust.Acting(Participant(authority with { Generation = 0 }), G(1), ReviewCapability.Complete, Now));
        Assert.True(trust.Acting(Participant(authority), G(1), ReviewCapability.Complete, Now));
    }
}
