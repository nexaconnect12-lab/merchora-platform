using System.Security.Cryptography;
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
    private const ReviewStorageRole SessionRole = ReviewStorageRole.ManagedSession;
    private readonly string sessionHandle = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
    private readonly string siblingHandle = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

    private SourceBoundSecuritySessions Sessions(ReviewV2PrivateCodec? key = null)
    {
        var profile = ReviewV2Profile.For(ReviewV2Purpose.SecurityManagement);
        return new(sources[SessionRole], G(1), new(Issuer, PublicIssuer, profile.Audience, profile.Client), clock, key ?? sourceCodec);
    }

    private async Task<SourceAdmissionProposal> SessionSetup()
    {
        var plan = await ManagedParticipant(proposer, 10, true, true);
        await LbiSetup();
        var caller = SecurityCaller();
        await using var db = Owner();
        foreach (var handle in new[] { sessionHandle, siblingHandle })
        {
            var hash = SourceBoundSecuritySessions.LocalDigest(plan.Bundle.Dependencies, handle);
            var pin = new ReviewV2SessionPin(ReviewV2SessionPin.Version, caller.Actor, caller.Purpose, caller.Client,
                caller.SessionDigest, hash, 1, caller.IssuedAt, caller.ExpiresAt, false);
            db.Add(new ReviewV2SessionRow { SessionHash = hash, EnrollmentId = proposer.EnrollmentId, Generation = proposer.Generation,
                Epoch = 1, ValidUntil = pin.ValidUntil, PinPayload = ReviewSnapshotCodec.Write(pin) });
        }
        await db.SaveChangesAsync();
        await StageSecurityReader(SessionRole);
        return plan;
    }

    private async Task CheckSessions(SourceAdmissionProposal plan, bool revoked, int withdrawals = 0)
    {
        await using var db = Owner();
        var rows = await db.Set<ReviewV2SessionRow>().ToArrayAsync();
        Assert.Equal(5, rows.Length);
        var hash = SourceBoundSecuritySessions.LocalDigest(plan.Bundle.Dependencies, sessionHandle);
        foreach (var row in rows)
        {
            var changed = revoked && row.SessionHash == hash;
            Assert.Equal(changed, row.Revoked);
            Assert.Equal(changed ? 2 : 1, row.Epoch);
        }
        Assert.Equal(3, await db.Set<ReviewV2SessionSecretRow>().CountAsync());
        Assert.False((await Cutover().InspectAsync(G(1))).ManagedEnabled);
        await LbiCounts(0, 0);
        await SourceCounts(1, withdrawals);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SbsValidateAndRevokeOnlyOneSession()
    {
        var plan = await SessionSetup();
        var caller = SecurityCaller();
        Assert.Null(await Sessions().ValidateAsync(caller, sessionHandle));
        await CheckSessions(plan, false);
        Assert.Null(await Sessions().RevokeAsync(caller, sessionHandle));
        Assert.Equal(ReviewPersistenceError.Denied, await Sessions().ValidateAsync(caller, sessionHandle));
        Assert.Null(await Sessions().ValidateAsync(caller, siblingHandle));
        await CheckSessions(plan, true);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SbsWrongPurposeActorProviderOrHandleCannotRevoke()
    {
        var plan = await SessionSetup();
        foreach (var caller in new[] { V2Caller(), SecurityCaller(peer), SecurityCaller() with { SessionDigest = H("other") },
            SecurityCaller() with { Client = "other" }, SecurityCaller() with { Audience = "other" } })
        {
            Assert.Equal(ReviewPersistenceError.Denied, await Sessions().ValidateAsync(caller, sessionHandle));
            Assert.Equal(ReviewPersistenceError.Denied, await Sessions().RevokeAsync(caller, sessionHandle));
        }
        foreach (var handle in new[] { "", Local(proposer.Actor), H("other") })
        {
            Assert.Equal(ReviewPersistenceError.Denied, await Sessions().ValidateAsync(SecurityCaller(), handle));
            Assert.Equal(ReviewPersistenceError.Denied, await Sessions().RevokeAsync(SecurityCaller(), handle));
        }
        await CheckSessions(plan, false);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SbsConcurrentRevocationAdvancesEpochOnce()
    {
        var plan = await SessionSetup();
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Sessions().RevokeAsync(SecurityCaller(), sessionHandle)));
        Assert.All(results, x => Assert.Null(x));
        await CheckSessions(plan, true);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SbsStaleOrWeakAuthenticationCannotValidate()
    {
        var plan = await SessionSetup();
        var caller = SecurityCaller();
        foreach (var invalid in new[] { caller with { Assurance = "weak" },
            caller with { AuthenticatedAt = caller.AuthenticatedAt.AddHours(-1) },
            caller with { ExpiresAt = clock.GetUtcNow() }, caller with { Roles = V2Caller().Roles } })
            Assert.Equal(ReviewPersistenceError.Denied, await Sessions().ValidateAsync(invalid, sessionHandle));
        await CheckSessions(plan, false);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SbsValidationSeesConcurrentSessionRevocationAfterWait()
    {
        var plan = await SessionSetup();
        var hash = SourceBoundSecuritySessions.LocalDigest(plan.Bundle.Dependencies, sessionHandle);
        await using var blocker = await Hold($"UPDATE \"ReviewV2Sessions\" SET \"Revoked\"=true, \"Epoch\"=2 WHERE \"SessionHash\"='{hash}'");
        var validation = Sessions().ValidateAsync(SecurityCaller(), sessionHandle);
        await WaitForLock(SessionRole);
        await End(blocker);
        Assert.Equal(ReviewPersistenceError.Denied, await validation);
        await CheckSessions(plan, true);
    }

    private async Task SbsOrdering(bool withdrawalFirst, bool revoke)
    {
        var plan = await SessionSetup();
        var withdraw = await PrepareManagedWithdrawal(plan);
        var caller = SecurityCaller();
        Task<ReviewPersistenceError?> Run() => revoke ? Sessions().RevokeAsync(caller, sessionHandle) : Sessions().ValidateAsync(caller, sessionHandle);
        await using var blocker = await Hold(withdrawalFirst ?
            $"SELECT pg_advisory_xact_lock(hashtextextended('{ConsentLock(plan)}',0))" : "SELECT * FROM \"ReviewV2Sessions\" FOR UPDATE");
        Task<SourceStoreResult> withdrawal;
        Task<ReviewPersistenceError?> operation;
        if (withdrawalFirst)
        {
            withdrawal = withdraw();
            await SourceWait(SourceStorageRole.Withdrawal);
            operation = Run();
            await WaitForLock(SessionRole);
        }
        else
        {
            operation = Run();
            await WaitForLock(SessionRole);
            withdrawal = withdraw();
            await SourceWait(SourceStorageRole.Withdrawal);
        }
        await End(blocker);
        Assert.Null((await withdrawal).Error);
        Assert.Equal(withdrawalFirst && !revoke ? ReviewPersistenceError.Denied : (ReviewPersistenceError?)null, await operation);
        Assert.Equal(ReviewPersistenceError.Denied, await Sessions().ValidateAsync(caller, siblingHandle));
        await CheckSessions(plan, revoke, 1);
    }

    [ReviewPersistenceDatabaseFact] public Task SbsWithdrawalBeforeValidation() => SbsOrdering(true, false);
    [ReviewPersistenceDatabaseFact] public Task SbsValidationBeforeWithdrawal() => SbsOrdering(false, false);
    [ReviewPersistenceDatabaseFact] public Task SbsWithdrawalBeforeDenial() => SbsOrdering(true, true);
    [ReviewPersistenceDatabaseFact] public Task SbsDenialBeforeWithdrawal() => SbsOrdering(false, true);

    [ReviewPersistenceDatabaseFact]
    public async Task SbsSourceWideWithdrawalAndExpiredLogout()
    {
        var plan = await SessionSetup();
        var caller = SecurityCaller();
        var withdraw = await PrepareManagedWithdrawal(plan, true);
        Assert.Null((await withdraw()).Error);
        Assert.Equal(ReviewPersistenceError.Denied, await Sessions().ValidateAsync(caller, sessionHandle));
        clock.Set(caller.ExpiresAt.AddMinutes(1));
        Assert.Null(await Sessions().RevokeAsync(caller, sessionHandle));
        await CheckSessions(plan, true, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SbsExpiryAfterLockWait()
    {
        var plan = await SessionSetup();
        var caller = SecurityCaller();
        await using var blocker = await Hold("SELECT * FROM \"ReviewV2Sessions\" FOR UPDATE");
        var validation = Sessions().ValidateAsync(caller, sessionHandle);
        await WaitForLock(SessionRole);
        clock.Set(plan.Bundle.ValidUntil);
        await End(blocker);
        Assert.True(caller.ExpiresAt > clock.GetUtcNow());
        Assert.Equal(ReviewPersistenceError.Denied, await validation);
        await CheckSessions(plan, false);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SbsRevokedAuthorityDeniesValidationButAllowsLogout()
    {
        var plan = await SessionSetup();
        await using var blocker = await Hold($"UPDATE \"ReviewAuthorities\" SET \"Active\"=false WHERE \"Subject\"='{proposer.Actor.Subject}'");
        var validation = Sessions().ValidateAsync(SecurityCaller(), sessionHandle);
        await WaitForLock(SessionRole);
        await End(blocker);
        Assert.Equal(ReviewPersistenceError.Denied, await validation);
        Assert.Null(await Sessions().RevokeAsync(SecurityCaller(), sessionHandle));
        await CheckSessions(plan, true);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SbsRollbackAndRetry()
    {
        var plan = await SessionSetup();
        await Sql("CREATE FUNCTION fail_revoke() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'fixture'; END $$; REVOKE ALL ON FUNCTION fail_revoke() FROM PUBLIC; CREATE TRIGGER fail_revoke AFTER UPDATE ON \"ReviewV2Sessions\" FOR EACH ROW EXECUTE FUNCTION fail_revoke()");
        Assert.Equal(ReviewPersistenceError.Unavailable, await Sessions().RevokeAsync(SecurityCaller(), sessionHandle));
        await CheckSessions(plan, false);
        await Sql("DROP TRIGGER fail_revoke ON \"ReviewV2Sessions\"; DROP FUNCTION fail_revoke()");
        Assert.Null(await Sessions().RevokeAsync(SecurityCaller(), sessionHandle));
        await CheckSessions(plan, true);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SbsCancellationReleasesLocks()
    {
        var plan = await SessionSetup();
        using var cancel = new CancellationTokenSource();
        await using var blocker = await Hold("SELECT * FROM \"ReviewV2Sessions\" FOR UPDATE");
        var operation = Sessions().RevokeAsync(SecurityCaller(), sessionHandle, cancel.Token);
        await WaitForLock(SessionRole);
        cancel.Cancel();
        Assert.Equal(ReviewPersistenceError.Unavailable, await operation);
        await End(blocker);
        await ManagedWithdraw(plan);
        await CheckSessions(plan, false, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SbsWrongKeyAndOvergrantFailClosed()
    {
        var plan = await SessionSetup();
        Assert.NotNull(await Sessions(proofCipher).ValidateAsync(SecurityCaller(), sessionHandle));
        Assert.NotNull(await Sessions(proofCipher).RevokeAsync(SecurityCaller(), sessionHandle));
        await Sql($"GRANT SELECT ON \"ReviewV2SessionSecrets\" TO \"review_managedsession_{id}\"");
        Assert.NotNull(await Sessions().ValidateAsync(SecurityCaller(), sessionHandle));
        Assert.NotNull(await Sessions().RevokeAsync(SecurityCaller(), sessionHandle));
        await CheckSessions(plan, false);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SbsOtherPathsFencedAndNoSecretAccess()
    {
        var plan = await SessionSetup();
        foreach (var connection in sources.Where(x => x.Key != SessionRole).Select(x => x.Value).Concat(privateSources.Values))
        {
            await using var old = new NpgsqlConnection(connection);
            await Assert.ThrowsAnyAsync<NpgsqlException>(() => old.OpenAsync());
        }
        await using var reader = new NpgsqlConnection(sources[SessionRole]);
        await reader.OpenAsync();
        foreach (var sql in new[] { "SELECT * FROM \"ReviewV2SessionSecrets\"", "SELECT * FROM \"ReviewV2ProofRoots\"",
            "SELECT * FROM \"ReviewV2SecurityWebRecords\"", "SELECT * FROM \"ReviewV2DenialEffects\"",
            "DELETE FROM \"ReviewV2Sessions\"", "UPDATE \"ReviewV2Sessions\" SET \"ValidUntil\"=now()",
            "UPDATE \"ReviewAuthorities\" SET \"Active\"=true", "UPDATE \"SourceGuards\" SET \"Withdrawn\"=false" })
        {
            await using var command = new NpgsqlCommand(sql, reader);
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync())).SqlState);
        }
        await CheckSessions(plan, false);
    }
}
