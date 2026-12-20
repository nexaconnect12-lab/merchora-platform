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
    private const ReviewStorageRole IssueRole = ReviewStorageRole.ManagedSessionIssuer;

    private SourceBoundSecuritySessionIssuer IssuerStore(ReviewV2PrivateCodec? codec = null)
    {
        var profile = ReviewV2Profile.For(ReviewV2Purpose.SecurityManagement);
        return new(sources[IssueRole], G(1), new(Issuer, PublicIssuer, profile.Audience, profile.Client), clock, codec ?? sourceCodec);
    }

    private async Task<SourceAdmissionProposal> IssueSetup()
    {
        var plan = await ManagedParticipant(proposer, 10, true, true);
        await LbiSetup();
        await StageSecurityReader(SessionRole, IssueRole);
        return plan;
    }

    private async Task IssuedCount(int count, int withdrawals = 0)
    {
        await using var db = Owner();
        Assert.Equal(3 + count, await db.Set<ReviewV2SessionRow>().CountAsync());
        Assert.Equal(3, await db.Set<ReviewV2SessionSecretRow>().CountAsync());
        Assert.False((await Cutover().InspectAsync(G(1))).ManagedEnabled);
        await LbiCounts(0, 0);
        await SourceCounts(1, withdrawals);
    }

    private static void IssueFailed(SecuritySessionIssue issue, ReviewPersistenceError error = ReviewPersistenceError.Denied)
    {
        Assert.Null(issue.Handle);
        Assert.Equal(error, issue.Error);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SsiBoundPrivateSessionRoundTrip()
    {
        var plan = await IssueSetup();
        var caller = SecurityCaller();
        var result = await IssuerStore().IssueAsync(caller);
        Assert.Null(result.Error);
        Assert.NotNull(result.Handle);
        Assert.DoesNotContain(result.Handle, result.ToString());
        Assert.DoesNotContain(result.Handle, System.Text.Json.JsonSerializer.Serialize(result));
        await using var db = Owner();
        var hash = SourceBoundSecuritySessions.LocalDigest(plan.Bundle.Dependencies, result.Handle);
        var row = await db.Set<ReviewV2SessionRow>().SingleAsync(x => x.SessionHash == hash);
        Assert.Equal(proposer.EnrollmentId, row.EnrollmentId);
        Assert.Equal(proposer.Generation, row.Generation);
        Assert.Equal(1, row.Epoch);
        Assert.False(row.Revoked);
        Assert.DoesNotContain(result.Handle, row.PinPayload);
        Assert.Equal(plan.Bundle.ValidUntil, row.ValidUntil);
        Assert.Null(await Sessions().ValidateAsync(caller, result.Handle));
        Assert.NotNull(await Sessions().ValidateAsync(caller with { SessionDigest = H("other") }, result.Handle));
        Assert.Null(await Sessions().RevokeAsync(caller, result.Handle));
        Assert.NotNull(await Sessions().ValidateAsync(caller, result.Handle));
        await IssuedCount(1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SsiCallerAndAssuranceIsolation()
    {
        await IssueSetup();
        var caller = SecurityCaller();
        foreach (var invalid in new[] { V2Caller(), SecurityCaller(peer), caller with { Assurance = "weak" },
            caller with { Roles = V2Caller().Roles }, caller with { SessionDigest = "invalid" },
            caller with { Client = "foreign" }, caller with { Audience = "foreign" },
            caller with { AuthenticatedAt = clock.GetUtcNow().AddMinutes(-6) },
            caller with { ExpiresAt = clock.GetUtcNow() }, caller with { IssuedAt = clock.GetUtcNow().AddSeconds(1) } })
            IssueFailed(await IssuerStore().IssueAsync(invalid));
        await IssuedCount(0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SsiShorterTokenAndMfaDeadlines()
    {
        await IssueSetup();
        var now = clock.GetUtcNow();
        var caller = SecurityCaller();
        var early = caller with { ExpiresAt = now.AddSeconds(15) };
        var old = caller with { AuthenticatedAt = now.AddSeconds(-280) };
        var first = await IssuerStore().IssueAsync(early);
        var second = await IssuerStore().IssueAsync(old);
        Assert.NotNull(first.Handle);
        Assert.NotNull(second.Handle);
        Assert.NotEqual(first.Handle, second.Handle);
        clock.Set(now.AddSeconds(15));
        Assert.NotNull(await Sessions().ValidateAsync(caller, first.Handle));
        Assert.Null(await Sessions().ValidateAsync(caller, second.Handle));
        clock.Set(now.AddSeconds(20));
        Assert.NotNull(await Sessions().ValidateAsync(caller, second.Handle));
        await IssuedCount(2);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SsiWithdrawalFirstReloadsTombstone()
    {
        var plan = await IssueSetup();
        var withdraw = await PrepareManagedWithdrawal(plan);
        await using var blocker = await Hold($"SELECT pg_advisory_xact_lock(hashtextextended('{ConsentLock(plan)}',0))");
        var denial = withdraw();
        await SourceWait(SourceStorageRole.Withdrawal);
        var issue = IssuerStore().IssueAsync(SecurityCaller());
        await WaitForLock(IssueRole);
        await End(blocker);
        Assert.Null((await denial).Error);
        IssueFailed(await issue);
        await IssuedCount(0, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SsiIssuanceFirstBlocksWithdrawalThenSessionDenies()
    {
        var plan = await IssueSetup();
        var withdraw = await PrepareManagedWithdrawal(plan);
        await using var blocker = await Hold("SELECT * FROM \"ReviewAuthorities\" FOR UPDATE");
        var caller = SecurityCaller();
        var issue = IssuerStore().IssueAsync(caller);
        await WaitForLock(IssueRole);
        var denial = withdraw();
        await SourceWait(SourceStorageRole.Withdrawal);
        await End(blocker);
        var result = await issue;
        Assert.NotNull(result.Handle);
        Assert.Null((await denial).Error);
        Assert.Equal(ReviewPersistenceError.Denied, await Sessions().ValidateAsync(caller, result.Handle));
        Assert.Null(await Sessions().RevokeAsync(caller, result.Handle));
        IssueFailed(await IssuerStore().IssueAsync(caller));
        await IssuedCount(1, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SsiSourceWideWithdrawalDenies()
    {
        var plan = await IssueSetup();
        var withdraw = await PrepareManagedWithdrawal(plan, true);
        Assert.Null((await withdraw()).Error);
        IssueFailed(await IssuerStore().IssueAsync(SecurityCaller()));
        await IssuedCount(0, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SsiAuthorityLossAfterWait()
    {
        await IssueSetup();
        await using var blocker = await Hold($"UPDATE \"ReviewAuthorities\" SET \"Active\"=false WHERE \"Subject\"='{proposer.Actor.Subject}'");
        var issue = IssuerStore().IssueAsync(SecurityCaller());
        await WaitForLock(IssueRole);
        await End(blocker);
        IssueFailed(await issue);
        await IssuedCount(0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SsiExpiryWhileInsertWaitsRollsBack()
    {
        var plan = await IssueSetup();
        await using var blocker = await Hold("LOCK TABLE \"ReviewV2Sessions\" IN SHARE MODE");
        var issue = IssuerStore().IssueAsync(SecurityCaller());
        await WaitForLock(IssueRole);
        clock.Set(plan.Bundle.ValidUntil);
        await End(blocker);
        IssueFailed(await issue);
        await IssuedCount(0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SsiRollbackReturnsNoHandleAndRetryWorks()
    {
        await IssueSetup();
        await Sql("CREATE FUNCTION fail_issue() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'fixture'; END $$; REVOKE ALL ON FUNCTION fail_issue() FROM PUBLIC; CREATE TRIGGER fail_issue AFTER INSERT ON \"ReviewV2Sessions\" FOR EACH ROW EXECUTE FUNCTION fail_issue()");
        IssueFailed(await IssuerStore().IssueAsync(SecurityCaller()), ReviewPersistenceError.Unavailable);
        await IssuedCount(0);
        await Sql("DROP TRIGGER fail_issue ON \"ReviewV2Sessions\"; DROP FUNCTION fail_issue()");
        Assert.NotNull((await IssuerStore().IssueAsync(SecurityCaller())).Handle);
        await IssuedCount(1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SsiCancellationReleasesRoots()
    {
        var plan = await IssueSetup();
        await using var blocker = await Hold("SELECT * FROM \"ReviewAuthorities\" FOR UPDATE");
        using var cancel = new CancellationTokenSource();
        var issue = IssuerStore().IssueAsync(SecurityCaller(), cancel.Token);
        await WaitForLock(IssueRole);
        cancel.Cancel();
        IssueFailed(await issue, ReviewPersistenceError.Unavailable);
        await End(blocker);
        await ManagedWithdraw(plan);
        await IssuedCount(0, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SsiConcurrentLimitAndRevokedSlot()
    {
        await IssueSetup();
        var caller = SecurityCaller();
        // One owner-seeded security session already exists for this enrollment.
        for (var n = 0; n < 18; n++)
            Assert.NotNull((await IssuerStore().IssueAsync(caller)).Handle);
        var results = await Task.WhenAll(IssuerStore().IssueAsync(caller), IssuerStore().IssueAsync(caller));
        var winner = Assert.Single(results, x => x.Handle is not null);
        IssueFailed(Assert.Single(results, x => x.Handle is null));
        await IssuedCount(19);
        Assert.Null(await Sessions().RevokeAsync(caller, winner.Handle!));
        Assert.NotNull((await IssuerStore().IssueAsync(caller)).Handle);
        await IssuedCount(20);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SsiWrongKeyAndOvergrant()
    {
        await IssueSetup();
        IssueFailed(await IssuerStore(proofCipher).IssueAsync(SecurityCaller()), ReviewPersistenceError.Unavailable);
        await Sql($"GRANT SELECT ON \"ReviewV2SessionSecrets\" TO \"review_managedsessionissuer_{id}\"");
        IssueFailed(await IssuerStore().IssueAsync(SecurityCaller()), ReviewPersistenceError.Unavailable);
        await IssuedCount(0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SsiNoTokenReleaseOrMutationPrivileges()
    {
        await IssueSetup();
        await using var connection = new NpgsqlConnection(sources[IssueRole]);
        await connection.OpenAsync();
        foreach (var sql in new[] { "SELECT * FROM \"ReviewV2SessionSecrets\"", "SELECT * FROM \"ReviewV2ProofRoots\"",
            "SELECT * FROM \"ReviewV2SecurityWebRecords\"", "SELECT * FROM \"ReviewV2DenialEffects\"",
            "UPDATE \"ReviewV2Sessions\" SET \"Revoked\"=true", "DELETE FROM \"ReviewV2Sessions\"",
            "UPDATE \"ReviewAuthorities\" SET \"Active\"=true", "UPDATE \"SourceGuards\" SET \"Withdrawn\"=false" })
        {
            await using var command = new NpgsqlCommand(sql, connection);
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync())).SqlState);
        }
        await IssuedCount(0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SsiRetiredPathsAndMissingMarker()
    {
        await ManagedParticipant(proposer, 10, true, true);
        await LbiSetup();
        IssueFailed(await IssuerStore().IssueAsync(SecurityCaller()));
        await StageSecurityReader(SessionRole, IssueRole);
        foreach (var connection in sources.Where(x => x.Key != SessionRole && x.Key != IssueRole).Select(x => x.Value).Concat(privateSources.Values))
        {
            await using var old = new NpgsqlConnection(connection);
            await Assert.ThrowsAnyAsync<NpgsqlException>(() => old.OpenAsync());
        }
        await IssuedCount(0);
    }
}
