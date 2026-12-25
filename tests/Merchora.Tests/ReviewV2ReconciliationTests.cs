using System.Collections.Immutable;
using Merchora.Application.ReviewV2;
using Xunit;
using static Merchora.Tests.OfflineReviewEligibilityTests;

namespace Merchora.Tests;

public sealed class ReviewV2ReconciliationTests
{
    private static ReviewV2ReconciliationBudget Budget() => new(5, 5, TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(5));
    private static ReviewV2EffectTarget Rekey(ReviewV2EffectTarget value) => value with { IdempotencyDigest = ReviewV2Reconciliation.Idempotency(value)! };
    private static ReviewV2EffectTarget Target(ReviewV2DenyEffect effect = ReviewV2DenyEffect.ProviderDisable) => Rekey(new(G(1), G(2), G(3), Identity("fixture-candidate"),
        G(4), 1, 5, G(6), 1, new('a', 64), effect, "fixture_provider", new('b', 64)));
    private static ReviewV2ContainmentPin Current(ReviewV2EffectTarget? target = null)
    {
        var t = target ?? Target(); return new(t.ContainmentId, t.ContainmentVersion, t.Target, t.EnrollmentId, t.Generation, t.PlanDigest, true);
    }
    private static ReviewV2EffectSnapshot Pending(ReviewV2EffectTarget? target = null) => new(target ?? Target(), ReviewV2EffectState.Pending, 0, 0,
        null, null, Now, false, false, null);
    private static ReviewV2EffectSnapshot Claim(ReviewV2EffectSnapshot? value = null, DateTimeOffset? now = null) => Assert.IsType<ReviewV2EffectSnapshot>(
        ReviewV2Reconciliation.Claim(value ?? Pending(), Current(), Budget(), G(10), now ?? Now));
    [Theory]
    [InlineData(ReviewV2DenyEffect.ProviderDisable)] [InlineData(ReviewV2DenyEffect.ProviderLogout)] [InlineData(ReviewV2DenyEffect.LocalSessions)]
    public void OnlyClosedDenyEffectsHaveBoundedTargetBindings(ReviewV2DenyEffect effect)
    {
        var t = Target(effect); Assert.True(ReviewV2Reconciliation.Target(t));
        foreach (var bad in new[] { t with { Effect = (ReviewV2DenyEffect)99 }, t with { Generation = 0 }, t with { DenialRevision = 0 },
            t with { ContainmentVersion = 0 }, t with { OperationId = Guid.Empty }, t with { DestinationCode = "https://arbitrary.test" }, t with { PlanDigest = "" } })
            Assert.False(ReviewV2Reconciliation.Target(bad));
        Assert.DoesNotContain(Issuer, t.ToString()); Assert.DoesNotContain("fixture-", t.ToString());
    }
    [Fact]
    public void ScopedOperatorCannotTurnSharedSubjectDenialIntoUnrelatedEffects()
    {
        Assert.True(ReviewV2Reconciliation.ScopePermits([G(1), G(2)], [G(2), G(1), G(3)]));
        Assert.False(ReviewV2Reconciliation.ScopePermits([G(1), G(2)], [G(1)]));
        Assert.False(ReviewV2Reconciliation.ScopePermits([], [G(1)]));
        Assert.False(ReviewV2Reconciliation.ScopePermits([G(1), G(1)], [G(1)]));
        Assert.False(ReviewV2Reconciliation.ScopePermits([Guid.Empty], [Guid.Empty]));
        Assert.False(ReviewV2Reconciliation.ScopePermits(Enumerable.Range(1, 33).Select(G), Enumerable.Range(1, 33).Select(G)));
        Assert.False(ReviewV2Reconciliation.ScopePermits(null, [G(1)]));
    }
    [Fact]
    public void UnsafeOrUnknownBudgetsNeverReceiveDefaultSuccess()
    {
        foreach (var b in new[] { Budget() with { MaximumAttempts = 0 }, Budget() with { MaximumAttempts = 6 }, Budget() with { MaximumProbes = 0 },
            Budget() with { MaximumProbes = 6 }, Budget() with { Lease = TimeSpan.Zero }, Budget() with { Lease = TimeSpan.FromSeconds(16) },
            Budget() with { UpstreamDeadline = TimeSpan.FromSeconds(6) }, Budget() with { Lease = TimeSpan.FromSeconds(5) } })
        {
            Assert.False(b.Valid); Assert.Null(ReviewV2Reconciliation.Claim(Pending(), Current(), b, G(10), Now));
        }
        Assert.Null(ReviewV2Reconciliation.Claim(Pending(), Current(), null, G(10), Now));
        Assert.Null(ReviewV2Reconciliation.Claim(Pending(), Current(), Budget(), G(10), DateTimeOffset.MaxValue));
    }
    [Fact]
    public void ClaimIsAnImmutableProposalWithLeaseAndDurableAttemptCountNotAWorker()
    {
        var before = Pending(); var claim = Claim(before);
        Assert.Equal(ReviewV2EffectState.Pending, before.State); Assert.Equal(0, before.Attempts);
        Assert.Equal(ReviewV2EffectState.InFlight, claim.State); Assert.Equal(1, claim.Attempts); Assert.True(claim.UnsafeDelivery);
        Assert.Equal(Now.AddSeconds(15), claim.LeaseUntil); Assert.Equal(before.Target, claim.Target);
        Assert.Null(ReviewV2Reconciliation.Claim(claim, Current(), Budget(), G(11), Now));
        Assert.Null(ReviewV2Reconciliation.Claim(before with { NextAttemptAt = Now.AddTicks(1) }, Current(), Budget(), G(11), Now));
        Assert.Null(ReviewV2Reconciliation.Claim(before, Current(), Budget(), Guid.Empty, Now));
        Assert.Null(ReviewV2Reconciliation.Claim(before with { Attempts = 5 }, Current(), Budget(), G(11), Now));
    }
    [Fact]
    public void EveryCurrentTargetGenerationAndPlanPinFencesDeliveryAndLateSettlement()
    {
        var pending = Pending(); var claim = Claim(pending);
        foreach (var current in new[] { Current() with { Target = Identity("other-subject") }, Current() with { EnrollmentId = G(99) },
            Current() with { Generation = 2 }, Current() with { Id = G(99) }, Current() with { Version = 2 }, Current() with { PlanDigest = new('f', 64) }, Current() with { RecoveryBlocked = false } })
        {
            Assert.Null(ReviewV2Reconciliation.Claim(pending, current, Budget(), G(11), Now));
            Assert.Null(ReviewV2Reconciliation.Settle(claim, current, Budget(), G(10), Now.AddSeconds(1), true, true, new('c', 64)));
        }
        Assert.Null(ReviewV2Reconciliation.Settle(claim, Current(), Budget(), G(99), Now.AddSeconds(1), true, true, new('c', 64)));
        Assert.Null(ReviewV2Reconciliation.Settle(claim, Current(), Budget(), G(10), Now.AddSeconds(15), true, true, new('c', 64)));
    }
    [Fact]
    public void ExpiredLeaseBecomesUnknownAndCannotBeReclaimedOrAssumedUndelivered()
    {
        var claim = Claim(); Assert.Null(ReviewV2Reconciliation.Expire(claim, Budget(), Now.AddSeconds(15).AddTicks(-1)));
        var unknown = Assert.IsType<ReviewV2EffectSnapshot>(ReviewV2Reconciliation.Expire(claim, Budget(), Now.AddSeconds(15)));
        Assert.Equal(ReviewV2EffectState.Unknown, unknown.State); Assert.Null(unknown.LeaseToken); Assert.True(unknown.UnsafeDelivery);
        Assert.Null(ReviewV2Reconciliation.Claim(unknown, Current(), Budget(), G(11), Now.AddHours(1)));
        Assert.True(ReviewV2Reconciliation.RecoveryFenced([unknown], true, Budget()));
        Assert.Null(ReviewV2Reconciliation.Settle(unknown, Current(), Budget(), G(10), Now.AddSeconds(16), true, true, new('c', 64)));
    }
    [Fact]
    public void PositiveProviderPostconditionDoesNotEstablishDeliveryQuiescence()
    {
        var claim = Claim();
        var satisfied = Assert.IsType<ReviewV2EffectSnapshot>(ReviewV2Reconciliation.Settle(claim, Current(), Budget(), G(10), Now.AddSeconds(1), true, false, new('c', 64)));
        Assert.Equal(ReviewV2EffectState.Succeeded, satisfied.State); Assert.True(satisfied.UnsafeDelivery);
        Assert.Equal(ReviewV2ReconciliationState.Blocked, ReviewV2Reconciliation.Project([satisfied], [satisfied.Target], true, false, Budget()));
        Assert.True(ReviewV2Reconciliation.RecoveryFenced([satisfied], true, Budget()));
        var favorable = Assert.IsType<ReviewV2EffectSnapshot>(ReviewV2Reconciliation.Probe(satisfied, Current(), Budget(), true, false, new('d', 64)));
        Assert.True(favorable.UnsafeDelivery); Assert.True(ReviewV2Reconciliation.RecoveryFenced([favorable], true, Budget()));
        var quiescent = Assert.IsType<ReviewV2EffectSnapshot>(ReviewV2Reconciliation.Probe(favorable, Current(), Budget(), true, true, new('e', 64)));
        Assert.Equal(ReviewV2ReconciliationState.Confirmed, ReviewV2Reconciliation.Project([quiescent], [quiescent.Target], true, false, Budget()));
        Assert.False(ReviewV2Reconciliation.RecoveryFenced([quiescent], true, Budget()));
        Assert.True(ReviewV2Reconciliation.RecoveryFenced([quiescent], false, Budget())); // subject-wide projection must be complete
    }
    [Fact]
    public void UnknownProbeBudgetCannotResetOnRestartOrReopenBlockedWork()
    {
        var unknown = ReviewV2Reconciliation.Expire(Claim(), Budget(), Now.AddSeconds(15))!;
        for (var i = 1; i <= 5; i++)
        {
            unknown = Assert.IsType<ReviewV2EffectSnapshot>(ReviewV2Reconciliation.Probe(unknown, Current(), Budget(), false, false, new('c', 64)));
            Assert.Equal(i, unknown.Probes); Assert.True(unknown.UnsafeDelivery);
        }
        Assert.Equal(ReviewV2EffectState.Blocked, unknown.State);
        Assert.Null(ReviewV2Reconciliation.Probe(unknown, Current(), Budget(), true, true, new('c', 64)));
        Assert.Null(ReviewV2Reconciliation.Claim(unknown, Current(), Budget(), G(11), Now.AddHours(1)));
        Assert.True(ReviewV2Reconciliation.RecoveryFenced([unknown], true, Budget()));
    }
    [Fact]
    public void ProvenUndeliveredFailuresUseFiniteBackoffAndThenBlock()
    {
        var value = Pending(); var now = Now;
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            var claim = Claim(value, now);
            value = Assert.IsType<ReviewV2EffectSnapshot>(ReviewV2Reconciliation.Settle(claim, Current(), Budget(), G(10), now.AddSeconds(1), false, true, new('c', 64)));
            Assert.Equal(attempt, value.Attempts); Assert.False(value.UnsafeDelivery);
            Assert.Equal(now.AddSeconds(1 + (1 << (attempt - 1))), value.NextAttemptAt);
            Assert.Equal(attempt == 5 ? ReviewV2EffectState.Blocked : ReviewV2EffectState.Pending, value.State);
            now = value.NextAttemptAt;
        }
        Assert.Null(ReviewV2Reconciliation.Claim(value, Current(), Budget(), G(11), now));
        Assert.True(ReviewV2Reconciliation.RecoveryFenced([value], true, Budget()));
    }
    [Fact]
    public void ExactCompleteProjectionDistinguishesNoEffectsMissingEffectsAndVerifiedDenial()
    {
        Assert.Equal(ReviewV2ReconciliationState.NotRequired, ReviewV2Reconciliation.Project([], [], true, true, Budget()));
        Assert.Null(ReviewV2Reconciliation.Project([], [], true, false, Budget()));
        Assert.Null(ReviewV2Reconciliation.Project(default, [], true, true, Budget()));
        var pending = Pending(); var targets = ImmutableArray.Create(pending.Target);
        Assert.Equal(ReviewV2ReconciliationState.Pending, ReviewV2Reconciliation.Project([pending], targets, true, false, Budget()));
        Assert.Null(ReviewV2Reconciliation.Project([], targets, true, false, Budget()));
        Assert.Null(ReviewV2Reconciliation.Project([pending], targets, false, false, Budget()));
        Assert.Null(ReviewV2Reconciliation.Project([pending], targets, true, true, Budget()));
        Assert.Null(ReviewV2Reconciliation.Project([pending, pending], [pending.Target, pending.Target], true, false, Budget()));
        Assert.Null(ReviewV2Reconciliation.Project([pending with { Target = Rekey(pending.Target with { DenialRevision = 6 }) }], targets, true, false, Budget()));
        Assert.Null(ReviewV2Reconciliation.Project([pending with { Target = Rekey(pending.Target with { Generation = 2 }) }], targets, true, false, Budget()));
        var done = ReviewV2Reconciliation.Settle(Claim(), Current(), Budget(), G(10), Now.AddSeconds(1), true, true, new('c', 64))!;
        var localTarget = Rekey(Target(ReviewV2DenyEffect.LocalSessions) with { ObligationId = G(20) });
        Assert.Equal(ReviewV2ReconciliationState.Pending, ReviewV2Reconciliation.Project([done, Pending(localTarget)], [done.Target, localTarget], true, false, Budget()));
        Assert.True(ReviewV2Reconciliation.RecoveryFenced(default, true, Budget()));
        Assert.True(ReviewV2Reconciliation.RecoveryFenced([done with { UnsafeDelivery = true }], true, Budget()));
    }
    [Fact]
    public void MalformedStatesAndAcknowledgmentsAreNeverSuccessfulProof()
    {
        var pending = Pending();
        foreach (var invalid in new[] { pending with { State = (ReviewV2EffectState)99 }, pending with { State = ReviewV2EffectState.Succeeded },
            pending with { State = ReviewV2EffectState.Unknown }, pending with { LeaseToken = G(1) }, pending with { Attempts = 6 },
            pending with { Probes = -1 }, pending with { PostconditionVerified = true }, pending with { UnsafeDelivery = true } })
        {
            Assert.False(ReviewV2Reconciliation.Snapshot(invalid, Budget()));
            Assert.Null(ReviewV2Reconciliation.Project([invalid], [invalid.Target], true, false, Budget()));
        }
        Assert.Null(ReviewV2Reconciliation.Settle(Claim(), Current(), Budget(), G(10), Now.AddSeconds(1), true, true, "http-200"));
        var ackOnly = ReviewV2Reconciliation.Settle(Claim(), Current(), Budget(), G(10), Now.AddSeconds(1), false, false, new('c', 64))!;
        Assert.Equal(ReviewV2EffectState.Unknown, ackOnly.State); Assert.False(ackOnly.PostconditionVerified);
        Assert.Equal(ReviewV2ReconciliationState.Blocked, ReviewV2Reconciliation.Project([ackOnly], [ackOnly.Target], true, false, Budget()));
        Assert.Equal(ReviewV2EffectState.Blocked, ReviewV2Reconciliation.Block(pending, Budget())!.State);
        Assert.Null(ReviewV2Reconciliation.Block(Claim(), Budget()));
    }
    private sealed record Transaction(Guid TransactionId, Guid OperationId, string CommandDigest, bool IsActive = true) : IReviewV2LifecycleTransaction;
    [Fact]
    public void DenialObligationProposalBindsEventOperationStateRevisionAndActorCoverage()
    {
        var previous = new Merchora.Application.ReviewerEnrollment(G(4), 1, Identity("fixture-candidate"), G(62), G(1),
            Merchora.Application.ReviewerEnrollmentState.Active, 4, Identity("fixture-proposer"), G(60), Now.AddMinutes(-1), null, null);
        var next = previous with { State = Merchora.Application.ReviewerEnrollmentState.Suspended, Revision = 5, MfaValidatedAt = null, ReauthenticateAfter = Now };
        var denial = new Merchora.Application.ReviewerLifecycleProposal(G(2), previous, next, Identity("fixture-denier"), "fixture_deny", Now, true, true);
        var tx = new Transaction(G(100), G(2), new('d', 64)); var t = Target();
        var evaluated = new ReviewV2LifecycleEvaluation(null, denial, null, tx.CommandDigest);
        Assert.True(ReviewV2Reconciliation.TryPlanDenial(tx, evaluated, G(3), t, Current(), [G(1)], [G(1)], out var pending));
        Assert.Equal(ReviewV2EffectState.Pending, pending!.State);
        Assert.True(ReviewV2Reconciliation.TryPlanDenial(tx, evaluated, G(3), t, Current(), [G(1), G(2)], [G(1)], out var blocked));
        Assert.Equal(ReviewV2EffectState.Blocked, blocked!.State); Assert.Equal(next, denial.Next);
        foreach (var bad in new[] { t with { EventId = G(99) }, t with { OperationId = G(99) }, t with { DenialRevision = 6 },
            t with { Generation = 2 }, t with { EnrollmentId = G(99) }, t with { Target = Identity("foreign-subject") } })
            Assert.False(ReviewV2Reconciliation.TryPlanDenial(tx, evaluated, G(3), bad, Current(), [G(1)], [G(1)], out _));
        Assert.False(ReviewV2Reconciliation.TryPlanDenial(tx with { IsActive = false }, evaluated, G(3), t, Current(), [G(1)], [G(1)], out _));
        Assert.False(ReviewV2Reconciliation.TryPlanDenial(tx with { CommandDigest = new('f', 64) }, evaluated, G(3), t, Current(), [G(1)], [G(1)], out _));
        Assert.False(ReviewV2Reconciliation.TryPlanDenial(tx, evaluated, G(3), t, Current(), [G(1), G(1)], [G(1)], out _));
        Assert.False(ReviewV2Reconciliation.TryPlanDenial(tx, evaluated with { Proposal = denial with { DisableAuthority = false } }, G(3), t, Current(), [G(1)], [G(1)], out _));
        Assert.False(ReviewV2Reconciliation.TryPlanDenial(tx, evaluated with { Proposal = denial with { Next = next with { MfaValidatedAt = Now } } }, G(3), t, Current(), [G(1)], [G(1)], out _));
        Assert.False(ReviewV2Reconciliation.TryPlanDenial(tx, evaluated, G(3), t, Current(), [G(1)], [G(2)], out _));
        Assert.Equal(4, previous.Revision); Assert.Equal(Merchora.Application.ReviewerEnrollmentState.Active, previous.State);
    }
}
