using System.Net;
using System.Reflection;
using System.Text.Json;
using Merchora.Api;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Application.Sources;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;
using static Merchora.Tests.OfflineReviewEligibilityTests;

namespace Merchora.Tests.Live;

public sealed partial class ReviewPersistenceDatabaseTests
{
    private readonly Dictionary<IdentityKey, SourceAdmissionProposal> sweepAdmissions = [];
    private SourceDependencyKey SweepConsent => sweepAdmissions[completer.Actor].Bundle.Dependencies.Pins
        .Single(x => x.Key.Kind == SourceDependencyKind.Consent).Key;

    private async Task<SourceApiState> SweepSetup(FenceCensus? census = null)
    {
        await SetupDecisionPolicy();
        await MapV2();
        await SetupDecisionGrant();
        var state = await SourceApiSetup(admitted: false, sweep: true);
        try
        {
            var bundle = sweepAdmissions[candidate.Actor].Bundle;
            var source = sourceFixture.IdentitySource;
            await LbiSetup(admitted: new(ReviewV2SourcePin.FormatVersion, source.Id, source.Generation, G(1),
                candidate.Actor, candidate.HumanReference, bundle.Id, bundle.Revision, 0,
                bundle.ValidFrom, bundle.ValidUntil, false));
            Assert.True((await LbiSend(await LbiRequest(ReviewerLifecycleAction.BindIdentity, G(9901)))).Succeeded);
            await CreatePrivateAndLegacyProfiles(includePrivate: false);
            if (census is null) await StageDeclaredRoles();
            else await StageFences(state, census);
            await SourceApiAdmit(state);
            await SourceCounts(8, 0);
            return state;
        }
        catch { await state.DisposeAsync(); throw; }
    }

    private async Task SweepEffects(int withdrawals)
    {
        await using var db = Owner();
        Assert.Equal(8 + withdrawals, await db.Set<SourceOperationRow>().CountAsync());
        Assert.Equal(8 + withdrawals, await db.Set<SourceAuditRow>().CountAsync());
        Assert.Equal(8 + withdrawals, await db.Set<SourceReceiptRow>().CountAsync());
        Assert.Equal(8, await db.Set<SourceAdmissionRow>().CountAsync());
        Assert.Equal(withdrawals, await db.Set<SourceManifestRow>().CountAsync());
        Assert.Equal(withdrawals, await db.Set<SourceManifestRow>().CountAsync(x => x.RecoveryBlocked));
        Assert.Equal(withdrawals, await db.Set<SourceGuardRow>().CountAsync(x => x.Withdrawn));
        Assert.False((await Cutover().InspectAsync(G(1))).ManagedEnabled);
        Assert.True(S4Coverage.Exact(S4Inventory.Roles, await CatalogInventory()));
    }

    private async Task SweepWithdraw(SourceApiState state, SourceServicePurpose purpose)
    {
        using var client = state.Host.Client(purpose);
        var request = await SourceApiPreview(state, purpose);
        var permit = purpose switch
        {
            SourceServicePurpose.Incident => state.IncidentPermit,
            SourceServicePurpose.Candidate => state.CandidatePermit,
            SourceServicePurpose.Source => state.SourcePermit,
            _ => throw new InvalidOperationException()
        };
        using var stale = await SourcePost(client, "withdraw",
            new SourceWithdrawCommand(permit, request with { ExpectedEpoch = request.ExpectedEpoch + 1 }, true));
        Assert.True(stale.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.Forbidden);
        var command = new SourceWithdrawCommand(permit, request, true);
        using var committed = await SourcePost(client, "withdraw", command);
        Assert.Equal(HttpStatusCode.OK, committed.StatusCode);
        Assert.True(committed.Headers.CacheControl?.NoStore);
        using var retry = await SourcePost(client, "withdraw", command);
        Assert.Equal(purpose == SourceServicePurpose.Incident ? HttpStatusCode.OK : HttpStatusCode.Forbidden, retry.StatusCode);
        await using var db = Owner();
        var key = SourceStorageCodec.Key(request.Root);
        Assert.True(await db.Set<SourceGuardRow>().AnyAsync(x => x.Key == key && x.Withdrawn &&
            x.Epoch == request.ExpectedEpoch + 1));
        Assert.True(await db.Set<SourceManifestRow>().AnyAsync(x => x.OperationId == request.OperationId &&
            x.RootKey == SourceStorageCodec.Key(request.Root)));
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SwbCombined()
    {
        using var census = new FenceCensus();
        await using var state = await SweepSetup(census);
        var build = GetType().Assembly;
        var revision = build.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
        var run = new S4Coverage(Guid.ParseExact(id, "N"), $"{revision}/{build.ManifestModule.ModuleVersionId:N}");
        var results = new List<S4Coverage.Evidence>();
        // One shared transaction history. Issue evidence only after the whole scenario passes.
        var scenario = new Lazy<Task>(() => ExerciseSweep(state));
        async Task Cover(SourceDepPath path, string surface, string producer, SourcePathAction mask, params string[] entries)
        {
            foreach (var entry in entries)
            foreach (var action in Enum.GetValues<SourcePathAction>().Where(a => mask.HasFlag(a)))
            {
                var variant = new S4Inventory.Variant(path, action, surface, entry, SourcePathDisposition.Guarded, producer);
                results.Add(await run.Observe(variant, producer, nameof(SwbCombined), async () =>
                {
                    await scenario.Value;
                    return SourcePathDisposition.Guarded;
                }));
            }
        }
        const string pg = "store.postgres";
        const SourcePathAction read = SourcePathAction.Read, receipt = SourcePathAction.Receipt,
            write = SourcePathAction.Write, prepare = SourcePathAction.Prepare, retry = write | SourcePathAction.Replay;
        await Cover(SourceDepPath.BusinessReads, pg, "business-read", read | receipt, "direct.review-context");
        await Cover(SourceDepPath.BusinessReads, pg, "business-read", read, "direct.completer-context");
        await Cover(SourceDepPath.Completion, pg, "completion", retry | receipt, "direct.completion");
        await Cover(SourceDepPath.Decision, pg, "decision", retry | receipt, "direct.approve", "direct.reject",
            "direct.suspend", "direct.reopen-suspended", "direct.reopen-rejected");
        await Cover(SourceDepPath.LifecycleReads, pg, "lifecycle-read", read | receipt, "direct.lifecycle");
        await Cover(SourceDepPath.LifecycleReads, pg, "lifecycle-read", read, "direct.confirmation");
        await Cover(SourceDepPath.LifecycleWrites, pg, "step-consumption", retry | receipt,
            "direct.validate-mfa", "direct.independent-review", "direct.activate");
        await Cover(SourceDepPath.CandidateBroker, "host.fixture", "challenge", prepare, "private.challenge");
        await Cover(SourceDepPath.CandidateBroker, "host.fixture", "claimed-callback", SourcePathAction.Callback, "private.generated-mfa");
        await Cover(SourceDepPath.CandidateBroker, pg, "candidate-proof", write, "private.reserve", "private.cancel",
            "private.consent", "private.claim", "private.root", "private.step");
        await Cover(SourceDepPath.SecuritySessions, pg, "session", prepare | SourcePathAction.Restore, "private.operator", "private.candidate");
        await Cover(SourceDepPath.SecuritySessions, pg, "session", prepare, "private.revoke-operator", "private.revoke-candidate");
        await Cover(SourceDepPath.SourceAdmission, "host.source", "source-service", retry, "hosted.admit", "hosted.withdraw");
        foreach (var client in new[] { "operator", "candidate", "source", "incident" })
            await Cover(SourceDepPath.SourceAdmission, "client." + client, "source-credential", retry, "private." + client);
        Assert.Equal(59, results.Count);
        Assert.True(run.VerifyGuarded(results));
        Assert.False(run.VerifyGuarded(results.Skip(1)));
        Assert.False(new S4Coverage(Guid.NewGuid(), "other").VerifyGuarded(results));
        await VerifyFences(state, census, run, results);
    }

    private async Task ExerciseSweep(SourceApiState state)
    {
        using var op = state.Host.Client(SourceServicePurpose.Operator);
        var admit = new SourceAcquireCommand(state.RequestId);
        using var replay = await SourcePost(op, "admit", admit);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.True(replay.Headers.CacheControl?.NoStore);
        var body = await replay.Content.ReadAsStringAsync();
        Assert.True(body.Contains("\"Replayed\":true") && !body.Contains("generated-person") &&
            !body.Contains("Ciphertext") && !body.Contains("Digest"));
        await SweepWithdraw(state, SourceServicePurpose.Candidate);
        using var denied = await SourcePost(op, "admit", admit);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        var steps = new List<(CandidateChallengeRequest, CandidateChallengeBinding)>();
        foreach (var action in new[] { ReviewerLifecycleAction.ValidateMfa, ReviewerLifecycleAction.Review, ReviewerLifecycleAction.Activate })
        {
            var (q, b) = await PrepareFlowStep(action, steps.Count + 1);
            Assert.Null(await Sessions().ValidateAsync(q.Operator, q.OperatorHandle));
            Assert.Null(await CandidateSessions().ValidateAsync(q.Candidate, q.CandidateHandle));
            var spare = ChangeChallenge(ChangeChallenge(q, "operationId", Guid.NewGuid().ToString()),
                "mfaAttestationRef", PostgresReviewStore.BrokerHandle());
            var reserved = Assert.IsType<CandidateChallengeBinding>(await Challenges().BindAsync(spare));
            Assert.Null(await Reservations().ReserveAsync(spare, reserved));
            Assert.Null(await CancelReservation(spare, reserved));
            Assert.NotNull(await Consent(spare, reserved));
            var result = await Consumer().ConsumeAsync(q, b);
            Assert.NotNull(result.Receipt);
            Assert.True((await Consumer().ConsumeAsync(q, b)).Replayed);
            Assert.NotNull((await SlrRead($"operations/{q.Command.OperationId:D}", session: q.OperatorHandle, caller: q.Operator)).Receipt);
            steps.Add((q, b));
        }
        var caller = V2Caller();
        var actor = DecisionCaller();
        var request = await V2Request();
        var context = V2Route("/review-context", "GET");
        var known = V2Route("/completions/" + request.CompletionId + "/context", "GET");
        var receipt = V2Route("/operations/" + request.OperationId, "GET");
        var reader = ManagedProbe();
        Assert.Null((await reader.ReadAsync(context, caller)).Error);
        var saved = await BoundCompletions().CompleteAsync(request, caller);
        Assert.NotNull(saved.Receipt);
        Assert.True((await BoundCompletions().CompleteAsync(request, caller)).Replayed);
        Assert.Equal(saved.Receipt, (await BoundCompletions().ReceiptAsync(receipt, caller)).Receipt);
        Assert.Null((await reader.ReadAsync(receipt, caller)).Error);
        Assert.Null((await reader.ReadAsync(known, actor)).Error);
        var commands = new List<ReviewV2DecisionCommand>();
        var unrelated = await DecisionProtectedSnapshot();
        foreach (var edge in new[] { VerificationCommand.Approve, VerificationCommand.Suspend, VerificationCommand.Reopen,
                     VerificationCommand.Reject, VerificationCommand.Reopen })
        {
            var cmd = await DecisionRequest(edge == VerificationCommand.Approve ? request.CompletionId : null, edge);
            var result = await BoundDecisions().DecideAsync(cmd, actor);
            Assert.NotNull(result.Receipt);
            Assert.True((await BoundDecisions().DecideAsync(cmd, actor)).Replayed);
            Assert.Equal(result.Receipt, (await BoundDecisions().ReceiptAsync(V2Route("/operations/" + cmd.OperationId, "GET"), actor)).Receipt);
            commands.Add(cmd);
        }
        Assert.True(unrelated == await DecisionProtectedSnapshot());
        var before = await BusinessSnapshot();
        var history = await SweepHistory();
        var calls = 0;
        var interrupted = ManagedProbe(async _ => { calls++; await SweepWithdraw(state, SourceServicePurpose.Incident); });
        Assert.Null((await reader.ReadAsync(context, caller)).Error);
        Assert.NotNull((await interrupted.ReadAsync(context, caller)).Error);
        Assert.Equal(1, calls);
        Assert.NotNull((await reader.ReadAsync(context, caller)).Error);
        Assert.NotNull((await reader.ReadAsync(known, actor)).Error);
        Assert.NotNull((await reader.ReadAsync(receipt, caller)).Error);
        Assert.Null((await BoundCompletions().CompleteAsync(request, caller)).Receipt);
        Assert.Null((await BoundCompletions().CompleteAsync(await V2Request(), caller)).Receipt);
        Assert.Null((await BoundCompletions().ReceiptAsync(receipt, caller)).Receipt);
        Assert.Null((await BoundDecisions().DecideAsync(commands[0], actor)).Receipt);
        Assert.Null((await BoundDecisions().ReceiptAsync(V2Route("/operations/" + commands[0].OperationId, "GET"), actor)).Receipt);
        Assert.True((await BoundDecisions().DecideAsync(commands[1], actor)).Replayed);
        await SweepWithdraw(state, SourceServicePurpose.Source);
        Assert.NotNull((await reader.ReadAsync(context, actor)).Error);
        Assert.Null((await BoundDecisions().DecideAsync(await DecisionRequest(null, VerificationCommand.Reject), actor)).Receipt);
        foreach (var cmd in commands)
        {
            Assert.Null((await BoundDecisions().DecideAsync(cmd, actor)).Receipt);
            Assert.Null((await BoundDecisions().ReceiptAsync(V2Route("/operations/" + cmd.OperationId, "GET"), actor)).Receipt);
        }
        foreach (var (q, b) in steps)
        {
            SlrClosed(await SlrRead($"operations/{q.Command.OperationId:D}", session: q.OperatorHandle, caller: q.Operator));
            Assert.Null((await Consumer().ConsumeAsync(q, b)).Receipt);
            await SweepSessionLoss(q);
        }
        Assert.True(before == await BusinessSnapshot());
        Assert.True(history == await SweepHistory());
        await SweepEffects(3);
        await using var db = Owner();
        Assert.Equal(10, await db.Set<ReviewOperationRow>().CountAsync());
        Assert.Equal(10, await db.Set<ReviewAuditRow>().CountAsync());
        Assert.Equal(1, await db.Set<ReviewV2CompletionReceiptRow>().CountAsync());
        Assert.Equal(4, await db.Set<ReviewV2LifecycleReceiptRow>().CountAsync());
        Assert.Equal(5, await db.Set<ReviewV2DecisionReceiptRow>().CountAsync());
    }

    private async Task<string> SweepHistory()
    {
        await using var db = Owner();
        return H(JsonSerializer.Serialize(new
        {
            operations = await db.Set<ReviewOperationRow>().OrderBy(x => x.OperationId).ToArrayAsync(),
            audit = await db.Set<ReviewAuditRow>().OrderBy(x => x.OperationId).ToArrayAsync(),
            completions = await db.Set<ReviewV2CompletionReceiptRow>().OrderBy(x => x.OperationId).ToArrayAsync(),
            decisions = await db.Set<ReviewV2DecisionReceiptRow>().OrderBy(x => x.OperationId).ToArrayAsync(),
            transitions = await db.Set<ReviewV2LifecycleReceiptRow>().OrderBy(x => x.OperationId).ToArrayAsync()
        }));
    }

    private async Task SweepSessionLoss(CandidateChallengeRequest q)
    {
        Assert.NotNull(await Sessions().ValidateAsync(q.Operator, q.OperatorHandle));
        Assert.NotNull(await CandidateSessions().ValidateAsync(q.Candidate, q.CandidateHandle));
        Assert.Null((await IssuerStore().IssueAsync(q.Operator)).Handle);
        Assert.Null((await CandidateSessions().IssueAsync(q.Candidate)).Handle);
        Assert.Null(await Sessions().RevokeAsync(q.Operator, q.OperatorHandle, default));
        Assert.Null(await CandidateSessions().RevokeAsync(q.Candidate, q.CandidateHandle, default));
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SwbUnfinishedChallenges()
    {
        await using var state = await SweepSetup();
        var (ready, binding) = await PrepareFlowStep(ReviewerLifecycleAction.ValidateMfa, 1);
        var pending = new List<(CandidateChallengeRequest, CandidateChallengeBinding, GeneratedCandidateCallback)>();
        for (var stage = 0; stage <= 4; stage++)
        {
            var q = ChangeChallenge(ChangeChallenge(ready, "operationId", Guid.NewGuid().ToString()),
                "mfaAttestationRef", PostgresReviewStore.BrokerHandle());
            var b = Assert.IsType<CandidateChallengeBinding>(await Challenges().BindAsync(q));
            if (stage >= 1) Assert.Null(await Reservations().ReserveAsync(q, b));
            if (stage >= 2) Assert.Null(await Consent(q, b));
            if (stage >= 3) Assert.Null(await Claim(q, b));
            clock.Set(CbiNow().AddSeconds(2));
            var facts = new GeneratedCandidateCallback(b, CbiAuthentication() with { ProviderSessionDigest = q.Candidate.ProviderSessionDigest });
            if (stage >= 3) Assert.True(await CallbackReader().EligibleAsync(q, facts));
            if (stage >= 4) Assert.Null(await RootWriter().ConsumeAsync(q, facts));
            pending.Add((q, b, facts));
        }
        var before = await ChallengeSnapshot();
        await SweepWithdraw(state, SourceServicePurpose.Source);
        SlrClosed(await SlrRead(ContextPath, session: ready.OperatorHandle, caller: ready.Operator));
        SlrClosed(await SlrRead(ConfirmPath, session: ready.OperatorHandle, caller: ready.Operator));
        for (var stage = 0; stage < pending.Count; stage++)
        {
            var (q, b, facts) = pending[stage];
            Assert.Null(await Challenges().BindAsync(q));
            switch (stage)
            {
                case 0: Assert.NotNull(await Reservations().ReserveAsync(q, b)); break;
                case 1: Assert.NotNull(await Consent(q, b)); break;
                case 2: Assert.NotNull(await Claim(q, b)); break;
                case 3:
                    Assert.False(await CallbackReader().EligibleAsync(q, facts));
                    Assert.NotNull(await RootWriter().ConsumeAsync(q, facts));
                    break;
                case 4: Assert.NotNull(await StepWriter().DeriveAsync(q, b)); break;
            }
        }
        Assert.False(await StoredSteps().EligibleAsync(ready, binding));
        Assert.Null((await Consumer().ConsumeAsync(ready, binding)).Receipt);
        Assert.True(before == await ChallengeSnapshot());
        Assert.Null(await CancelReservation(pending[1].Item1, pending[1].Item2));
        await SweepSessionLoss(ready);
        await LbiCounts(1, 1);
        await SweepEffects(1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SwbCompleterWithdrawnBeforeApproval()
    {
        await using var state = await SweepSetup();
        var request = await V2Request();
        Assert.True((await BoundCompletions().CompleteAsync(request, V2Caller())).Succeeded);
        var actor = DecisionCaller();
        var command = await DecisionRequest(request.CompletionId);
        var context = V2Route("/completions/" + request.CompletionId + "/context", "GET");
        Assert.Null((await ManagedProbe().ReadAsync(context, actor)).Error);
        await SweepWithdraw(state, SourceServicePurpose.Incident);
        Assert.NotNull((await ManagedProbe().ReadAsync(context, actor)).Error);
        Assert.Equal(ReviewPersistenceError.Denied, (await BoundDecisions().DecideAsync(command, actor)).Error);
        Assert.Null((await ManagedProbe().ReadAsync(V2Route("/review-context", "GET"), actor)).Error);
        await using var db = Owner();
        Assert.Equal(2, await db.Set<ReviewOperationRow>().CountAsync());
        Assert.Equal(2, await db.Set<ReviewAuditRow>().CountAsync());
        Assert.False(await db.Set<ReviewV2DecisionReceiptRow>().AnyAsync());
        Assert.True(baseline == await BusinessSnapshot());
        await SweepEffects(1);
    }

    [ReviewPersistenceDatabaseFact] public Task SwbWithdrawalFirst() => SweepOrder(true);
    [ReviewPersistenceDatabaseFact] public Task SwbCompletionFirst() => SweepOrder(false);

    private async Task SweepOrder(bool withdrawalFirst)
    {
        await using var state = await SweepSetup();
        var preview = await SourceApiPreview(state, SourceServicePurpose.Incident);
        using var client = state.Host.Client(SourceServicePurpose.Incident);
        var request = await V2Request();
        var caller = V2Caller();
        var key = ConsentLock(sweepAdmissions[completer.Actor]);
        await using var blocker = await Hold(withdrawalFirst
            ? $"SELECT pg_advisory_xact_lock(hashtextextended('{key}',0))"
            : "SELECT * FROM \"ReviewInputs\" FOR UPDATE");
        Task<HttpResponseMessage> Withdraw() => SourcePost(client, "withdraw", new SourceWithdrawCommand(state.IncidentPermit, preview, true));
        var withdrawal = withdrawalFirst ? Withdraw() : null;
        if (withdrawalFirst) await SourceWait(SourceStorageRole.Withdrawal);
        var completion = BoundCompletions().CompleteAsync(request, caller);
        await WaitForLock(ReviewStorageRole.ManagedCompletion);
        if (!withdrawalFirst)
        {
            withdrawal = Withdraw();
            await SourceWait(SourceStorageRole.Withdrawal);
        }
        await End(blocker);
        using var response = await withdrawal!;
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        if (withdrawalFirst) Assert.Equal(ReviewPersistenceError.Denied, (await completion).Error);
        else Assert.True((await completion).Succeeded);
        Assert.Null((await BoundCompletions().CompleteAsync(request, caller)).Receipt);
        await using var db = Owner();
        Assert.Equal(withdrawalFirst ? 1 : 2, await db.Set<ReviewOperationRow>().CountAsync());
        Assert.Equal(withdrawalFirst ? 1 : 2, await db.Set<ReviewAuditRow>().CountAsync());
        Assert.True(baseline == await BusinessSnapshot());
        await SweepEffects(1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SwbExpiryDuringWait()
    {
        await using var state = await SweepSetup();
        var key = ConsentLock(sweepAdmissions[completer.Actor]);
        await using var blocker = await Hold($"SELECT pg_advisory_xact_lock(hashtextextended('{key}',0))");
        var work = BoundCompletions().CompleteAsync(await V2Request(), V2Caller());
        await WaitForLock(ReviewStorageRole.ManagedCompletion);
        clock.Set(clock.GetUtcNow().AddSeconds(181));
        await End(blocker);
        Assert.Equal(ReviewPersistenceError.Denied, (await work).Error);
        await LbiCounts(1, 1);
        await SweepEffects(0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SwbMissingGuard()
    {
        await using var state = await SweepSetup();
        var reader = ManagedProbe();
        var route = V2Route("/review-context", "GET");
        var caller = V2Caller();
        Assert.Null((await reader.ReadAsync(route, caller)).Error);
        // Hide just this dependency from non-owner adapters. Preserve the append-only history.
        await using var db = Owner();
        var key = SourceStorageCodec.Key(SweepConsent);
        Assert.True(await db.Set<SourceGuardRow>().AnyAsync(x => x.Key == key));
        await Sql($"""
            CREATE POLICY missing_guard ON "SourceGuards" USING ("Key" <> '{key.Replace("'", "''")}');
            ALTER TABLE "SourceGuards" ENABLE ROW LEVEL SECURITY;
            """);
        Assert.NotNull((await reader.ReadAsync(route, caller)).Error);
        Assert.Null((await BoundCompletions().CompleteAsync(await V2Request(), caller)).Receipt);
        await LbiCounts(1, 1);
        await SweepEffects(0);
    }
}
