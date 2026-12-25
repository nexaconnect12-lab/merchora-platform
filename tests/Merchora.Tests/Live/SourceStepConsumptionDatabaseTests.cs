using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Application.Sources;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;
using static Merchora.Tests.OfflineReviewEligibilityTests;

namespace Merchora.Tests.Live;

public sealed partial class ReviewPersistenceDatabaseTests
{
    private const ReviewStorageRole ConsumerRole = ReviewStorageRole.StepConsumer;

    private SourceCandidateStepConsumer Consumer(ReviewV2PrivateCodec? key = null)
    {
        var p = ReviewV2Profile.For(ReviewV2Purpose.SecurityManagement);
        return new(sources[ConsumerRole], G(1), new(Issuer, PublicIssuer, p.Audience, p.Client),
            clock, sourceCodec, challengeKey, key ?? proofCipher);
    }

    private async Task<(CandidateChallengeRequest Request, CandidateChallengeBinding Binding, SourceAdmissionProposal[] Plans)>
        ConsumptionSetup(ReviewerLifecycleAction action = ReviewerLifecycleAction.ValidateMfa)
    {
        var (q, facts, plans) = await CallbackSetup(action, true, true, true, true);
        Assert.Null(await RootWriter().ConsumeAsync(q, facts));
        Assert.Null(await StepWriter().DeriveAsync(q, facts.Binding));
        return (q, facts.Binding, plans);
    }

    private async Task ConsumptionOrder(bool withdrawalFirst, int participant,
        ReviewerLifecycleAction action = ReviewerLifecycleAction.ValidateMfa)
    {
        var (q, b, plans) = await ConsumptionSetup(action);
        var plan = plans[participant];
        var withdraw = await PrepareManagedWithdrawal(plan);
        Task<ReviewPersistenceResult> Run() => Consumer().ConsumeAsync(q, b);
        await using var blocker = await Hold(withdrawalFirst ?
            $"SELECT pg_advisory_xact_lock(hashtextextended('{ConsentLock(plan)}',0))" : "SELECT * FROM \"ReviewV2Sessions\" FOR UPDATE");
        Task<SourceStoreResult> withdrawal;
        Task<ReviewPersistenceResult> operation;
        if (withdrawalFirst)
        {
            withdrawal = withdraw();
            await SourceWait(SourceStorageRole.Withdrawal);
            operation = Run();
            await WaitForLock(ConsumerRole);
        }
        else
        {
            operation = Run();
            await WaitForLock(ConsumerRole);
            withdrawal = withdraw();
            await SourceWait(SourceStorageRole.Withdrawal);
        }
        await End(blocker);
        Assert.Null((await withdrawal).Error);
        var result = await operation;
        Assert.Equal(withdrawalFirst ? ReviewPersistenceError.Denied : (ReviewPersistenceError?)null, result.Error);
        Assert.Equal(!withdrawalFirst, result.Succeeded);
        Assert.False((await Run()).Succeeded);
        var history = action == ReviewerLifecycleAction.ValidateMfa ? 1 : action == ReviewerLifecycleAction.Review ? 2 : 3;
        await ConsentEffects(1, 1, 1, history + (withdrawalFirst ? 0 : 1), withdrawalFirst ? 1 : 0, withdrawalFirst ? 1 : 0);
    }

    [ReviewPersistenceDatabaseFact] public Task SpcOperatorWithdrawalFirst() => ConsumptionOrder(true, 0);
    [ReviewPersistenceDatabaseFact] public Task SpcConsumeBeforeOperatorWithdrawal() => ConsumptionOrder(false, 0);
    [ReviewPersistenceDatabaseFact] public Task SpcCandidateWithdrawalFirst() => ConsumptionOrder(true, 1);
    [ReviewPersistenceDatabaseFact] public Task SpcConsumeBeforeCandidateWithdrawal() => ConsumptionOrder(false, 1);
    [ReviewPersistenceDatabaseFact] public Task SpcProposerWithdrawalFirst() => ConsumptionOrder(true, 0, ReviewerLifecycleAction.Review);
    [ReviewPersistenceDatabaseFact] public Task SpcConsumeBeforeProposerWithdrawal() => ConsumptionOrder(false, 0, ReviewerLifecycleAction.Review);
    [ReviewPersistenceDatabaseFact] public Task SpcReviewerWithdrawalFirst() => ConsumptionOrder(true, 2, ReviewerLifecycleAction.Activate);
    [ReviewPersistenceDatabaseFact] public Task SpcConsumeBeforeReviewerWithdrawal() => ConsumptionOrder(false, 2, ReviewerLifecycleAction.Activate);

    private async Task ConsumptionReplay(ReviewerLifecycleAction action, int history)
    {
        var (q, b, _) = await ConsumptionSetup(action);
        var results = await Task.WhenAll(Consumer().ConsumeAsync(q, b), Consumer().ConsumeAsync(q, b));
        Assert.All(results, x => Assert.Null(x.Error));
        Assert.Single(results, x => x.Replayed);
        var receipt = Assert.IsType<ReviewPersistenceReceipt>(results[0].Receipt);
        Assert.Equal(receipt, results[1].Receipt);
        Assert.Equal(q.Command.OperationId, receipt.OperationId);
        Assert.Equal(q.Command.ExpectedRevision + 1, receipt.Revision);
        Assert.False(await StoredSteps().EligibleAsync(q, b));
        await using var db = Owner();
        var saved = await db.Set<ReviewV2LifecycleReceiptRow>().SingleAsync(x => x.OperationId == receipt.OperationId);
        var used = await db.Set<ReviewV2ConsumptionRow>().SingleAsync(x => x.OperationId == receipt.OperationId);
        var fact = ReviewSnapshotCodec.Read<ReviewV2Consumption>(used.Payload);
        var step = await db.Set<ReviewV2ProofStepRow>().SingleAsync(x => x.ReferenceDigest == used.ReferenceDigest);
        Assert.True(saved.EventId == receipt.EventId && saved.Revision == receipt.Revision &&
            saved.CommandDigest == fact.CommandDigest && saved.SessionDigest == fact.SessionDigest &&
            fact.Action == action && fact.ProvenanceId == step.RootId && fact.TransactionId != Guid.Empty &&
            fact.ReferenceDigest == ReviewV2LifecycleFacts.ReferenceDigest(q.Command.MfaAttestation!.Value));
        var current = await db.Set<ReviewEnrollmentRow>().SingleAsync(x => x.Id == candidate.Id);
        var authority = await db.Set<ReviewAuthorityRow>().SingleAsync(x => x.EnrollmentId == candidate.Id);
        Assert.Equal(receipt.Revision, current.Revision);
        Assert.Equal(current.Revision, authority.LifecycleRevision);
        Assert.Equal(action == ReviewerLifecycleAction.Activate, authority.Active);
        clock.Set(step.ValidUntil);
        var retry = await Consumer().ConsumeAsync(q, b);
        Assert.True(retry.Replayed);
        Assert.Equal(receipt, retry.Receipt);
        await ConsentEffects(1, 1, history: history + 1);
    }

    [ReviewPersistenceDatabaseFact] public Task SpcValidateReplay() => ConsumptionReplay(ReviewerLifecycleAction.ValidateMfa, 1);
    [ReviewPersistenceDatabaseFact] public Task SpcReviewReplay() => ConsumptionReplay(ReviewerLifecycleAction.Review, 2);
    [ReviewPersistenceDatabaseFact] public Task SpcActivateReplay() => ConsumptionReplay(ReviewerLifecycleAction.Activate, 3);

    [ReviewPersistenceDatabaseFact]
    public async Task SpcExactReferenceAndSession()
    {
        var (q, b, _) = await ConsumptionSetup();
        var other = ChangeChallenge(q, "mfaAttestationRef", PostgresReviewStore.BrokerHandle());
        Assert.False((await Consumer().ConsumeAsync(other, b)).Succeeded);
        Assert.False((await Consumer(challengeKey).ConsumeAsync(q, b)).Succeeded);
        Assert.Null((await Consumer().ConsumeAsync(q, b)).Error);
        Assert.Equal(ReviewPersistenceError.OperationConflict, (await Consumer().ConsumeAsync(other, b)).Error);
        foreach (var invalid in new[] { q with { CandidateHandle = H("other") }, q with { OperatorHandle = H("other") },
            ChangeChallenge(q, "action", "Activate"), ChangeChallenge(q, "expectedRevision", "0"),
            ChangeChallenge(q, "authorityBindingDigest", H("other")), ChangeChallenge(q, "operationId", G(9901).ToString()) })
            Assert.Null((await Consumer().ConsumeAsync(invalid, b)).Receipt);
        await ConsentEffects(1, 1, history: 2);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SpcMissingAndCancelled()
    {
        var (q, facts, _) = await CallbackSetup(ReviewerLifecycleAction.ValidateMfa, true, true, true, true);
        Assert.Null(await RootWriter().ConsumeAsync(q, facts));
        Assert.False((await Consumer().ConsumeAsync(q, facts.Binding)).Succeeded);
        Assert.Null(await StepWriter().DeriveAsync(q, facts.Binding));
        Assert.Null(await CancelReservation(q, facts.Binding));
        Assert.False((await Consumer().ConsumeAsync(q, facts.Binding)).Succeeded);
        await ConsentEffects(1, 1, extraRoots: 1, extraSteps: 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SpcExpiredStep()
    {
        var (q, b, _) = await ConsumptionSetup();
        clock.Set(CbiNow().AddSeconds(120));
        Assert.Null((await Consumer().ConsumeAsync(q, b)).Receipt);
        await ConsentEffects(1, 1, extraRoots: 1, extraSteps: 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SpcRevocationSuppressesReplay()
    {
        var (q, b, _) = await ConsumptionSetup();
        Assert.Null((await Consumer().ConsumeAsync(q, b)).Error);
        Assert.Null(await Sessions().RevokeAsync(q.Operator, q.OperatorHandle, default));
        Assert.Null((await Consumer().ConsumeAsync(q, b)).Receipt);
        await ConsentEffects(1, 1, history: 2);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SpcRollbackAndRetry()
    {
        var (q, b, _) = await ConsumptionSetup();
        var before = await ChallengeSnapshot();
        foreach (var table in new[] { "ReviewOperations", "ReviewAudit", "ReviewV2LifecycleReceipts", "ReviewV2Consumptions" })
        {
            var trigger = table == "ReviewV2Consumptions"
                ? $"CONSTRAINT TRIGGER fail_spc AFTER INSERT ON \"{table}\" DEFERRABLE INITIALLY DEFERRED"
                : $"TRIGGER fail_spc AFTER INSERT ON \"{table}\"";
            await Sql($"CREATE FUNCTION fail_spc() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'fixture'; END $$; REVOKE ALL ON FUNCTION fail_spc() FROM PUBLIC; CREATE {trigger} FOR EACH ROW EXECUTE FUNCTION fail_spc()");
            Assert.Equal(ReviewPersistenceError.Unavailable, (await Consumer().ConsumeAsync(q, b)).Error);
            Assert.Equal(before, await ChallengeSnapshot());
            Assert.True(await StoredSteps().EligibleAsync(q, b));
            await ConsentEffects(1, 1, extraRoots: 1, extraSteps: 1);
            await Sql($"DROP TRIGGER fail_spc ON \"{table}\"; DROP FUNCTION fail_spc()");
        }
        Assert.Null((await Consumer().ConsumeAsync(q, b)).Error);
        await ConsentEffects(1, 1, history: 2);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SpcExpiryDuringConsumptionInsertRollsBack()
    {
        var (q, b, _) = await ConsumptionSetup();
        var before = await ChallengeSnapshot();
        await using var blocker = await Hold("LOCK TABLE \"ReviewV2Consumptions\" IN SHARE MODE");
        var pending = Consumer().ConsumeAsync(q, b);
        await WaitForLock(ConsumerRole);
        clock.Set(CbiNow().AddSeconds(120));
        await End(blocker);
        Assert.Equal(ReviewPersistenceError.Denied, (await pending).Error);
        Assert.Equal(before, await ChallengeSnapshot());
        await ConsentEffects(1, 1, extraRoots: 1, extraSteps: 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SpcCandidateSessionReplayIsolation()
    {
        var (q, b, _) = await ConsumptionSetup();
        Assert.Null((await Consumer().ConsumeAsync(q, b)).Error);
        var changed = q with { Candidate = q.Candidate with { ProviderSessionDigest = H("foreign") } };
        Assert.Null((await Consumer().ConsumeAsync(changed, b)).Receipt);
        Assert.Null(await CandidateSessions().RevokeAsync(q.Candidate, q.CandidateHandle, default));
        Assert.Null((await Consumer().ConsumeAsync(q, b)).Receipt);
        await ConsentEffects(1, 1, history: 2);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SpcLeastPrivilege()
    {
        var (q, b, _) = await ConsumptionSetup();
        await using var connection = new NpgsqlConnection(sources[ConsumerRole]);
        await connection.OpenAsync();
        foreach (var sql in new[] { "SELECT * FROM \"ReviewV2SessionSecrets\"", "DELETE FROM \"ReviewV2Consumptions\"",
            "UPDATE \"ReviewV2ProofSteps\" SET \"Withdrawn\"=true", "INSERT INTO \"ReviewV2ProofRoots\" DEFAULT VALUES",
            "INSERT INTO \"ReviewV2DenialEffects\" DEFAULT VALUES", "UPDATE \"ReviewV2Sessions\" SET \"Revoked\"=true",
            "UPDATE \"SourceManagedScopes\" SET \"Enabled\"=true" })
        {
            await using var cmd = new NpgsqlCommand(sql, connection);
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await Assert.ThrowsAsync<PostgresException>(() => cmd.ExecuteNonQueryAsync())).SqlState);
        }
        await Sql($"GRANT SELECT ON \"ReviewV2SessionSecrets\" TO \"review_stepconsumer_{id}\"");
        Assert.Equal(ReviewPersistenceError.Unavailable, (await Consumer().ConsumeAsync(q, b)).Error);
        await ConsentEffects(1, 1, extraRoots: 1, extraSteps: 1);
    }
}
