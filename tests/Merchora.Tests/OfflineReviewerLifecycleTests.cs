using Merchora.Application;
using Xunit;
using static Merchora.Tests.OfflineReviewEligibilityTests;

namespace Merchora.Tests;

public sealed class OfflineReviewerLifecycleTests
{
    private static readonly ReviewAuthority Proposer = Authority("fixture-operator", 60), Peer = Authority("fixture-enrollment-peer", 61);
    private static ReviewerEnrollment Requested() => new(G(70), 1, Identity("fixture-candidate"), G(62), G(1), ReviewerEnrollmentState.Requested,
        0, Proposer.Actor, Proposer.HumanReference, null, null, null);
    private static ReviewerIdentityProof Proof(ReviewerEnrollment target) => new(target.Actor, target.HumanReference, target.ScopeId, G(71), Now.AddMinutes(-2), Now.AddHours(1));
    private static ReviewerLifecycleRequest Request(ReviewerEnrollment enrollment, ReviewerLifecycleAction action) => new(G(80 + (int)action), enrollment.Id,
        enrollment.Revision, action, "fixture_lifecycle");
    private static OfflineReviewerLifecycle Evaluator() => new(Trust(), TimeSpan.FromMinutes(20));
    private static ReviewerLifecycleEvaluation Evaluate(ReviewerEnrollment enrollment, ReviewerLifecycleAction action)
    {
        var now = enrollment.State == ReviewerEnrollmentState.Suspended ? Now.AddMinutes(2) : Now;
        return Evaluator().Evaluate(enrollment, Request(enrollment, action), Participant(action == ReviewerLifecycleAction.Review ? Peer : Proposer, now),
            Proof(enrollment), Auth(enrollment.Actor, now), Proposer, Peer, now);
    }
    private static ReviewerEnrollment State(ReviewerEnrollmentState state)
    {
        var enrollment = Requested();
        if (state == ReviewerEnrollmentState.Requested) return enrollment;
        foreach (var action in new[] { ReviewerLifecycleAction.BindIdentity, ReviewerLifecycleAction.ValidateMfa, ReviewerLifecycleAction.Review, ReviewerLifecycleAction.Activate })
        {
            var result = Evaluate(enrollment, action); Assert.True(result.Allowed); enrollment = result.Proposal!.Next;
            if (enrollment.State == state) return enrollment;
        }
        return Evaluate(enrollment, state == ReviewerEnrollmentState.Suspended ? ReviewerLifecycleAction.Suspend : ReviewerLifecycleAction.Revoke).Proposal!.Next;
    }

    public static IEnumerable<object[]> Transitions()
    {
        var allowed = new Dictionary<(ReviewerEnrollmentState, ReviewerLifecycleAction), ReviewerEnrollmentState>
        {
            [(ReviewerEnrollmentState.Requested, ReviewerLifecycleAction.BindIdentity)] = ReviewerEnrollmentState.IdentityBound,
            [(ReviewerEnrollmentState.IdentityBound, ReviewerLifecycleAction.ValidateMfa)] = ReviewerEnrollmentState.MfaValidated,
            [(ReviewerEnrollmentState.Suspended, ReviewerLifecycleAction.ValidateMfa)] = ReviewerEnrollmentState.MfaValidated,
            [(ReviewerEnrollmentState.MfaValidated, ReviewerLifecycleAction.Review)] = ReviewerEnrollmentState.IndependentlyReviewed,
            [(ReviewerEnrollmentState.IndependentlyReviewed, ReviewerLifecycleAction.Activate)] = ReviewerEnrollmentState.Active,
            [(ReviewerEnrollmentState.Active, ReviewerLifecycleAction.Suspend)] = ReviewerEnrollmentState.Suspended
        };
        foreach (var state in Enum.GetValues<ReviewerEnrollmentState>().Where(s => s != ReviewerEnrollmentState.Revoked))
            allowed.Add((state, ReviewerLifecycleAction.Revoke), ReviewerEnrollmentState.Revoked);
        foreach (var state in Enum.GetValues<ReviewerEnrollmentState>())
        foreach (var action in Enum.GetValues<ReviewerLifecycleAction>())
            yield return [state, action, allowed.TryGetValue((state, action), out var next) ? (int)next : -1];
    }

    [Theory, MemberData(nameof(Transitions))]
    public void CompleteEnrollmentTransitionMatrixHasNoImplicitActivation(ReviewerEnrollmentState state, ReviewerLifecycleAction action, int expected)
    {
        var before = State(state); var result = Evaluate(before, action);
        if (expected < 0) { Assert.Equal(ReviewerLifecycleError.InvalidTransition, result.Error); Assert.Null(result.Proposal); return; }
        Assert.True(result.Allowed); var proposal = Assert.IsType<ReviewerLifecycleProposal>(result.Proposal);
        Assert.Same(before, proposal.Previous); Assert.Equal(state, before.State); Assert.Equal((ReviewerEnrollmentState)expected, proposal.Next.State);
        Assert.Equal(before.Revision + 1, proposal.Next.Revision); Assert.Equal(before.Id, proposal.Next.Id); Assert.Equal(before.Generation, proposal.Next.Generation);
        Assert.Equal(action is ReviewerLifecycleAction.Suspend or ReviewerLifecycleAction.Revoke, proposal.DisableAuthority);
        Assert.Equal(proposal.DisableAuthority, proposal.ReconcileSessions);
    }

    [Fact]
    public void StaleAndOverflowRevisionsNeverProduceProposals()
    {
        var enrollment = Requested();
        Assert.Equal(ReviewerLifecycleError.RevisionConflict, Evaluator().Evaluate(enrollment, Request(enrollment, ReviewerLifecycleAction.BindIdentity) with { ExpectedRevision = 1 },
            Participant(Proposer), Proof(enrollment), Auth(enrollment.Actor), Proposer, Peer, Now).Error);
        Assert.Equal(ReviewerLifecycleError.InvalidInput, Evaluate(enrollment with { Revision = long.MaxValue }, ReviewerLifecycleAction.BindIdentity).Error);
        const long large = 9007199254740993; var result = Evaluate(enrollment with { Revision = large }, ReviewerLifecycleAction.BindIdentity);
        Assert.Equal(large + 1, result.Proposal!.Next.Revision);
        Assert.Equal(ReviewerLifecycleError.InvalidInput, Evaluate(enrollment with { Generation = 0 }, ReviewerLifecycleAction.BindIdentity).Error);
        Assert.Equal(ReviewerLifecycleError.InvalidInput, Evaluate(enrollment, (ReviewerLifecycleAction)99).Error);
    }

    [Fact]
    public void IdentityAndMfaProofsBindExactTargetAndNeverGrantByLogin()
    {
        var enrollment = Requested(); var proof = Proof(enrollment);
        foreach (var bad in new[] { proof with { Actor = Identity("different-subject") }, proof with { HumanReference = G(99) }, proof with { ScopeId = G(99) },
            proof with { ProvenanceId = Guid.Empty }, proof with { ValidUntil = Now }, proof with { VerifiedAt = Now.AddTicks(1) } })
            Assert.Equal(ReviewerLifecycleError.ProofUnavailable, Evaluator().Evaluate(enrollment, Request(enrollment, ReviewerLifecycleAction.BindIdentity),
                Participant(Proposer), bad, Auth(enrollment.Actor), Proposer, Peer, Now).Error);
        var bound = State(ReviewerEnrollmentState.IdentityBound);
        foreach (var bad in new[] { Auth(Identity("other")), Auth(bound.Actor) with { Assurance = "password" },
            Auth(bound.Actor) with { Actor = new(PublicIssuer, bound.Actor.Subject) }, Auth(bound.Actor) with { AuthenticatedAt = Now.AddSeconds(-331) } })
            Assert.Equal(ReviewerLifecycleError.ProofUnavailable, Evaluator().Evaluate(bound, Request(bound, ReviewerLifecycleAction.ValidateMfa),
                Participant(Proposer), proof, bad, Proposer, Peer, Now).Error);
        Assert.Equal(ReviewerEnrollmentState.IdentityBound, bound.State);
    }

    [Fact]
    public void SelfTargetProposerAndAlternateHumanAccountsCannotApproveEnrollment()
    {
        var enrollment = State(ReviewerEnrollmentState.MfaValidated);
        foreach (var bad in new[] { Proposer, Peer with { HumanReference = Proposer.HumanReference }, Authority("candidate-other-account", 62),
            Authority(enrollment.Actor.Subject, 62) })
        {
            var result = Evaluator().Evaluate(enrollment, Request(enrollment, ReviewerLifecycleAction.Review), Participant(bad), Proof(enrollment),
                Auth(enrollment.Actor), Proposer, Peer, Now);
            Assert.Equal(ReviewerLifecycleError.IndependenceRequired, result.Error); Assert.Null(result.Proposal);
        }
    }

    [Fact]
    public void ReviewMustRemainBoundToIdentityScopeGenerationAndCurrentApprovers()
    {
        var reviewed = State(ReviewerEnrollmentState.IndependentlyReviewed);
        foreach (var changed in new[] { reviewed with { Actor = Identity("new-subject") }, reviewed with { HumanReference = G(99) }, reviewed with { Generation = 2 },
            reviewed with { Id = G(99) }, reviewed with { Revision = reviewed.Revision + 1 } })
            Assert.Equal(ReviewerLifecycleError.ProofUnavailable, Evaluator().Evaluate(changed, Request(changed, ReviewerLifecycleAction.Activate),
                Participant(Proposer), Proof(changed), Auth(changed.Actor), Proposer, Peer, Now).Error);
        foreach (var changed in new[] { Peer with { GrantRevision = 4 }, Peer with { LifecycleRevision = 5 }, Peer with { Conflicts = Conflicts(Peer.Actor, revision: 8) },
            Peer with { Active = false }, Peer with { Capabilities = ReviewCapability.Read }, Peer with { ValidUntil = Now },
            Peer with { EnrollmentId = G(99) }, Peer with { Generation = 2 } })
            Assert.Equal(ReviewerLifecycleError.ProofUnavailable, Evaluator().Evaluate(reviewed, Request(reviewed, ReviewerLifecycleAction.Activate),
                Participant(Proposer), Proof(reviewed), Auth(reviewed.Actor), Proposer, changed, Now).Error);
        Assert.Equal(ReviewerLifecycleError.ProofUnavailable, Evaluator().Evaluate(reviewed, Request(reviewed, ReviewerLifecycleAction.Activate),
            Participant(Proposer), Proof(reviewed), Auth(reviewed.Actor), Proposer with { GrantRevision = 4 }, Peer, Now).Error);
        var later = Now.AddMinutes(20);
        Assert.Equal(ReviewerLifecycleError.ProofUnavailable, Evaluator().Evaluate(reviewed, Request(reviewed, ReviewerLifecycleAction.Activate),
            Participant(Proposer, later), Proof(reviewed), Auth(reviewed.Actor, later), Proposer, Peer, later).Error);
    }

    [Fact]
    public void OrdinaryVerificationAuthorityAndStaleOrWrongScopeOperatorsCannotManagePeople()
    {
        var enrollment = Requested(); var actor = Participant(Proposer);
        foreach (var bad in new[] { actor with { SignedCapabilities = ReviewCapability.Read | ReviewCapability.Decide },
            actor with { Authority = Proposer with { Capabilities = ReviewCapability.Read | ReviewCapability.Decide } },
            actor with { Authority = Proposer with { ScopeId = G(99) } }, actor with { Authentication = actor.Authentication with { AuthenticatedAt = Now.AddSeconds(-331) } },
            actor with { Authority = Proposer with { CoverageValidUntil = Now } }, actor with { Authority = Proposer with { Conflicts = Conflicts(Proposer.Actor, reviewed: false) } } })
            Assert.Equal(ReviewerLifecycleError.AuthorityDenied, Evaluator().Evaluate(enrollment, Request(enrollment, ReviewerLifecycleAction.BindIdentity),
                bad, Proof(enrollment), Auth(enrollment.Actor), Proposer, Peer, Now).Error);
    }

    [Fact]
    public void EmergencyDenialNeedsAuthorityButNotTargetCooperationAndCanOnlyRemoveAccess()
    {
        var active = State(ReviewerEnrollmentState.Active); var self = Authority(active.Actor.Subject, 62);
        var result = Evaluator().Evaluate(active, Request(active, ReviewerLifecycleAction.Suspend), Participant(self), null, null, null, null, Now);
        Assert.True(result.Allowed); var suspended = result.Proposal!.Next;
        Assert.True(result.Proposal.DisableAuthority); Assert.True(result.Proposal.ReconcileSessions);
        Assert.Null(suspended.MfaValidatedAt); Assert.Null(suspended.IndependentReview);
        Assert.Equal(ReviewerLifecycleError.ProofUnavailable, Evaluator().Evaluate(suspended, Request(suspended, ReviewerLifecycleAction.ValidateMfa),
            Participant(Proposer), null, Auth(suspended.Actor), Proposer, Peer, Now).Error);
        Assert.Equal(ReviewerLifecycleError.InvalidTransition, Evaluate(suspended, ReviewerLifecycleAction.Activate).Error);
        Assert.Equal(ReviewerLifecycleError.AuthorityDenied, Evaluator().Evaluate(active, Request(active, ReviewerLifecycleAction.Suspend),
            Participant(self) with { SignedCapabilities = ReviewCapability.Read }, null, null, null, null, Now).Error);
        var revoked = Evaluate(active, ReviewerLifecycleAction.Revoke).Proposal!.Next;
        Assert.All(Enum.GetValues<ReviewerLifecycleAction>(), action => Assert.False(Evaluate(revoked, action).Allowed));
        Assert.True(Evaluate(suspended, ReviewerLifecycleAction.ValidateMfa).Allowed);
    }

    [Fact]
    public void DiagnosticRecordsRedactIdentityProofsAndNoUnknownLifetimeIsDefaulted()
    {
        Assert.Throws<ArgumentException>(() => new OfflineReviewerLifecycle(Trust(), TimeSpan.Zero));
        Assert.Throws<ArgumentException>(() => new OfflineReviewerLifecycle(Trust(), TimeSpan.FromTicks(-1)));
        var target = State(ReviewerEnrollmentState.IndependentlyReviewed);
        foreach (var value in new object[] { target, target.IndependentReview!, Proof(target), Request(target, ReviewerLifecycleAction.Activate),
            Evaluate(target, ReviewerLifecycleAction.Activate).Proposal! })
        {
            var text = value.ToString()!; Assert.DoesNotContain(Issuer, text); Assert.DoesNotContain("fixture-", text); Assert.DoesNotContain(G(62).ToString(), text);
        }
    }

    [Fact]
    public void RecoveryRequiresNewMfaAndIndependentReviewBeforeAnotherActivation()
    {
        var suspended = State(ReviewerEnrollmentState.Suspended); var clock = Now.AddMinutes(2);
        var validated = Evaluator().Evaluate(suspended, Request(suspended, ReviewerLifecycleAction.ValidateMfa), Participant(Proposer, clock),
            null, Auth(suspended.Actor, clock), Proposer, Peer, clock).Proposal!.Next;
        Assert.Null(validated.IndependentReview); Assert.Equal(ReviewerEnrollmentState.MfaValidated, validated.State);
        Assert.Equal(ReviewerLifecycleError.InvalidTransition, Evaluator().Evaluate(validated, Request(validated, ReviewerLifecycleAction.Activate),
            Participant(Proposer, clock), null, Auth(validated.Actor, clock), Proposer, Peer, clock).Error);
        var reviewed = Evaluator().Evaluate(validated, Request(validated, ReviewerLifecycleAction.Review), Participant(Peer, clock),
            null, Auth(validated.Actor, clock), Proposer, Peer, clock).Proposal!.Next;
        Assert.True(Evaluator().Evaluate(reviewed, Request(reviewed, ReviewerLifecycleAction.Activate), Participant(Proposer, clock),
            null, Auth(reviewed.Actor, clock), Proposer, Peer, clock).Allowed);
        Assert.Equal(ReviewerEnrollmentState.Suspended, suspended.State);
    }
}
