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
    private const ReviewStorageRole RootRole = ReviewStorageRole.CandidateRoot;

    private SourceCandidateRoots RootWriter(ReviewV2PrivateCodec? key = null)
    {
        var p = ReviewV2Profile.For(ReviewV2Purpose.SecurityManagement);
        return new(sources[RootRole], G(1), new(Issuer, PublicIssuer, p.Audience, p.Client),
            clock, sourceCodec, challengeKey, key ?? proofCipher);
    }

    private async Task ProofOrder(bool derive, bool withdrawalFirst, int participant,
        ReviewerLifecycleAction action = ReviewerLifecycleAction.ValidateMfa)
    {
        var (q, facts, plans) = await CallbackSetup(action, roots: true, steps: derive);
        if (derive) Assert.Null(await RootWriter().ConsumeAsync(q, facts));
        var role = derive ? StepRole : RootRole;
        var plan = plans[participant];
        var withdraw = await PrepareManagedWithdrawal(plan);
        Task<ReviewPersistenceError?> Run() => derive ? StepWriter().DeriveAsync(q, facts.Binding) : RootWriter().ConsumeAsync(q, facts);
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
        Assert.Equal(withdrawalFirst ? ReviewPersistenceError.Denied : (ReviewPersistenceError?)null, await operation);
        Assert.False(await CallbackReader().EligibleAsync(q, facts));
        Assert.Equal(ReviewPersistenceError.Denied, await Run());
        var history = action == ReviewerLifecycleAction.ValidateMfa ? 1 : action == ReviewerLifecycleAction.Review ? 2 : 3;
        await ConsentEffects(1, 1, 1, history, derive || !withdrawalFirst ? 1 : 0, derive && !withdrawalFirst ? 1 : 0);
    }

    [ReviewPersistenceDatabaseFact] public Task SprOperatorWithdrawalFirst() => ProofOrder(false, true, 0);
    [ReviewPersistenceDatabaseFact] public Task SprRootBeforeOperatorWithdrawal() => ProofOrder(false, false, 0);
    [ReviewPersistenceDatabaseFact] public Task SprCandidateWithdrawalFirst() => ProofOrder(false, true, 1);
    [ReviewPersistenceDatabaseFact] public Task SprRootBeforeCandidateWithdrawal() => ProofOrder(false, false, 1);
    [ReviewPersistenceDatabaseFact] public Task SprProposerWithdrawalFirst() => ProofOrder(false, true, 0, ReviewerLifecycleAction.Review);
    [ReviewPersistenceDatabaseFact] public Task SprRootBeforeProposerWithdrawal() => ProofOrder(false, false, 0, ReviewerLifecycleAction.Review);
    [ReviewPersistenceDatabaseFact] public Task SprReviewerWithdrawalFirst() => ProofOrder(false, true, 2, ReviewerLifecycleAction.Activate);
    [ReviewPersistenceDatabaseFact] public Task SprRootBeforeReviewerWithdrawal() => ProofOrder(false, false, 2, ReviewerLifecycleAction.Activate);

    [ReviewPersistenceDatabaseFact]
    public async Task SprBoundRootAndConcurrentConsumption()
    {
        var (q, facts, _) = await CallbackSetup(roots: true);
        Assert.True(await CallbackReader().EligibleAsync(q, facts));
        var results = await Task.WhenAll(RootWriter().ConsumeAsync(q, facts), RootWriter().ConsumeAsync(q, facts));
        Assert.Single(results, x => x is null);
        Assert.Single(results, x => x == ReviewPersistenceError.Conflict);
        Assert.False(await CallbackReader().EligibleAsync(q, facts));
        await using var db = Owner();
        var row = await db.Set<ReviewV2ProofRootRow>().SingleAsync();
        var root = proofCipher.Open<ReviewV2MfaRoot>(PostgresReviewStore.CandidateRootBinding(G(1), row), row.Ciphertext);
        var source = ReviewSnapshotCodec.Read<ReviewV2SourcePin>((await db.Set<ReviewV2LifecycleSourceRow>()
            .SingleAsync(x => x.EnrollmentId == row.EnrollmentId)).PinPayload);
        var session = ReviewSnapshotCodec.Read<ReviewV2SessionPin>((await db.Set<ReviewV2SessionRow>()
            .SingleAsync(x => x.SessionHash == row.CandidateSessionHash)).PinPayload);
        var claim = await db.Set<ReviewV2ChallengeClaimRow>().SingleAsync();
        Assert.True(ReviewV2LifecycleFacts.Root(root, source, CbiNow()));
        Assert.True(root.Id == row.Id && row.ChallengeHash == claim.ChallengeHash && root.ConsentDigest == claim.ConsentDigest &&
            root.SourceDigest == row.SourceDigest && root.CandidateSessionDigest == ReviewV2LifecycleFacts.SessionDigest(session) &&
            root.AuthenticatedAt == facts.Authentication.AuthenticatedAt && root.ValidUntil == row.ValidUntil &&
            root.ValidUntil <= (await db.Set<ReviewV2ChallengeRow>().SingleAsync(x => x.ChallengeHash == row.ChallengeHash)).ValidUntil);
        Assert.Equal(q.Command.Action, Assert.Single(root.AllowedActions));
        Assert.ThrowsAny<System.Security.Cryptography.CryptographicException>(() =>
            proofCipher.Open<ReviewV2MfaRoot>(PostgresReviewStore.RootEnvelopeBinding(row), row.Ciphertext));
        Assert.Null(await CancelReservation(q, facts.Binding));
        Assert.NotNull(await RootWriter().ConsumeAsync(q, facts));
        await ConsentEffects(1, 1, extraRoots: 1);
    }

    private async Task RootRollback(bool deferred)
    {
        var (q, facts, _) = await CallbackSetup(roots: true);
        var before = await ChallengeSnapshot();
        var trigger = deferred ? "CONSTRAINT TRIGGER fail_root AFTER INSERT ON \"ReviewV2ProofRoots\" DEFERRABLE INITIALLY DEFERRED"
            : "TRIGGER fail_root AFTER INSERT ON \"ReviewV2ProofRoots\"";
        await Sql($"CREATE FUNCTION fail_root() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'fixture'; END $$; REVOKE ALL ON FUNCTION fail_root() FROM PUBLIC; CREATE {trigger} FOR EACH ROW EXECUTE FUNCTION fail_root()");
        Assert.Equal(ReviewPersistenceError.Unavailable, await RootWriter().ConsumeAsync(q, facts));
        Assert.Equal(before, await ChallengeSnapshot());
        await ConsentEffects(1, 1);
        Assert.True(await CallbackReader().EligibleAsync(q, facts));
        await Sql("DROP TRIGGER fail_root ON \"ReviewV2ProofRoots\"; DROP FUNCTION fail_root()");
        Assert.Null(await RootWriter().ConsumeAsync(q, facts));
        await ConsentEffects(1, 1, extraRoots: 1);
    }

    [ReviewPersistenceDatabaseFact] public Task SprInsertRollback() => RootRollback(false);
    [ReviewPersistenceDatabaseFact] public Task SprCommitRollback() => RootRollback(true);

    [ReviewPersistenceDatabaseFact]
    public async Task SprRejectInvalidCallbackAndCancelledReservation()
    {
        var (q, facts, _) = await CallbackSetup(roots: true);
        var before = await ChallengeSnapshot();
        Assert.NotNull(await RootWriter(challengeKey).ConsumeAsync(q, facts));
        Assert.NotNull(await RootWriter().ConsumeAsync(q, facts with { Authentication = q.Candidate }));
        Assert.NotNull(await RootWriter().ConsumeAsync(q, facts with { Authentication = facts.Authentication with { Assurance = "password" } }));
        Assert.NotNull(await RootWriter().ConsumeAsync(ChangeChallenge(q, "operationId", G(9977).ToString()), facts));
        Assert.NotNull(await RootWriter().ConsumeAsync(q with { CandidateHandle = H("other") }, facts));
        Assert.Equal(before, await ChallengeSnapshot());
        Assert.Null(await CancelReservation(q, facts.Binding));
        Assert.Equal(ReviewPersistenceError.Denied, await RootWriter().ConsumeAsync(q, facts));
        await ConsentEffects(1, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SprRejectUnclaimedAndExpired()
    {
        var (q, _, _, _) = await ChallengeSetup(reservations: true, consent: true, callback: true, roots: true);
        var b = Assert.IsType<CandidateChallengeBinding>(await Challenges().BindAsync(q));
        Assert.Null(await Reservations().ReserveAsync(q, b));
        Assert.Null(await Consent(q, b));
        clock.Set(CbiNow().AddSeconds(1));
        Assert.Equal(ReviewPersistenceError.Denied, await RootWriter().ConsumeAsync(q, new(b, CbiAuthentication())));
        Assert.Null(await Claim(q, b));
        clock.Set(CbiNow().AddSeconds(1));
        var facts = new GeneratedCandidateCallback(b, CbiAuthentication() with { ExpiresAt = CbiNow().AddSeconds(1) });
        clock.Set(facts.Authentication.ExpiresAt);
        Assert.Equal(ReviewPersistenceError.Denied, await RootWriter().ConsumeAsync(q, facts));
        await ConsentEffects(1, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SprConcurrentConsumptionSuppressesRead()
    {
        var (q, facts, _) = await CallbackSetup(roots: true);
        var reader = CallbackReader(async ct => Assert.Null(await RootWriter().ConsumeAsync(q, facts, ct)));
        Assert.False(await reader.EligibleAsync(q, facts));
        await ConsentEffects(1, 1, extraRoots: 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SprRoleIsolation()
    {
        var (q, facts, _) = await CallbackSetup(roots: true);
        foreach (var role in new[] { RootRole, ReviewStorageRole.ClaimedReader })
        {
            await using var connection = new NpgsqlConnection(sources[role]);
            await connection.OpenAsync();
            foreach (var sql in new[] { "SELECT * FROM \"ReviewV2SessionSecrets\"", "DELETE FROM \"ReviewV2ProofRoots\"",
                "UPDATE \"ReviewV2ProofRoots\" SET \"Withdrawn\"=true", "INSERT INTO \"ReviewV2ProofSteps\" DEFAULT VALUES",
                "INSERT INTO \"ReviewV2Sessions\" DEFAULT VALUES", "DELETE FROM \"ReviewV2ChallengeClaims\"",
                role == RootRole ? "UPDATE \"ReviewV2Challenges\" SET \"Attempts\"=1" : "SELECT \"Ciphertext\" FROM \"ReviewV2ProofRoots\"" })
            {
                await using var cmd = new NpgsqlCommand(sql, connection);
                Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await Assert.ThrowsAsync<PostgresException>(() => cmd.ExecuteNonQueryAsync())).SqlState);
            }
        }
        await Sql($"GRANT SELECT ON \"ReviewV2SessionSecrets\" TO \"review_candidateroot_{id}\"");
        Assert.Equal(ReviewPersistenceError.Unavailable, await RootWriter().ConsumeAsync(q, facts));
        await ConsentEffects(1, 1);
    }
}
