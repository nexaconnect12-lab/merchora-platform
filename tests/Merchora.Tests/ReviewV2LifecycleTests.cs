using System.Globalization;
using System.Collections.Immutable;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Domain;
using Xunit;
using static Merchora.Tests.OfflineReviewEligibilityTests;

namespace Merchora.Tests;

public sealed class ReviewV2LifecycleTests
{
    private static readonly ReviewAuthority Proposer = Authority("fixture-operator", 60), Peer = Authority("fixture-peer", 61);
    private static readonly ReviewV2Profile Security = ReviewV2Profile.For(ReviewV2Purpose.SecurityManagement);
    private static OfflineReviewTrust SecurityTrust() => new(Issuer, PublicIssuer, Security.Audience, Security.Client);
    private static ReviewParticipant Operator(ReviewAuthority authority, DateTimeOffset now) => Participant(authority, now) with
    { Authentication = Auth(authority.Actor, now) with { Audience = Security.Audience, AuthorizedParty = Security.Client } };
    private static ReviewerEnrollment Requested() => new(G(3), 1, Identity("fixture-candidate"), G(62), G(1), ReviewerEnrollmentState.Requested,
        0, Proposer.Actor, Proposer.HumanReference, null, null, null);
    private sealed record Fixture(ReviewV2LifecycleContext Context, ReviewV2LifecycleCommand Command, ReviewParticipant Actor,
        ReviewV2SessionPin Session, ReviewV2ProofBinding Binding, ReviewV2AttestationQuery? Query,
        ReviewV2IdentityStep? Identity, ReviewV2MfaStep? Mfa, ReviewV2MfaRoot? Root, DateTimeOffset Now)
    {
        public ReviewV2LifecycleEvaluation Evaluate() => new OfflineReviewV2Lifecycle(SecurityTrust(), TimeSpan.FromMinutes(20))
            .Evaluate(Context, Command, Actor, Session, Binding, Query, Identity, Mfa, Root, Proposer, Peer, Now);
    }
    private static Fixture Make(ReviewerEnrollment enrollment, ReviewerLifecycleAction action, DateTimeOffset? clock = null, ReviewAuthority? actor = null, ReviewAuthority? targetAuthority = null, ReviewV2IndependentReviewPin? savedReview = null, ReviewV2CaseDecisionPermission decisions = ReviewV2CaseDecisionPermission.None)
    {
        var now = clock ?? Now;
        var source = new ReviewV2SourcePin(ReviewV2SourcePin.FormatVersion, G(90), 1, enrollment.ScopeId, enrollment.Actor,
            enrollment.HumanReference, G(91), 1, 0, Now.AddHours(-1), Now.AddHours(1), false);
        var containment = new ReviewV2ContainmentPin(G(92), 1, enrollment.Actor, enrollment.Id, enrollment.Generation, new('b', 64), false);
        var authority = targetAuthority ?? Authority(enrollment.Actor.Subject, 62) with { EnrollmentId = enrollment.Id, Generation = enrollment.Generation,
            State = enrollment.State, Active = enrollment.State == ReviewerEnrollmentState.Active, LifecycleRevision = enrollment.Revision };
        var context = new ReviewV2LifecycleContext(enrollment, authority, source, containment, DecisionPermissions: decisions);
        Assert.True(ReviewV2LifecycleFacts.TryAuthority(enrollment, authority, source, containment, out var pins, decisions));
        context = context with { ReviewPin = savedReview ?? OfflineReviewV2Lifecycle.ReviewPin(enrollment, authority, pins!, source, containment, decisions) };
        var body = ReviewV2WireTests.Lifecycle(action.ToString()); body["expectedRevision"] = enrollment.Revision.ToString(CultureInfo.InvariantCulture);
        body["generation"] = enrollment.Generation.ToString(CultureInfo.InvariantCulture); body["authorityBindingDigest"] = pins!.ContextDigest;
        var command = Assert.IsType<ReviewV2LifecycleCommand>(ReviewV2WireTests.Parse(body, ReviewV2WireTests.Route("/transitions", security: true)));
        var op = Operator(actor ?? (action == ReviewerLifecycleAction.Review ? Peer : Proposer), now);
        var session = new ReviewV2SessionPin(ReviewV2SessionPin.Version, op.Authority.Actor, ReviewV2Purpose.SecurityManagement,
            Security.Client, new('a', 64), new('c', 64), 1, now.AddMinutes(-1), now.AddMinutes(4), false);
        Assert.True(ReviewV2Canonical.TryCommand(command, op.Authority.Actor, out var digest));
        var binding = new ReviewV2ProofBinding(op.Authority.Actor, session.ProviderSessionDigest, enrollment.Actor, enrollment.HumanReference,
            enrollment.ScopeId, enrollment.Id, enrollment.Generation, enrollment.Revision, pins.ContextDigest, command.OperationId, action, digest!);
        ReviewV2AttestationQuery? query = null; ReviewV2IdentityStep? identity = null; ReviewV2MfaStep? mfa = null; ReviewV2MfaRoot? root = null;
        if (command.IdentityAttestation is { } reference)
        {
            query = new(reference, binding, now, enrollment.ReauthenticateAfter);
            identity = new(new(binding, source.ProvenanceId, source.SourceEnrollmentId, now, now.AddMinutes(2), false),
                ReviewV2LifecycleFacts.SessionDigest(session)!, ReviewV2LifecycleFacts.SourceDigest(source)!, ReviewV2LifecycleFacts.ReferenceDigest(reference)!);
        }
        if (command.MfaAttestation is { } mfaReference)
        {
            query = new(mfaReference, binding, now, enrollment.ReauthenticateAfter);
            var candidate = ReviewV2Profile.For(ReviewV2Purpose.CandidateAttestation);
            root = new(G(93), enrollment.Actor, enrollment.HumanReference, enrollment.ScopeId, enrollment.Id, enrollment.Generation,
                new('d', 64), ReviewV2LifecycleFacts.SourceDigest(source)!, new('e', 64),
                [ReviewerLifecycleAction.ValidateMfa, ReviewerLifecycleAction.Review, ReviewerLifecycleAction.Activate], candidate.Client, candidate.Audience,
                VerificationDecisionPolicy.RequiredAssurance, now.AddMinutes(-1), now.AddMinutes(-1), now.AddMinutes(4), now, now.AddMinutes(4), false);
            Assert.True(ReviewV2LifecycleFacts.TryDeriveMfa(root, source, session, binding, mfaReference, now, now.AddMinutes(2), out mfa));
        }
        return new(context, command, op, session, binding, query, identity, mfa, root, now);
    }
    private static ReviewerEnrollment State(ReviewerEnrollmentState state)
    {
        var target = Requested(); if (state == target.State) return target;
        foreach (var action in new[] { ReviewerLifecycleAction.BindIdentity, ReviewerLifecycleAction.ValidateMfa, ReviewerLifecycleAction.Review, ReviewerLifecycleAction.Activate })
        {
            var result = Make(target, action).Evaluate(); Assert.True(result.Allowed); target = result.Proposal!.Next;
            if (state == target.State) return target;
        }
        return Make(target, state == ReviewerEnrollmentState.Suspended ? ReviewerLifecycleAction.Suspend : ReviewerLifecycleAction.Revoke).Evaluate().Proposal!.Next;
    }
    [Theory, MemberData(nameof(OfflineReviewerLifecycleTests.Transitions), MemberType = typeof(OfflineReviewerLifecycleTests))]
    public void PurposeSpecificEntryPreservesCompleteTransitionMatrix(ReviewerEnrollmentState state, ReviewerLifecycleAction action, int expected)
    {
        var target = State(state); var f = Make(target, action, state == ReviewerEnrollmentState.Suspended ? Now.AddMinutes(2) : Now);
        var result = f.Evaluate();
        if (expected < 0) { Assert.False(result.Allowed); Assert.Null(result.Proposal); return; }
        Assert.True(result.Allowed); Assert.Equal((ReviewerEnrollmentState)expected, result.Proposal!.Next.State);
        Assert.Equal(target.Revision + 1, result.Proposal.Next.Revision); Assert.Same(target, result.Proposal.Previous);
        Assert.Equal(target.Generation, result.Proposal.Next.Generation); Assert.Equal(state, target.State);
    }
    [Fact]
    public void CandidatePurposeIsRetainedAndManagerOrBusinessProofCannotSubstitute()
    {
        var f = Make(State(ReviewerEnrollmentState.IdentityBound), ReviewerLifecycleAction.ValidateMfa);
        Assert.True(f.Evaluate().Allowed); Assert.NotEqual(Security.Client, f.Root!.Client);
        Assert.False((f with { Root = f.Root with { Client = Security.Client, Audience = Security.Audience } }).Evaluate().Allowed);
        Assert.False((f with { Mfa = f.Mfa! with { Fact = f.Mfa.Fact with { SourceClient = Security.Client } } }).Evaluate().Allowed);
        Assert.False((f with { Actor = Participant(Proposer) }).Evaluate().Allowed);
        Assert.False((f with { Actor = f.Actor with { SignedCapabilities = ReviewCapability.Read | ReviewCapability.Decide } }).Evaluate().Allowed);
        Assert.False((f with { Actor = f.Actor with { Authority = Proposer with { ScopeId = G(99) } } }).Evaluate().Allowed);
    }
    [Fact]
    public void SessionEpochProviderAndLocalBindingsAreDistinctAndWithdrawalFailsClosed()
    {
        var f = Make(State(ReviewerEnrollmentState.IdentityBound), ReviewerLifecycleAction.ValidateMfa);
        foreach (var bad in new[] { f.Session with { Format = "1" }, f.Session with { Epoch = 0 }, f.Session with { Epoch = 2 },
            f.Session with { Revoked = true }, f.Session with { LocalSessionDigest = new('f', 64) }, f.Session with { ProviderSessionDigest = new('f', 64) },
            f.Session with { ValidUntil = Now }, f.Session with { ValidFrom = Now.AddTicks(1) }, f.Session with { ValidUntil = Now.AddHours(1) },
            f.Session with { Purpose = ReviewV2Purpose.BusinessReview }, f.Session with { Actor = Identity("another-operator") } })
            Assert.False((f with { Session = bad }).Evaluate().Allowed);
        Assert.NotEqual(f.Session.ProviderSessionDigest, ReviewV2LifecycleFacts.SessionDigest(f.Session));
        Assert.False(ReviewV2LifecycleFacts.LiveSession(null, Now));
    }
    [Fact]
    public void SourceEpochProvenanceAndContainmentAreVersionedCanonicalPins()
    {
        var f = Make(Requested(), ReviewerLifecycleAction.BindIdentity); var c = f.Context;
        Assert.True(ReviewV2LifecycleFacts.TryAuthority(c.Enrollment, c.ProspectiveAuthority, c.Source, c.Containment, out var baseline));
        Assert.True(ReviewV2Canonical.TryAuthority(c.Enrollment, c.ProspectiveAuthority, ReviewV2CaseDecisionPermission.None, out var old));
        Assert.NotEqual(old!.ContextDigest, baseline!.ContextDigest);
        foreach (var source in new[] { c.Source with { Generation = 2 }, c.Source with { Version = 2 }, c.Source with { WithdrawalEpoch = 1 },
            c.Source with { ProvenanceId = G(99) }, c.Source with { SourceEnrollmentId = G(99) }, c.Source with { Withdrawn = true } })
        {
            Assert.True(ReviewV2LifecycleFacts.TryAuthority(c.Enrollment, c.ProspectiveAuthority, source, c.Containment, out var changed));
            Assert.NotEqual(baseline.ContextDigest, changed!.ContextDigest); Assert.False((f with { Context = c with { Source = source } }).Evaluate().Allowed);
        }
        foreach (var source in new[] { c.Source with { Format = "1" }, c.Source with { Target = Identity("other") }, c.Source with { ScopeId = G(99) },
            c.Source with { HumanReference = G(99) }, c.Source with { WithdrawalEpoch = -1 }, c.Source with { Generation = 0 } })
            Assert.False(ReviewV2LifecycleFacts.TryAuthority(c.Enrollment, c.ProspectiveAuthority, source, c.Containment, out _));
        Assert.True(ReviewV2LifecycleFacts.TryAuthority(c.Enrollment, c.ProspectiveAuthority, c.Source, c.Containment with { RecoveryBlocked = true }, out var fenced));
        Assert.NotEqual(baseline.ContextDigest, fenced!.ContextDigest); Assert.Equal(baseline.ProspectiveGrantDigest, fenced.ProspectiveGrantDigest);
        var prior = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            Assert.True(ReviewV2LifecycleFacts.TryAuthority(c.Enrollment, c.ProspectiveAuthority, c.Source with { ValidFrom = c.Source.ValidFrom.ToOffset(TimeSpan.FromHours(8)) }, c.Containment, out var normalized));
            Assert.Equal(baseline, normalized);
        }
        finally { CultureInfo.CurrentCulture = prior; }
    }
    [Fact]
    public void RootIsNotAnOperatorStepAndIndependentOperatorMustDeriveItsOwnStep()
    {
        var f = Make(State(ReviewerEnrollmentState.MfaValidated), ReviewerLifecycleAction.Review); var source = f.Context.Source;
        var otherSession = f.Session with { Actor = Proposer.Actor, LocalSessionDigest = new('f', 64) };
        var otherBinding = f.Binding with { Operator = Proposer.Actor };
        Assert.True(ReviewV2LifecycleFacts.TryDeriveMfa(f.Root, source, otherSession, otherBinding, f.Query!.Reference, Now, Now.AddMinutes(2), out var otherStep));
        Assert.NotEqual(f.Mfa!.SessionDigest, otherStep!.SessionDigest);
        Assert.False(ReviewV2LifecycleFacts.MfaStep(f.Mfa, f.Root, source, otherSession, f.Query! with { Binding = otherBinding }, null));
        Assert.False(ReviewV2LifecycleFacts.MfaStep(otherStep, f.Root, source, f.Session, f.Query, null));
        Assert.Equal(f.Root!.AuthenticatedAt, otherStep.Fact.AuthenticatedAt);
        Assert.True(ReviewV2LifecycleFacts.Root(f.Root with { AllowedActions = f.Root.AllowedActions.Reverse().ToImmutableArray() }, source, Now));
        Assert.Equal(ReviewV2LifecycleFacts.RootDigest(f.Root, source, Now), ReviewV2LifecycleFacts.RootDigest(f.Root with { AllowedActions = f.Root.AllowedActions.Reverse().ToImmutableArray() }, source, Now));
    }
    [Fact]
    public void CandidateRootRequiresExactConsentSourcePurposeTargetAndTimeWindows()
    {
        var f = Make(State(ReviewerEnrollmentState.IdentityBound), ReviewerLifecycleAction.ValidateMfa); var r = f.Root!;
        foreach (var bad in new[] { r with { AllowedActions = [] }, r with { AllowedActions = default }, r with { AllowedActions = [ReviewerLifecycleAction.Revoke] },
            r with { AllowedActions = [ReviewerLifecycleAction.ValidateMfa, ReviewerLifecycleAction.ValidateMfa] }, r with { ConsentDigest = "" },
            r with { SourceDigest = new('f', 64) }, r with { Withdrawn = true }, r with { Assurance = "password" },
            r with { AuthenticatedAt = Now.AddTicks(1) }, r with { SourceIssuedAt = Now.AddTicks(1) }, r with { RecordedAt = Now.AddTicks(1) },
            r with { ValidUntil = Now }, r with { ValidUntil = Now.AddMinutes(4).AddTicks(1) }, r with { SourceExpiresAt = Now.AddHours(1) },
            r with { CandidateSessionDigest = "raw-session" }, r with { Target = Identity("other") }, r with { HumanReference = G(99) } })
            Assert.False(ReviewV2LifecycleFacts.Root(bad, f.Context.Source, Now));
        Assert.False(ReviewV2LifecycleFacts.TryDeriveMfa(r, f.Context.Source, f.Session, f.Binding with { Generation = 2 }, f.Query!.Reference, Now, Now.AddMinutes(2), out _));
        Assert.False(ReviewV2LifecycleFacts.TryDeriveMfa(r, f.Context.Source, f.Session, f.Binding, f.Query!.Reference, Now, Now.AddMinutes(2).AddTicks(1), out _));
        Assert.False(ReviewV2LifecycleFacts.TryDeriveMfa(r, f.Context.Source, f.Session, f.Binding, f.Query!.Reference, Now, Now, out _));
    }
    [Fact]
    public void LockWaitExpiryAndStoredMfaOrderingAreStrictWithoutRefreshingAuthentication()
    {
        var f = Make(State(ReviewerEnrollmentState.MfaValidated), ReviewerLifecycleAction.Review);
        Assert.True(f.Evaluate().Allowed);
        Assert.False((f with { Now = Now.AddMinutes(2), Query = f.Query! with { Now = Now.AddMinutes(2) } }).Evaluate().Allowed);
        Assert.False(ReviewV2LifecycleFacts.MfaStep(f.Mfa, f.Root, f.Context.Source, f.Session, f.Query, f.Root!.AuthenticatedAt.AddTicks(1)));
        Assert.True(ReviewV2LifecycleFacts.MfaStep(f.Mfa, f.Root, f.Context.Source, f.Session, f.Query, f.Root.AuthenticatedAt));
        Assert.False(ReviewV2LifecycleFacts.MfaStep(f.Mfa, f.Root, f.Context.Source, f.Session, f.Query! with { ReauthenticateAfter = f.Root.AuthenticatedAt }, null));
        Assert.True(ReviewV2LifecycleFacts.MfaStep(f.Mfa, f.Root, f.Context.Source, f.Session, f.Query! with { ReauthenticateAfter = f.Root.AuthenticatedAt.AddTicks(-1) }, null));
    }
    [Fact]
    public void EveryImmutableProofPinIsRequiredWhileReplacementHandlePreservesCommand()
    {
        const long large = 9007199254740993;
        var largeRevision = Make(Requested() with { Revision = large }, ReviewerLifecycleAction.BindIdentity).Evaluate();
        Assert.True(largeRevision.Allowed); Assert.Equal(large + 1, largeRevision.Proposal!.Next.Revision);
        var f = Make(State(ReviewerEnrollmentState.IdentityBound), ReviewerLifecycleAction.ValidateMfa);
        foreach (var binding in new[] { f.Binding with { OperationId = G(99) }, f.Binding with { CommandDigest = new('f', 64) },
            f.Binding with { EnrollmentId = G(99) }, f.Binding with { ExpectedRevision = 9007199254740993 }, f.Binding with { Generation = 2 },
            f.Binding with { AuthorityBindingDigest = new('f', 64) }, f.Binding with { Action = ReviewerLifecycleAction.Activate },
            f.Binding with { ScopeId = G(99) }, f.Binding with { Target = new(PublicIssuer, f.Binding.Target.Subject) }, f.Binding with { HumanReference = G(99) } })
            Assert.False((f with { Binding = binding }).Evaluate().Allowed);
        var body = ReviewV2WireTests.Lifecycle(); body["expectedRevision"] = f.Command.ExpectedRevision.ToString(CultureInfo.InvariantCulture);
        body["action"] = f.Command.Action.ToString(); body["authorityBindingDigest"] = f.Command.AuthorityBindingDigest;
        body["mfaAttestationRef"] = ReviewV2WireTests.Reference(4);
        var replaced = Assert.IsType<ReviewV2LifecycleCommand>(ReviewV2WireTests.Parse(body, f.Command.Route));
        Assert.True(ReviewV2Canonical.TryCommand(replaced, f.Actor.Authority.Actor, out var digest)); Assert.Equal(f.Binding.CommandDigest, digest);
        Assert.False((f with { Command = replaced }).Evaluate().Allowed); // old query handle cannot satisfy the replacement command
        Assert.True(ReviewV2LifecycleFacts.TryDeriveMfa(f.Root, f.Context.Source, f.Session, f.Binding, replaced.MfaAttestation!.Value, Now, Now.AddMinutes(2), out var replacementStep));
        Assert.True((f with { Command = replaced, Query = f.Query! with { Reference = replaced.MfaAttestation.Value }, Mfa = replacementStep }).Evaluate().Allowed);
    }
    [Fact]
    public void IdentityStepsCannotOutliveSourceSessionOrUseCandidateMfaInstead()
    {
        var f = Make(Requested(), ReviewerLifecycleAction.BindIdentity); var step = f.Identity!;
        foreach (var bad in new[] { step with { SourceDigest = new('f', 64) }, step with { SessionDigest = new('f', 64) },
            step with { Fact = step.Fact with { SourceEnrollmentId = G(99) } }, step with { Fact = step.Fact with { ProvenanceId = G(99) } },
            step with { Fact = step.Fact with { ValidUntil = Now.AddMinutes(2).AddTicks(1) } }, step with { Fact = step.Fact with { Withdrawn = true } } })
            Assert.False((f with { Identity = bad }).Evaluate().Allowed);
        Assert.False((f with { Identity = null }).Evaluate().Allowed);
        Assert.False((f with { Context = f.Context with { Source = f.Context.Source with { ValidUntil = Now } } }).Evaluate().Allowed);
    }
    [Fact]
    public void DenialNeedsNoTargetCooperationAndSelfDenialHasNoReplayBypass()
    {
        var active = State(ReviewerEnrollmentState.Active); var self = Authority(active.Actor.Subject, 62);
        var f = Make(active, ReviewerLifecycleAction.Suspend, actor: self); var result = f.Evaluate(); Assert.True(result.Allowed);
        Assert.True(result.Proposal!.DisableAuthority); Assert.Null(result.Proposal.Next.MfaValidatedAt); Assert.Null(result.Proposal.Next.IndependentReview);
        Assert.Equal(Now, result.Proposal.Next.ReauthenticateAfter);
        var recovered = Make(result.Proposal.Next, ReviewerLifecycleAction.ValidateMfa, Now.AddMinutes(2)); Assert.True(recovered.Evaluate().Allowed);
        Assert.False(Make(result.Proposal.Next, ReviewerLifecycleAction.Activate, Now.AddMinutes(2)).Evaluate().Allowed);
        Assert.False((f with { Actor = f.Actor with { Authority = self with { Active = false } } }).Evaluate().Allowed);
    }
    private sealed record Transaction(Guid TransactionId, Guid OperationId, string CommandDigest, bool IsActive = true) : IReviewV2LifecycleTransaction;
    [Fact]
    public void ConsumptionProposalPinsCallerTransactionAndHashesActualReferenceWithoutConsuming()
    {
        var f = Make(State(ReviewerEnrollmentState.IdentityBound), ReviewerLifecycleAction.ValidateMfa);
        var tx = new Transaction(G(100), f.Command.OperationId, f.Binding.CommandDigest);
        Assert.True(ReviewV2ConsumptionContracts.TryPlanMfa(tx, f.Query, f.Session, f.Context.Source, f.Root, f.Mfa, null, out var first));
        Assert.Equal(tx.TransactionId, first!.TransactionId); Assert.Equal(f.Command.OperationId, first.OperationId);
        Assert.True(ReviewV2ConsumptionContracts.TryPlanMfa(tx, f.Query, f.Session, f.Context.Source, f.Root, f.Mfa, null, out var retry)); Assert.Equal(first, retry);
        Assert.True(ReviewV2AttestationReference.TryParse(ReviewV2WireTests.Reference(4), out var reference));
        Assert.True(ReviewV2LifecycleFacts.TryDeriveMfa(f.Root, f.Context.Source, f.Session, f.Binding, reference, Now, Now.AddMinutes(2), out var replacementStep));
        Assert.True(ReviewV2ConsumptionContracts.TryPlanMfa(tx, f.Query! with { Reference = reference }, f.Session, f.Context.Source, f.Root, replacementStep, null, out var replaced));
        Assert.NotEqual(first.ReferenceDigest, replaced!.ReferenceDigest);
        foreach (var bad in new[] { tx with { IsActive = false }, tx with { TransactionId = Guid.Empty }, tx with { OperationId = G(99) }, tx with { CommandDigest = new('f', 64) } })
            Assert.False(ReviewV2ConsumptionContracts.TryPlanMfa(bad, f.Query, f.Session, f.Context.Source, f.Root, f.Mfa, null, out _));
        Assert.False(ReviewV2ConsumptionContracts.TryPlanMfa(tx, f.Query! with { Reference = default }, f.Session, f.Context.Source, f.Root, f.Mfa, null, out _));
        Assert.False(ReviewV2ConsumptionContracts.TryPlanMfa(tx, f.Query, f.Session, f.Context.Source, f.Root, null, null, out _));
        Assert.DoesNotContain(f.Query!.Reference.Value, first.ToString()); Assert.Equal(ReviewerEnrollmentState.IdentityBound, f.Context.Enrollment.State);
    }
    [Fact]
    public void ReplayUsesOriginalOperationAndCurrentScopedSecurityAccessBeforeNewProofEligibility()
    {
        var f = Make(State(ReviewerEnrollmentState.IdentityBound), ReviewerLifecycleAction.ValidateMfa);
        var receipt = new ReviewV2LifecycleReservation(ReviewV2LifecycleReservation.Version, f.Command.OperationId, f.Binding.CommandDigest,
            f.Actor.Authority.Actor, G(1), f.Context.Enrollment.Id, 1, G(101), f.Command.ExpectedRevision + 1, Now);
        var later = Now.AddMinutes(10); var actor = Operator(Proposer with { Capabilities = ReviewCapability.SuspendAuthority }, later) with { SignedCapabilities = ReviewCapability.SuspendAuthority };
        var session = f.Session with { ValidFrom = later.AddMinutes(-1), ValidUntil = later.AddMinutes(4) };
        Assert.Equal(ReviewV2LifecycleReplayResult.OriginalReceipt, ReviewV2LifecycleReplay.Inspect(SecurityTrust(), f.Command, G(1), actor, session, receipt, later));
        Assert.Equal(ReviewV2LifecycleReplayResult.NewOperation, ReviewV2LifecycleReplay.Inspect(SecurityTrust(), f.Command, G(1), actor, session, null, later));
        foreach (var bad in new[] { receipt with { Format = "internal-kind-3" }, receipt with { Actor = Peer.Actor }, receipt with { CommandDigest = new('f', 64) },
            receipt with { ScopeId = G(99) }, receipt with { EnrollmentId = G(99) }, receipt with { Generation = 2 }, receipt with { Revision = receipt.Revision + 1 }, receipt with { EventId = Guid.Empty } })
            Assert.Equal(ReviewV2LifecycleReplayResult.Conflict, ReviewV2LifecycleReplay.Inspect(SecurityTrust(), f.Command, G(1), actor, session, bad, later));
        Assert.Equal(ReviewV2LifecycleReplayResult.Denied, ReviewV2LifecycleReplay.Inspect(SecurityTrust(), f.Command, G(99), actor, session, receipt, later));
        Assert.Equal(ReviewV2LifecycleReplayResult.Denied, ReviewV2LifecycleReplay.Inspect(SecurityTrust(), f.Command, G(1), actor with { Authority = actor.Authority with { Active = false } }, session, receipt, later));
    }
    [Fact]
    public void PrivateFactDiagnosticsExposeNoIdentitySessionOrProofMaterial()
    {
        var f = Make(State(ReviewerEnrollmentState.IdentityBound), ReviewerLifecycleAction.ValidateMfa);
        foreach (var item in new object[] { f.Context, f.Context.Source, f.Context.Containment, f.Session, f.Root!, f.Mfa! })
        {
            var text = item.ToString()!; Assert.DoesNotContain(Issuer, text); Assert.DoesNotContain("fixture-", text);
            Assert.DoesNotContain(f.Session.LocalSessionDigest, text); Assert.DoesNotContain(f.Root!.ConsentDigest, text);
        }
    }
    [Fact]
    public void SessionAndSourceFormatsHaveIndependentGoldenVectors()
    {
        var f = Make(Requested(), ReviewerLifecycleAction.BindIdentity);
        // Independent JSON/SHA-256 calculation using decimal .NET UTC ticks, not the production serializer.
        Assert.Equal("473580db9b1d66f1d2c7a25d2c6a8684d2cbf79e213db662750c8366f64b1dad", ReviewV2LifecycleFacts.SessionDigest(f.Session));
        Assert.Equal("0292c8851d3aeb02c73c3cb95c1496e7902e23be315914f9f8c55e3669f3ead8", ReviewV2LifecycleFacts.SourceDigest(f.Context.Source));
    }
    [Fact]
    public void ActivationRequiresTheOriginalV2ReviewOfExactlyTheProspectiveGrantAndSource()
    {
        var reviewed = State(ReviewerEnrollmentState.IndependentlyReviewed); var f = Make(reviewed, ReviewerLifecycleAction.Activate);
        Assert.True(f.Evaluate().Allowed); Assert.NotNull(f.Context.ReviewPin);
        Assert.False((f with { Context = f.Context with { ReviewPin = null } }).Evaluate().Allowed);
        var expanded = Make(reviewed, ReviewerLifecycleAction.Activate,
            targetAuthority: f.Context.ProspectiveAuthority with { GrantRevision = f.Context.ProspectiveAuthority.GrantRevision + 1 }, savedReview: f.Context.ReviewPin);
        Assert.False(expanded.Evaluate().Allowed);
        Assert.False(Make(reviewed, ReviewerLifecycleAction.Activate, savedReview: f.Context.ReviewPin, decisions: ReviewV2CaseDecisionPermission.Suspend).Evaluate().Allowed); // all new command/proof pins are fresh; only independent review is stale
        foreach (var pin in new[] { f.Context.ReviewPin! with { Format = "1" }, f.Context.ReviewPin! with { SourceDigest = new('f', 64) },
            f.Context.ReviewPin! with { ProspectiveGrantDigest = new('f', 64) }, f.Context.ReviewPin! with { ContainmentPlanDigest = new('f', 64) },
            f.Context.ReviewPin! with { Generation = 2 }, f.Context.ReviewPin! with { EnrollmentRevision = reviewed.Revision + 1 } })
            Assert.False((f with { Context = f.Context with { ReviewPin = pin } }).Evaluate().Allowed);
        var review = Make(State(ReviewerEnrollmentState.MfaValidated), ReviewerLifecycleAction.Review).Evaluate();
        Assert.True(review.Allowed); Assert.Equal(f.Context.ReviewPin, review.ReviewPin);
        Assert.False(Make(reviewed, ReviewerLifecycleAction.Activate, actor: Proposer with { HumanReference = G(62) }).Evaluate().Allowed);
    }
    [Fact]
    public void IdentityConsumptionNeedsVerifiedBoundStepAndAnActiveTransaction()
    {
        var f = Make(Requested(), ReviewerLifecycleAction.BindIdentity); var tx = new Transaction(G(100), f.Command.OperationId, f.Binding.CommandDigest);
        Assert.True(ReviewV2ConsumptionContracts.TryPlanIdentity(tx, f.Query, f.Session, f.Context.Source, f.Identity, out var plan));
        Assert.Equal(f.Identity!.Fact.ProvenanceId, plan!.ProvenanceId);
        Assert.False(ReviewV2ConsumptionContracts.TryPlanIdentity(tx, f.Query, f.Session, f.Context.Source, null, out _));
        Assert.False(ReviewV2ConsumptionContracts.TryPlanIdentity(tx with { IsActive = false }, f.Query, f.Session, f.Context.Source, f.Identity, out _));
        Assert.False(ReviewV2ConsumptionContracts.TryPlanIdentity(tx, f.Query, f.Session, f.Context.Source with { Withdrawn = true }, f.Identity, out _));
        Assert.False(ReviewV2ConsumptionContracts.TryPlanIdentity(tx, f.Query, f.Session, f.Context.Source,
            f.Identity with { ReferenceDigest = new('f', 64) }, out _));
    }
}
