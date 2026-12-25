using System.Globalization;
using System.Text.Json;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Application.Sources;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;
using static Merchora.Tests.OfflineReviewEligibilityTests;

namespace Merchora.Tests.Live;

public sealed partial class ReviewPersistenceDatabaseTests
{
    private async Task<(SourceAdmissionProposal Sponsor, SourceAdmissionProposal Target, SourceAdmissionProposal Reviewer)>
        FlowSetup()
    {
        // Only identity binding is historical. All three MFA-backed transitions use the staged roles.
        var plans = await SeedLifecycleHistory();
        await StageSecurityReader(SlrRole, IssueRole, SessionRole, CandidateIssue, CandidateLocal, ChallengeRole,
            ReserveRole, ConsentRole, ClaimRole, ReviewStorageRole.ClaimedReader, RootRole, StepRole,
            ReviewStorageRole.StepReader, ConsumerRole);
        await LbiCounts(1, 1);
        return plans;
    }

    private async Task<(ReviewV2CallerFacts Caller, string Handle)> FreshFlowOperator(ReviewAuthority actor)
    {
        clock.Set(CbiNow().AddSeconds(1));
        var caller = SecurityCaller(actor) with { SessionDigest = H(Guid.NewGuid().ToString("D")),
            AuthenticatedAt = CbiNow(), IssuedAt = CbiNow() };
        return (caller, Assert.IsType<string>((await IssuerStore().IssueAsync(caller)).Handle));
    }

    private async Task<(CandidateChallengeRequest Request, CandidateChallengeBinding Binding)> PrepareFlowStep(
        ReviewerLifecycleAction action, int revision)
    {
        var actor = action == ReviewerLifecycleAction.Review ? peer : proposer;
        var (caller, handle) = await FreshFlowOperator(actor);
        var view = Assert.IsType<ReviewV2LifecycleView>((await SlrRead(ContextPath, session: handle, caller: caller)).Context);
        Assert.Equal(revision, view.Revision);
        Assert.Contains(action, view.Actions);
        var confirmation = Assert.IsType<ReviewV2SecurityConfirmation>(
            (await SlrRead(ConfirmPath, session: handle, caller: caller)).Confirmation);
        Assert.Equal(view.AuthorityBindingDigest, confirmation.AuthorityBindingDigest);
        Assert.Equal(view.Revision, confirmation.Revision);
        var body = JsonSerializer.SerializeToUtf8Bytes(new
        {
            contractVersion = "2", operationId = Guid.NewGuid().ToString("D"),
            expectedRevision = view.Revision.ToString(CultureInfo.InvariantCulture),
            generation = view.Generation.ToString(CultureInfo.InvariantCulture),
            authorityBindingDigest = view.AuthorityBindingDigest, action = action.ToString(),
            reasonCode = "fixture_lifecycle", identityAttestationRef = (string?)null,
            mfaAttestationRef = PostgresReviewStore.BrokerHandle()
        });
        Assert.True(ReviewV2Wire.TryRoute("POST", $"/api/admin/v2/reviewer-enrollments/{view.EnrollmentId:D}/transitions", out var route));
        Assert.Null(ReviewV2Wire.ParseRequest(route!, "application/json", body, out var parsed));
        var user = CbiAuthentication() with { ProviderSessionDigest = H(Guid.NewGuid().ToString("D")) };
        var local = Assert.IsType<string>((await CandidateSessions().IssueAsync(user)).Handle);
        var q = new CandidateChallengeRequest(Assert.IsType<ReviewV2LifecycleCommand>(parsed), caller, handle, user, local);
        var b = Assert.IsType<CandidateChallengeBinding>(await Challenges().BindAsync(q));
        Assert.Null(await Reservations().ReserveAsync(q, b));
        Assert.Null(await Consent(q, b));
        Assert.Null(await Claim(q, b));
        clock.Set(CbiNow().AddSeconds(2));
        var callback = new GeneratedCandidateCallback(b, CbiAuthentication() with { ProviderSessionDigest = user.ProviderSessionDigest });
        Assert.True(await CallbackReader().EligibleAsync(q, callback));
        Assert.Null(await RootWriter().ConsumeAsync(q, callback));
        Assert.Null(await StepWriter().DeriveAsync(q, b));
        Assert.True(await StoredSteps().EligibleAsync(q, b));
        return (q, b);
    }

    private async Task<ReviewV2LifecycleOriginal> CompleteFlowStep(ReviewerLifecycleAction action, int revision)
    {
        var (q, b) = await PrepareFlowStep(action, revision);
        var path = $"operations/{q.Command.OperationId:D}";
        SlrClosed(await SlrRead(path, session: q.OperatorHandle, caller: q.Operator));
        // Simulate a lost command response. Recovery knows only the original operation and enrollment.
        _ = await Consumer().ConsumeAsync(q, b);
        Assert.Null(await Sessions().RevokeAsync(q.Operator, q.OperatorHandle, default));
        Assert.Null(await CandidateSessions().RevokeAsync(q.Candidate, q.CandidateHandle, default));
        SlrClosed(await SlrRead(path, session: q.OperatorHandle, caller: q.Operator));
        Assert.Null((await Consumer().ConsumeAsync(q, b)).Receipt);
        var actor = action == ReviewerLifecycleAction.Review ? peer : proposer;
        var (caller, handle) = await FreshFlowOperator(actor);
        Assert.True(handle != q.OperatorHandle && caller.SessionDigest != q.Operator.SessionDigest);
        var recovered = Assert.IsType<ReviewV2LifecycleOriginal>((await SlrRead(path, session: handle, caller: caller)).Receipt);
        Assert.Equal(q.Command.OperationId, recovered.OperationId);
        Assert.Equal(candidate.Id, recovered.EnrollmentId);
        Assert.Equal(revision + 1, recovered.Revision);
        Assert.Equal(recovered, (await SlrRead(path, session: handle, caller: caller)).Receipt);
        var other = await FreshFlowOperator(actor == peer ? proposer : peer);
        SlrClosed(await SlrRead(path, session: other.Handle, caller: other.Caller));
        if (action == ReviewerLifecycleAction.ValidateMfa)
        {
            var selfReview = Assert.IsType<ReviewV2LifecycleView>((await SlrRead(ContextPath, session: handle, caller: caller)).Context);
            Assert.DoesNotContain(ReviewerLifecycleAction.Review, selfReview.Actions);
        }
        Assert.Null(await Sessions().RevokeAsync(other.Caller, other.Handle, default));
        Assert.Null(await Sessions().RevokeAsync(caller, handle, default));
        await using var db = Owner();
        var receipt = await db.Set<ReviewV2LifecycleReceiptRow>().SingleAsync(x => x.OperationId == recovered.OperationId);
        var used = await db.Set<ReviewV2ConsumptionRow>().SingleAsync(x => x.OperationId == recovered.OperationId);
        Assert.True(receipt.EventId == recovered.EventId && receipt.Action == (int)action &&
            receipt.Revision == recovered.Revision && used.ReferenceDigest == ReviewV2LifecycleFacts.ReferenceDigest(q.Command.MfaAttestation!.Value));
        await LbiCounts(revision + 1, revision + 1);
        return recovered;
    }

    private async Task FlowEffects(int committed, int prepared, int withdrawals)
    {
        await using var db = Owner();
        var row = await db.Set<ReviewEnrollmentRow>().SingleAsync(x => x.Id == candidate.Id);
        var enrolled = ReviewSnapshotCodec.Read<ReviewerEnrollment>(row.Payload);
        var authority = await db.Set<ReviewAuthorityRow>().SingleAsync(x => x.EnrollmentId == candidate.Id);
        Assert.Equal(committed + 1, row.Revision);
        Assert.Equal(row.Revision, authority.LifecycleRevision);
        Assert.Equal(committed == 3, authority.Active);
        Assert.Equal(committed switch
        {
            1 => ReviewerEnrollmentState.MfaValidated,
            2 => ReviewerEnrollmentState.IndependentlyReviewed,
            _ => ReviewerEnrollmentState.Active
        }, enrolled.State);
        Assert.NotNull(enrolled.MfaValidatedAt);
        Assert.Equal(prepared, await db.Set<ReviewV2ProofRootRow>().CountAsync());
        Assert.Equal(prepared + 1, await db.Set<ReviewV2ProofStepRow>().CountAsync());
        if (committed >= 2) Assert.True(enrolled.IndependentReview?.Actor == peer.Actor && peer.Actor != enrolled.ProposedBy);
        Assert.Equal(prepared, await db.Set<ReviewV2OperationConsentRow>().CountAsync());
        Assert.Equal(prepared, await db.Set<ReviewV2ChallengeClaimRow>().CountAsync());
        Assert.Equal(prepared, await db.Set<ReviewV2ProofRootRow>().Select(x => x.CandidateSessionHash).Distinct().CountAsync());
        Assert.Equal(prepared, await db.Set<ReviewV2ProofStepRow>().Where(x => x.Kind == 1).Select(x => x.OperatorSessionHash).Distinct().CountAsync());
        Assert.False((await Cutover().InspectAsync(G(1))).ManagedEnabled);
        await SourceCounts(3, withdrawals);
        await LbiCounts(committed + 1, committed + 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SflFullFlowWithFreshSessionsAndRecovery()
    {
        await FlowSetup();
        var mfa = await CompleteFlowStep(ReviewerLifecycleAction.ValidateMfa, 1);
        var review = await CompleteFlowStep(ReviewerLifecycleAction.Review, 2);
        var activation = await CompleteFlowStep(ReviewerLifecycleAction.Activate, 3);
        foreach (var (original, actor) in new[] { (mfa, proposer), (review, peer), (activation, proposer) })
        {
            var (caller, handle) = await FreshFlowOperator(actor);
            Assert.Equal(original, (await SlrRead($"operations/{original.OperationId:D}", session: handle, caller: caller)).Receipt);
            Assert.Null(await Sessions().RevokeAsync(caller, handle, default));
        }
        await FlowEffects(3, 3, 0);
        Assert.Null((await CandidateSessions().IssueAsync(CbiAuthentication())).Handle);
    }

    private async Task FlowWithdrawal(bool reviewed, bool target)
    {
        var plans = await FlowSetup();
        var last = await CompleteFlowStep(ReviewerLifecycleAction.ValidateMfa, 1);
        if (reviewed) last = await CompleteFlowStep(ReviewerLifecycleAction.Review, 2);
        var recovery = await FreshFlowOperator(reviewed ? peer : proposer);
        var path = $"operations/{last.OperationId:D}";
        Assert.Equal(last, (await SlrRead(path, session: recovery.Handle, caller: recovery.Caller)).Receipt);
        var revision = reviewed ? 3 : 2;
        var (q, b) = await PrepareFlowStep(reviewed ? ReviewerLifecycleAction.Activate : ReviewerLifecycleAction.Review, revision);
        await ManagedWithdraw(target ? plans.Target : reviewed ? plans.Reviewer : plans.Sponsor);
        SlrClosed(await SlrRead(path, session: recovery.Handle, caller: recovery.Caller));
        Assert.False(await StoredSteps().EligibleAsync(q, b));
        Assert.Equal(ReviewPersistenceError.Denied, (await Consumer().ConsumeAsync(q, b)).Error);
        SlrClosed(await SlrRead(ContextPath, session: q.OperatorHandle, caller: q.Operator));
        SlrClosed(await SlrRead($"operations/{q.Command.OperationId:D}", session: q.OperatorHandle, caller: q.Operator));
        await FlowEffects(revision - 1, revision, 1);
    }

    [ReviewPersistenceDatabaseFact] public Task SflCandidateBeforeReview() => FlowWithdrawal(false, true);
    [ReviewPersistenceDatabaseFact] public Task SflSponsorBeforeReview() => FlowWithdrawal(false, false);
    [ReviewPersistenceDatabaseFact] public Task SflCandidateBeforeActivation() => FlowWithdrawal(true, true);
    [ReviewPersistenceDatabaseFact] public Task SflReviewerBeforeActivation() => FlowWithdrawal(true, false);
}
