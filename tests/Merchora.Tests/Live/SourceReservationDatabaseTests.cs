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
    private const ReviewStorageRole ReserveRole = ReviewStorageRole.ChallengeReserve;
    private const ReviewStorageRole CancelRole = ReviewStorageRole.ChallengeCancel;

    private SourceChallengeReservations Reservations(ReviewV2PrivateCodec? key = null)
    {
        var p = ReviewV2Profile.For(ReviewV2Purpose.SecurityManagement);
        return new(sources[ReserveRole], sources[CancelRole], G(1), new(Issuer, PublicIssuer, p.Audience, p.Client),
            clock, sourceCodec, key ?? challengeKey);
    }

    private Task<ReviewPersistenceError?> CancelReservation(CandidateChallengeRequest q, CandidateChallengeBinding b) =>
        Reservations().CancelAsync(q.Command.OperationId, b, q.Candidate, q.CandidateHandle);

    private async Task<(CandidateChallengeRequest Request, CandidateChallengeBinding Binding)> ReservationSetup()
    {
        var (q, _, _, _) = await ChallengeSetup(reservations: true);
        return (q, Assert.IsType<CandidateChallengeBinding>(await Challenges().BindAsync(q)));
    }

    private async Task ReservationEffects(int count, int cancelled = 0, int withdrawals = 0)
    {
        await using var db = Owner();
        var rows = await db.Set<ReviewV2ChallengeRow>().ToArrayAsync();
        Assert.Equal(count, rows.Length);
        Assert.Equal(cancelled, rows.Count(x => x.Withdrawn));
        Assert.All(rows, x => Assert.Equal(0, x.Attempts));
        Assert.Equal(5, await db.Set<ReviewV2SessionRow>().CountAsync());
        Assert.Equal(3, await db.Set<ReviewV2SessionSecretRow>().CountAsync());
        Assert.Empty(await db.Set<ReviewV2ProofRootRow>().ToArrayAsync());
        Assert.Single(await db.Set<ReviewV2ProofStepRow>().ToArrayAsync());
        Assert.False((await Cutover().InspectAsync(G(1))).ManagedEnabled);
        await LbiCounts(1, 1);
        await SourceCounts(3, withdrawals);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task ScrConcurrentExactRetryAndMonotonicCancellation()
    {
        var (q, b) = await ReservationSetup();
        var results = await Task.WhenAll(Reservations().ReserveAsync(q, b), Reservations().ReserveAsync(q, b));
        Assert.All(results, x => Assert.Null(x));
        Assert.True(await Challenges().EligibleAsync(q, b));
        await ReservationEffects(1);
        var before = await ChallengeSnapshot();
        Assert.Null(await Reservations().ReserveAsync(q, b));
        Assert.Equal(before, await ChallengeSnapshot());
        var denied = await Task.WhenAll(CancelReservation(q, b), CancelReservation(q, b));
        Assert.All(denied, x => Assert.Null(x));
        Assert.False(await Challenges().EligibleAsync(q, b));
        Assert.Null(await Challenges().BindAsync(q));
        Assert.NotNull(await Reservations().ReserveAsync(q, b));
        await ReservationEffects(1, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task ScrCompetingBindingsCannotAdoptOperation()
    {
        var (q, b) = await ReservationSetup();
        var other = Assert.IsType<CandidateChallengeBinding>(await Challenges().BindAsync(q));
        var results = await Task.WhenAll(Reservations().ReserveAsync(q, b), Reservations().ReserveAsync(q, other));
        Assert.Single(results, x => x is null);
        Assert.Single(results, x => x == ReviewPersistenceError.OperationConflict);
        Assert.NotNull(await CancelReservation(q, results[0] is null ? other : b));
        await ReservationEffects(1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task ScrChangedCommandSessionOrKeyCannotReserve()
    {
        var (q, b) = await ReservationSetup();
        foreach (var wrong in new[] { ChangeChallenge(q, "operationId", G(9950).ToString()),
            ChangeChallenge(q, "mfaAttestationRef", PostgresReviewStore.BrokerHandle()),
            q with { OperatorHandle = H("foreign") }, q with { CandidateHandle = H("foreign") } })
            Assert.NotNull(await Reservations().ReserveAsync(wrong, b));
        Assert.NotNull(await Reservations(proofCipher).ReserveAsync(q, b));
        Assert.NotNull(await CancelReservation(q, b));
        await ReservationEffects(0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task ScrCancellationOnlyTargetsOriginalCandidateAndChallenge()
    {
        var (q, b) = await ReservationSetup();
        var other = ChangeChallenge(q, "operationId", G(9951).ToString());
        var second = Assert.IsType<CandidateChallengeBinding>(await Challenges().BindAsync(other));
        Assert.Null(await Reservations().ReserveAsync(q, b));
        Assert.Null(await Reservations().ReserveAsync(other, second));
        foreach (var invalid in new[] { other, q with { CandidateHandle = q.OperatorHandle },
            q with { Candidate = q.Candidate with { Actor = proposer.Actor } },
            q with { Candidate = q.Candidate with { ProviderSessionDigest = H("foreign") } },
            q with { Candidate = q.Candidate with { Client = q.Operator.Client } } })
            Assert.NotNull(await CancelReservation(invalid, b));
        Assert.Null(await CancelReservation(q, b));
        Assert.True(await Challenges().EligibleAsync(other, second));
        Assert.Null(await CandidateSessions().ValidateAsync(q.Candidate, q.CandidateHandle));
        Assert.Null(await Sessions().ValidateAsync(q.Operator, q.OperatorHandle));
        await ReservationEffects(2, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task ScrExpiredAndRevokedCandidateCanOnlyDeny()
    {
        var (q, b) = await ReservationSetup();
        Assert.Null(await Reservations().ReserveAsync(q, b));
        Assert.Null(await CandidateSessions().RevokeAsync(q.Candidate, q.CandidateHandle));
        clock.Set(q.Candidate.ExpiresAt.AddMinutes(1));
        Assert.NotNull(await Reservations().ReserveAsync(q, b));
        Assert.Null(await CancelReservation(q, b));
        await ReservationEffects(1, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task ScrCancellationDoesNotResetRateLimit()
    {
        var (q, _) = await ReservationSetup();
        for (var n = 0; n < 6; n++)
        {
            var next = ChangeChallenge(q, "operationId", G(9960 + n).ToString());
            var b = Assert.IsType<CandidateChallengeBinding>(await Challenges().BindAsync(next));
            var result = await Reservations().ReserveAsync(next, b);
            if (n == 5) Assert.Equal(ReviewPersistenceError.Conflict, result);
            else
            {
                Assert.Null(result);
                Assert.Null(await CancelReservation(next, b));
            }
        }
        await ReservationEffects(5, 5);
    }

    private async Task ReservationOrder(bool withdrawalFirst, int participant, bool cancel = false,
        ReviewerLifecycleAction action = ReviewerLifecycleAction.ValidateMfa)
    {
        var (q, sponsor, target, reviewer) = await ChallengeSetup(action, true);
        var b = Assert.IsType<CandidateChallengeBinding>(await Challenges().BindAsync(q));
        if (cancel) Assert.Null(await Reservations().ReserveAsync(q, b));
        var plan = new[] { sponsor, target, reviewer }[participant];
        var withdraw = await PrepareManagedWithdrawal(plan);
        var role = cancel ? CancelRole : ReserveRole;
        Task<ReviewPersistenceError?> Run() => cancel ? CancelReservation(q, b) : Reservations().ReserveAsync(q, b);
        await using var blocker = await Hold(withdrawalFirst ?
            $"SELECT pg_advisory_xact_lock(hashtextextended('{ConsentLock(plan)}',0))" : "SELECT * FROM \"ReviewV2Sessions\" FOR UPDATE");
        Task<SourceStoreResult> withdrawal;
        Task<ReviewPersistenceError?> operation;
        if (withdrawalFirst)
        {
            withdrawal = withdraw();
            await SourceWait(SourceStorageRole.Withdrawal);
            operation = Run();
            await WaitForLock(role);
        }
        else
        {
            operation = Run();
            await WaitForLock(role);
            withdrawal = withdraw();
            await SourceWait(SourceStorageRole.Withdrawal);
        }
        await End(blocker);
        Assert.Null((await withdrawal).Error);
        Assert.Equal(withdrawalFirst && !cancel ? ReviewPersistenceError.Denied : (ReviewPersistenceError?)null, await operation);
        Assert.False(await Challenges().EligibleAsync(q, b));
        Assert.NotNull(await Reservations().ReserveAsync(q, b));
        if (action == ReviewerLifecycleAction.ValidateMfa)
            await ReservationEffects(withdrawalFirst && !cancel ? 0 : 1, cancel ? 1 : 0, 1);
        else
        {
            var history = action == ReviewerLifecycleAction.Review ? 2 : 3;
            await LbiCounts(history, history);
            await SourceCounts(3, 1);
            await using var db = Owner();
            Assert.Equal(history - 1 + (withdrawalFirst ? 0 : 1), await db.Set<ReviewV2ChallengeRow>().CountAsync());
        }
    }

    [ReviewPersistenceDatabaseFact] public Task ScrOperatorWithdrawalFirst() => ReservationOrder(true, 0);
    [ReviewPersistenceDatabaseFact] public Task ScrReserveBeforeOperatorWithdrawal() => ReservationOrder(false, 0);
    [ReviewPersistenceDatabaseFact] public Task ScrCandidateWithdrawalFirst() => ReservationOrder(true, 1);
    [ReviewPersistenceDatabaseFact] public Task ScrReserveBeforeCandidateWithdrawal() => ReservationOrder(false, 1);
    [ReviewPersistenceDatabaseFact] public Task ScrWithdrawalBeforeCancel() => ReservationOrder(true, 1, true);
    [ReviewPersistenceDatabaseFact] public Task ScrCancelBeforeWithdrawal() => ReservationOrder(false, 1, true);
    [ReviewPersistenceDatabaseFact] public Task ScrProposerDependency() => ReservationOrder(true, 0, action: ReviewerLifecycleAction.Review);
    [ReviewPersistenceDatabaseFact] public Task ScrIndependentReviewerDependency() => ReservationOrder(false, 2, action: ReviewerLifecycleAction.Activate);

    [ReviewPersistenceDatabaseFact]
    public async Task ScrCancellationBetweenEligibilitySnapshots()
    {
        var (q, b) = await ReservationSetup();
        Assert.Null(await Reservations().ReserveAsync(q, b));
        var reader = Challenges(async _ => Assert.Null(await CancelReservation(q, b)));
        Assert.False(await reader.EligibleAsync(q, b));
        await ReservationEffects(1, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task ScrSessionRevocationWhileWaitingDeniesReservation()
    {
        var (q, b) = await ReservationSetup();
        await using var blocker = await Hold("SELECT * FROM \"ReviewAuthorities\" FOR UPDATE");
        var reserve = Reservations().ReserveAsync(q, b);
        await WaitForLock(ReserveRole);
        Assert.Null(await CandidateSessions().RevokeAsync(q.Candidate, q.CandidateHandle));
        await End(blocker);
        Assert.Equal(ReviewPersistenceError.Denied, await reserve);
        await ReservationEffects(0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task ScrInterruptedReserveReleasesDependencies()
    {
        var (q, b) = await ReservationSetup();
        using var cancel = new CancellationTokenSource();
        await using var blocker = await Hold("SELECT * FROM \"ReviewV2Sessions\" FOR UPDATE");
        var reserve = Reservations().ReserveAsync(q, b, cancel.Token);
        await WaitForLock(ReserveRole);
        cancel.Cancel();
        Assert.Equal(ReviewPersistenceError.Unavailable, await reserve);
        await End(blocker);
        await ReservationEffects(0);
        Assert.Null(await Reservations().ReserveAsync(q, b));
        await ReservationEffects(1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task ScrRetiredCredentialsAndCiphertextPrivacy()
    {
        var (q, b) = await ReservationSetup();
        foreach (var connection in sources.Where(x => x.Key is not (ChallengeRole or IssueRole or SessionRole or CandidateIssue or CandidateLocal or ReserveRole or CancelRole))
            .Select(x => x.Value).Concat(privateSources.Values))
        {
            await using var old = new NpgsqlConnection(connection);
            await Assert.ThrowsAnyAsync<NpgsqlException>(() => old.OpenAsync());
        }
        Assert.Null(await Reservations().ReserveAsync(q, b));
        await using var db = Owner();
        var row = await db.Set<ReviewV2ChallengeRow>().SingleAsync();
        var encoded = System.Text.Json.JsonSerializer.Serialize(row);
        foreach (var secret in new[] { q.CandidateHandle, q.OperatorHandle, q.Candidate.ProviderSessionDigest,
            q.Operator.SessionDigest, q.Command.OperationId.ToString(), q.Command.MfaAttestation!.Value.Value })
            Assert.False(encoded.Contains(secret, StringComparison.Ordinal));
        Assert.NotNull(await Reservations(proofCipher).CancelAsync(q.Command.OperationId, b, q.Candidate, q.CandidateHandle));
        await ReservationEffects(1);
    }

    [ReviewPersistenceDatabaseFact] public Task ScrReserveBeforeProposerWithdrawal() => ReservationOrder(false, 0, action: ReviewerLifecycleAction.Review);
    [ReviewPersistenceDatabaseFact] public Task ScrIndependentReviewerWithdrawalFirst() => ReservationOrder(true, 2, action: ReviewerLifecycleAction.Activate);

    private async Task ReservationRollback(bool cancel, bool queuedWithdrawal = false)
    {
        var (q, _, target, _) = await ChallengeSetup(reservations: true);
        var b = Assert.IsType<CandidateChallengeBinding>(await Challenges().BindAsync(q));
        if (cancel) Assert.Null(await Reservations().ReserveAsync(q, b));
        var before = await ChallengeSnapshot();
        var verb = cancel ? "UPDATE" : "INSERT";
        await Sql($"CREATE FUNCTION fail_reservation() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'fixture'; END $$; REVOKE ALL ON FUNCTION fail_reservation() FROM PUBLIC; CREATE TRIGGER fail_reservation AFTER {verb} ON \"ReviewV2Challenges\" FOR EACH ROW EXECUTE FUNCTION fail_reservation()");
        Task<ReviewPersistenceError?> Run() => cancel ? CancelReservation(q, b) : Reservations().ReserveAsync(q, b);
        if (queuedWithdrawal)
        {
            var withdraw = await PrepareManagedWithdrawal(target);
            await using var blocker = await Hold("SELECT * FROM \"ReviewV2Sessions\" FOR UPDATE");
            var operation = Run();
            await WaitForLock(cancel ? CancelRole : ReserveRole);
            var withdrawal = withdraw();
            await SourceWait(SourceStorageRole.Withdrawal);
            await End(blocker);
            Assert.Equal(ReviewPersistenceError.Unavailable, await operation);
            Assert.Null((await withdrawal).Error);
        }
        else Assert.Equal(ReviewPersistenceError.Unavailable, await Run());
        Assert.Equal(before, await ChallengeSnapshot());
        await Sql("DROP TRIGGER fail_reservation ON \"ReviewV2Challenges\"; DROP FUNCTION fail_reservation()");
        // Withdrawal wins after rollback. Only the original candidate's denial may retry.
        if (queuedWithdrawal && !cancel) Assert.Equal(ReviewPersistenceError.Denied, await Run());
        else Assert.Null(await Run());
        await ReservationEffects(queuedWithdrawal && !cancel ? 0 : 1, cancel ? 1 : 0, queuedWithdrawal ? 1 : 0);
    }

    [ReviewPersistenceDatabaseFact] public Task ScrWithdrawalAfterReservationRollback() => ReservationRollback(false, true);
    [ReviewPersistenceDatabaseFact] public Task ScrWithdrawalAfterCancellationRollback() => ReservationRollback(true, true);
    [ReviewPersistenceDatabaseFact] public Task ScrReservationRollback() => ReservationRollback(false);
    [ReviewPersistenceDatabaseFact] public Task ScrCancellationRollback() => ReservationRollback(true);

    [ReviewPersistenceDatabaseFact]
    public async Task ScrExpiryDuringInsertRollsBack()
    {
        var (q, b) = await ReservationSetup();
        await using var blocker = await Hold("LOCK TABLE \"ReviewV2Challenges\" IN SHARE MODE");
        var reserve = Reservations().ReserveAsync(q, b);
        await WaitForLock(ReserveRole);
        clock.Set(clock.GetUtcNow().AddSeconds(120));
        await End(blocker);
        Assert.Equal(ReviewPersistenceError.Denied, await reserve);
        await ReservationEffects(0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task ScrSeparatedPrivilegesAndFences()
    {
        var (q, b) = await ReservationSetup();
        foreach (var role in new[] { ReserveRole, CancelRole })
        {
            await using var connection = new NpgsqlConnection(sources[role]);
            await connection.OpenAsync();
            foreach (var sql in new[] { "SELECT * FROM \"ReviewV2SessionSecrets\"", "SELECT * FROM \"ReviewV2ProofRoots\"",
                "UPDATE \"ReviewV2Challenges\" SET \"Attempts\"=1", "DELETE FROM \"ReviewV2Challenges\"",
                "UPDATE \"ReviewV2Sessions\" SET \"Revoked\"=true", "UPDATE \"ReviewAuthorities\" SET \"Active\"=true",
                role == ReserveRole ? "UPDATE \"ReviewV2Challenges\" SET \"Withdrawn\"=true" : "INSERT INTO \"ReviewV2Challenges\" DEFAULT VALUES" })
            {
                await using var cmd = new NpgsqlCommand(sql, connection);
                Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await Assert.ThrowsAsync<PostgresException>(() => cmd.ExecuteNonQueryAsync())).SqlState);
            }
        }
        await Sql($"GRANT SELECT ON \"ReviewV2SessionSecrets\" TO \"review_challengereserve_{id}\"");
        Assert.NotNull(await Reservations().ReserveAsync(q, b));
        await ReservationEffects(0);
    }
}
