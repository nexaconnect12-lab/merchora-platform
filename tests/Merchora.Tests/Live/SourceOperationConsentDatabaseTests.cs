using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Application.Sources;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;
using static Merchora.Tests.OfflineReviewEligibilityTests;

namespace Merchora.Tests.Live;

public sealed partial class ReviewPersistenceDatabaseTests
{
    private const ReviewStorageRole ConsentRole = ReviewStorageRole.ChallengeConsent;
    private const ReviewStorageRole ClaimRole = ReviewStorageRole.ChallengeClaim;

    private SourceChallengeConsent Ceremony(ReviewV2PrivateCodec? key = null)
    {
        var p = ReviewV2Profile.For(ReviewV2Purpose.SecurityManagement);
        return new(sources[ConsentRole], sources[ClaimRole], G(1), new(Issuer, PublicIssuer, p.Audience, p.Client),
            clock, sourceCodec, key ?? challengeKey);
    }

    private static CandidateOperationConsent Confirm(ReviewV2LifecycleCommand c) =>
        new(CandidateOperationConsent.CurrentVersion, c.OperationId, c.Route.EnrollmentId, c.Generation, c.ExpectedRevision,
            c.Action, c.AuthorityBindingDigest, true);

    private Task<ReviewPersistenceError?> Consent(CandidateChallengeRequest q, CandidateChallengeBinding b) =>
        Ceremony().ConsentAsync(q, b, Confirm(q.Command));

    private Task<ReviewPersistenceError?> Claim(CandidateChallengeRequest q, CandidateChallengeBinding b) =>
        Ceremony().ClaimAsync(q, b);

    private async Task<(CandidateChallengeRequest Request, CandidateChallengeBinding Binding)> ConsentSetup(bool reserve = true)
    {
        var (q, _, _, _) = await ChallengeSetup(reservations: true, consent: true);
        var b = Assert.IsType<CandidateChallengeBinding>(await Challenges().BindAsync(q));
        if (reserve) Assert.Null(await Reservations().ReserveAsync(q, b));
        return (q, b);
    }

    private async Task ConsentEffects(int consents, int claims, int withdrawals = 0, int history = 1, int extraRoots = 0, int extraSteps = 0)
    {
        await using var db = Owner();
        await db.Database.OpenConnectionAsync();
        Assert.Equal(consents, await db.Set<ReviewV2OperationConsentRow>().CountAsync());
        Assert.Equal(claims, await db.Set<ReviewV2ChallengeClaimRow>().CountAsync());
        Assert.Equal(5, await db.Set<ReviewV2SessionRow>().CountAsync());
        Assert.Equal(3, await db.Set<ReviewV2SessionSecretRow>().CountAsync());
        Assert.Equal(history - 1 + extraRoots, await db.Set<ReviewV2ProofRootRow>().CountAsync());
        Assert.Equal(history + extraSteps, await db.Set<ReviewV2ProofStepRow>().CountAsync());
        Assert.False((await Cutover().InspectAsync(G(1))).ManagedEnabled);
        await LbiCounts(history, history);
        await SourceCounts(3, withdrawals);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SocExactConsentReplayAndSingleClaim()
    {
        var (q, b) = await ConsentSetup();
        var before = await ChallengeSnapshot();
        Assert.NotNull(await Claim(q, b));
        Assert.Null(await Consent(q, b));
        await using var db = Owner();
        var saved = await db.Set<ReviewV2OperationConsentRow>().AsNoTracking().SingleAsync();
        clock.Set(clock.GetUtcNow().AddSeconds(1));
        Assert.Null(await Consent(q, b));
        Assert.Equal(saved.Ciphertext, (await db.Set<ReviewV2OperationConsentRow>().AsNoTracking().SingleAsync()).Ciphertext);
        Assert.Null(await Claim(q, b));
        var claim = await db.Set<ReviewV2ChallengeClaimRow>().SingleAsync();
        Assert.Equal(saved.ConsentDigest, claim.ConsentDigest);
        Assert.Equal(saved.ChallengeHash, claim.ChallengeHash);
        Assert.True(claim.RecordedAt > saved.RecordedAt);
        foreach (var value in new[] { q.OperatorHandle, q.CandidateHandle, q.Command.OperationId.ToString(), q.Candidate.ProviderSessionDigest })
            Assert.False((saved.Ciphertext + claim.Ciphertext).Contains(value, StringComparison.Ordinal));
        Assert.NotNull(await Claim(q, b));
        Assert.NotNull(await Consent(q, b));
        Assert.False(await Challenges().EligibleAsync(q, b));
        Assert.NotNull(await Reservations().ReserveAsync(q, b));
        Assert.Equal(before, await ChallengeSnapshot());
        await ConsentEffects(1, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SocPreviewAloneCannotConsentOrClaim()
    {
        var (q, b) = await ConsentSetup(false);
        Assert.NotNull(await Consent(q, b));
        Assert.NotNull(await Claim(q, b));
        await ConsentEffects(0, 0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SocRequiresExactExplicitChoice()
    {
        var (q, b) = await ConsentSetup();
        var choice = Confirm(q.Command);
        foreach (var wrong in new[] { choice with { Confirmed = false }, choice with { Version = "unknown" },
            choice with { OperationId = G(9911) }, choice with { EnrollmentId = G(9912) }, choice with { Generation = 2 },
            choice with { ExpectedRevision = 0 }, choice with { Action = ReviewerLifecycleAction.Activate },
            choice with { AuthorityBindingDigest = H("foreign") } })
            Assert.Equal(ReviewPersistenceError.Denied, await Ceremony().ConsentAsync(q, b, wrong));
        Assert.NotNull(await Claim(q, b));
        await ConsentEffects(0, 0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SocConcurrentConsentAndClaim()
    {
        var (q, b) = await ConsentSetup();
        Assert.All(await Task.WhenAll(Consent(q, b), Consent(q, b)), x => Assert.Null(x));
        var results = await Task.WhenAll(Claim(q, b), Claim(q, b), Claim(q, b));
        Assert.Single(results, x => x is null);
        Assert.Equal(2, results.Count(x => x == ReviewPersistenceError.Conflict));
        await ConsentEffects(1, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SocNoCrossOperationOrSessionReuse()
    {
        var (q, b) = await ConsentSetup();
        Assert.Null(await Consent(q, b));
        var sibling = ChangeChallenge(q, "operationId", G(9977).ToString());
        var other = Assert.IsType<CandidateChallengeBinding>(await Challenges().BindAsync(sibling));
        Assert.Null(await Reservations().ReserveAsync(sibling, other));
        Assert.NotNull(await Claim(sibling, other));
        Assert.NotNull(await Claim(q, other));
        foreach (var invalid in new[] { q with { OperatorHandle = q.CandidateHandle }, q with { CandidateHandle = q.OperatorHandle },
            q with { Candidate = q.Candidate with { ProviderSessionDigest = H("other") } },
            ChangeChallenge(q, "mfaAttestationRef", PostgresReviewStore.BrokerHandle()) })
            Assert.NotNull(await Claim(invalid, b));
        Assert.NotNull(await Ceremony(proofCipher).ClaimAsync(q, b));
        await ConsentEffects(1, 0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SocCancellationPreservesConsentAndDeniesClaim()
    {
        var (q, b) = await ConsentSetup();
        Assert.Null(await Consent(q, b));
        Assert.Null(await CancelReservation(q, b));
        Assert.NotNull(await Claim(q, b));
        Assert.NotNull(await Consent(q, b));
        await ConsentEffects(1, 0);
    }

    private async Task ConsentOrder(bool claim, bool withdrawalFirst, int participant,
        ReviewerLifecycleAction action = ReviewerLifecycleAction.ValidateMfa)
    {
        var (q, sponsor, target, reviewer) = await ChallengeSetup(action, true, true);
        var b = Assert.IsType<CandidateChallengeBinding>(await Challenges().BindAsync(q));
        Assert.Null(await Reservations().ReserveAsync(q, b));
        if (claim) Assert.Null(await Consent(q, b));
        var plan = new[] { sponsor, target, reviewer }[participant];
        var withdraw = await PrepareManagedWithdrawal(plan);
        Task<ReviewPersistenceError?> Run() => claim ? Claim(q, b) : Consent(q, b);
        var role = claim ? ClaimRole : ConsentRole;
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
        Assert.NotNull(await Consent(q, b));
        Assert.NotNull(await Claim(q, b));
        Assert.Null(await CancelReservation(q, b));
        var history = action == ReviewerLifecycleAction.ValidateMfa ? 1 : action == ReviewerLifecycleAction.Review ? 2 : 3;
        await ConsentEffects(claim || !withdrawalFirst ? 1 : 0, claim && !withdrawalFirst ? 1 : 0, 1, history);
    }

    [ReviewPersistenceDatabaseFact] public Task SocOperatorWithdrawalBeforeConsent() => ConsentOrder(false, true, 0);
    [ReviewPersistenceDatabaseFact] public Task SocConsentBeforeOperatorWithdrawal() => ConsentOrder(false, false, 0);
    [ReviewPersistenceDatabaseFact] public Task SocCandidateWithdrawalBeforeConsent() => ConsentOrder(false, true, 1);
    [ReviewPersistenceDatabaseFact] public Task SocConsentBeforeCandidateWithdrawal() => ConsentOrder(false, false, 1);
    [ReviewPersistenceDatabaseFact] public Task SocOperatorWithdrawalBeforeClaim() => ConsentOrder(true, true, 0);
    [ReviewPersistenceDatabaseFact] public Task SocClaimBeforeOperatorWithdrawal() => ConsentOrder(true, false, 0);
    [ReviewPersistenceDatabaseFact] public Task SocCandidateWithdrawalBeforeClaim() => ConsentOrder(true, true, 1);
    [ReviewPersistenceDatabaseFact] public Task SocClaimBeforeCandidateWithdrawal() => ConsentOrder(true, false, 1);
    [ReviewPersistenceDatabaseFact] public Task SocSeparateProposerWithdrawal() => ConsentOrder(false, true, 0, ReviewerLifecycleAction.Review);
    [ReviewPersistenceDatabaseFact] public Task SocSeparateReviewerWithdrawal() => ConsentOrder(true, false, 2, ReviewerLifecycleAction.Activate);

    [ReviewPersistenceDatabaseFact] public Task SocConsentBeforeProposerWithdrawal() => ConsentOrder(false, false, 0, ReviewerLifecycleAction.Review);
    [ReviewPersistenceDatabaseFact] public Task SocProposerWithdrawalBeforeClaim() => ConsentOrder(true, true, 0, ReviewerLifecycleAction.Review);
    [ReviewPersistenceDatabaseFact] public Task SocClaimBeforeProposerWithdrawal() => ConsentOrder(true, false, 0, ReviewerLifecycleAction.Review);
    [ReviewPersistenceDatabaseFact] public Task SocReviewerWithdrawalBeforeClaim() => ConsentOrder(true, true, 2, ReviewerLifecycleAction.Activate);
    [ReviewPersistenceDatabaseFact] public Task SocReviewerWithdrawalBeforeConsent() => ConsentOrder(false, true, 2, ReviewerLifecycleAction.Activate);
    [ReviewPersistenceDatabaseFact] public Task SocConsentBeforeReviewerWithdrawal() => ConsentOrder(false, false, 2, ReviewerLifecycleAction.Activate);

    private async Task ConsentRollback(bool claim)
    {
        var (q, b) = await ConsentSetup();
        if (claim) Assert.Null(await Consent(q, b));
        var table = claim ? "ReviewV2ChallengeClaims" : "ReviewV2OperationConsents";
        var before = await ChallengeSnapshot();
        await Sql($"CREATE FUNCTION fail_choice() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'fixture'; END $$; REVOKE ALL ON FUNCTION fail_choice() FROM PUBLIC; CREATE TRIGGER fail_choice AFTER INSERT ON \"{table}\" FOR EACH ROW EXECUTE FUNCTION fail_choice()");
        Task<ReviewPersistenceError?> Run() => claim ? Claim(q, b) : Consent(q, b);
        Assert.Equal(ReviewPersistenceError.Unavailable, await Run());
        Assert.Equal(before, await ChallengeSnapshot());
        await ConsentEffects(claim ? 1 : 0, 0);
        await Sql($"DROP TRIGGER fail_choice ON \"{table}\"; DROP FUNCTION fail_choice()");
        Assert.Null(await Run());
        await ConsentEffects(1, claim ? 1 : 0);
    }

    [ReviewPersistenceDatabaseFact] public Task SocConsentRollback() => ConsentRollback(false);
    [ReviewPersistenceDatabaseFact] public Task SocClaimRollback() => ConsentRollback(true);

    [ReviewPersistenceDatabaseFact]
    public async Task SocExpiryWhileClaimInsertWaits()
    {
        var (q, b) = await ConsentSetup();
        Assert.Null(await Consent(q, b));
        await using var blocker = await Hold("LOCK TABLE \"ReviewV2ChallengeClaims\" IN SHARE MODE");
        var claim = Claim(q, b);
        await WaitForLock(ClaimRole);
        clock.Set(clock.GetUtcNow().AddSeconds(120));
        await End(blocker);
        Assert.NotNull(await claim);
        await ConsentEffects(1, 0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SocSeparateRolesAndFences()
    {
        var (q, b) = await ConsentSetup();
        foreach (var connection in sources.Where(x => x.Key is not (ChallengeRole or IssueRole or SessionRole or CandidateIssue or CandidateLocal or ReserveRole or CancelRole or ConsentRole or ClaimRole))
            .Select(x => x.Value).Concat(privateSources.Values))
        {
            await using var retired = new NpgsqlConnection(connection);
            await Assert.ThrowsAnyAsync<NpgsqlException>(() => retired.OpenAsync());
        }
        foreach (var role in new[] { ConsentRole, ClaimRole })
        {
            await using var connection = new NpgsqlConnection(sources[role]);
            await connection.OpenAsync();
            foreach (var sql in new[] { "SELECT * FROM \"ReviewV2SessionSecrets\"", "SELECT * FROM \"ReviewV2ProofRoots\"",
                "UPDATE \"ReviewV2Challenges\" SET \"Attempts\"=1", "DELETE FROM \"ReviewV2OperationConsents\"",
                "UPDATE \"ReviewV2Sessions\" SET \"Revoked\"=true", "UPDATE \"ReviewAuthorities\" SET \"Active\"=true",
                role == ConsentRole ? "INSERT INTO \"ReviewV2ChallengeClaims\" DEFAULT VALUES" : "INSERT INTO \"ReviewV2OperationConsents\" DEFAULT VALUES" })
            {
                await using var cmd = new NpgsqlCommand(sql, connection);
                Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await Assert.ThrowsAsync<PostgresException>(() => cmd.ExecuteNonQueryAsync())).SqlState);
            }
        }
        await Sql($"GRANT SELECT ON \"ReviewV2SessionSecrets\" TO \"review_challengeconsent_{id}\"");
        Assert.NotNull(await Consent(q, b));
        await ConsentEffects(0, 0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SocImmutableHistoryAndPopulatedDowngrade()
    {
        var (q, b) = await ConsentSetup();
        Assert.Null(await Consent(q, b));
        Assert.Null(await Claim(q, b));
        foreach (var table in new[] { "ReviewV2OperationConsents", "ReviewV2ChallengeClaims" })
        {
            await Assert.ThrowsAsync<PostgresException>(() => Sql($"UPDATE \"{table}\" SET \"RecordedAt\"=now()"));
            await Assert.ThrowsAsync<PostgresException>(() => Sql($"DELETE FROM \"{table}\""));
        }
        await using var db = Owner();
        var previous = (await db.Database.GetAppliedMigrationsAsync()).TakeWhile(x => !x.EndsWith("_CandidateOperationConsent", StringComparison.Ordinal)).Last();
        var blocked = await Assert.ThrowsAsync<PostgresException>(() => db.GetService<IMigrator>().MigrateAsync(previous));
        Assert.Equal(PostgresErrorCodes.CheckViolation, blocked.SqlState);
        Assert.Equal("Retained candidate consent history", blocked.MessageText);
        await ConsentEffects(1, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SocEmptyMigrationRoundTrip()
    {
        await using var db = Owner();
        var previous = (await db.Database.GetAppliedMigrationsAsync()).TakeWhile(x => !x.EndsWith("_CandidateOperationConsent", StringComparison.Ordinal)).Last();
        await db.GetService<IMigrator>().MigrateAsync(previous);
        await db.Database.MigrateAsync();
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Equal(baseline, await BusinessSnapshot());
    }
}
