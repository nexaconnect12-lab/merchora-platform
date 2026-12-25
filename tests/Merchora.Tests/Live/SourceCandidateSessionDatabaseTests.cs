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
    private const ReviewStorageRole CandidateIssue = ReviewStorageRole.CandidateIssuer;
    private const ReviewStorageRole CandidateLocal = ReviewStorageRole.CandidateSession;

    private SourceBoundCandidateSessions CandidateSessions(ReviewV2PrivateCodec? key = null)
    {
        var profile = ReviewV2Profile.For(ReviewV2Purpose.CandidateAttestation);
        return new(sources[CandidateIssue], sources[CandidateLocal], G(1),
            new(Issuer, PublicIssuer, profile.Audience, profile.Client), clock, key ?? sourceCodec);
    }

    private async Task<SourceAdmissionProposal> ScsSetup(bool mismatch = false, bool limited = false)
    {
        var plans = await SeedLifecycleHistory(mismatch: mismatch, limited: limited);
        await StageSecurityReader(CandidateIssue, CandidateLocal);
        return plans.Target;
    }

    private async Task<string> ScsIssue()
    {
        var result = await CandidateSessions().IssueAsync(CbiAuthentication());
        Assert.Null(result.Error);
        return Assert.IsType<string>(result.Handle);
    }

    private async Task ScsEffects(int issued, int revoked = 0, int withdrawals = 0, int history = 1)
    {
        await using var db = Owner();
        var rows = await db.Set<ReviewV2SessionRow>().ToArrayAsync();
        Assert.Equal(issued + 3, rows.Length);
        Assert.Equal(revoked, rows.Count(x => x.Revoked));
        foreach (var row in rows)
        {
            Assert.Equal(row.Revoked ? 2 : 1, row.Epoch);
            if (row.SessionHash == Local(proposer.Actor) || row.SessionHash == Local(peer.Actor) ||
                row.SessionHash == Local(candidate.Actor, ReviewV2Purpose.CandidateAttestation))
            {
                Assert.False(row.Revoked);
                continue;
            }
            var pin = ReviewSnapshotCodec.Read<ReviewV2SessionPin>(row.PinPayload);
            Assert.Equal(ReviewV2Purpose.CandidateAttestation, pin.Purpose);
            Assert.Equal(candidate.Actor, pin.Actor);
            Assert.Equal(candidate.Id, row.EnrollmentId);
            Assert.Equal(candidate.Generation, row.Generation);
        }
        Assert.Equal(3, await db.Set<ReviewV2SessionSecretRow>().CountAsync());
        Assert.Empty(await db.Set<ReviewV2ChallengeRow>().ToArrayAsync());
        Assert.Empty(await db.Set<ReviewV2ProofRootRow>().ToArrayAsync());
        Assert.False((await Cutover().InspectAsync(G(1))).ManagedEnabled);
        await LbiCounts(history, history);
        await SourceCounts(3, withdrawals);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task ScsPrivateSiblingSessionsAndConcurrentDenial()
    {
        await ScsSetup();
        var caller = CbiAuthentication();
        var store = CandidateSessions();
        var result = await store.IssueAsync(caller);
        var handle = Assert.IsType<string>(result.Handle);
        Assert.False(System.Text.Json.JsonSerializer.Serialize(result).Contains(handle, StringComparison.Ordinal));
        var sibling = await ScsIssue();
        Assert.NotEqual(handle, sibling);
        Assert.Null(await store.ValidateAsync(caller, handle));
        var attempts = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => store.RevokeAsync(caller, handle)));
        Assert.All(attempts, x => Assert.Null(x));
        Assert.Equal(ReviewPersistenceError.Denied, await store.ValidateAsync(caller, handle));
        Assert.Null(await store.ValidateAsync(caller, sibling));
        await ScsEffects(2, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task ScsForeignActorProviderPurposeAndLegacyHash()
    {
        await ScsSetup();
        var caller = CbiAuthentication();
        var handle = await ScsIssue();
        var store = CandidateSessions();
        foreach (var foreign in new[] { caller with { Actor = proposer.Actor }, caller with { Actor = new("https://other.test", caller.Actor.Subject) },
            caller with { ProviderSessionDigest = H("other") }, caller with { Client = SecurityCaller().Client },
            caller with { Audience = SecurityCaller().Audience } })
        {
            Assert.Equal(ReviewPersistenceError.Denied, await store.ValidateAsync(foreign, handle));
            Assert.Equal(ReviewPersistenceError.Denied, await store.RevokeAsync(foreign, handle));
        }
        foreach (var invalid in new[] { Local(proposer.Actor), Local(candidate.Actor, ReviewV2Purpose.CandidateAttestation), "", H("missing") })
        {
            Assert.NotNull(await store.ValidateAsync(caller, invalid));
            Assert.NotNull(await store.RevokeAsync(caller, invalid));
        }
        await ScsEffects(1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task ScsAuthenticationAndMfaDeadlines()
    {
        await ScsSetup();
        var now = clock.GetUtcNow();
        var caller = CbiAuthentication();
        var store = CandidateSessions();
        foreach (var invalid in new[] { caller with { Assurance = "weak" }, caller with { Actor = proposer.Actor },
            caller with { ExpiresAt = now }, caller with { AuthenticatedAt = now.AddMinutes(-5) },
            caller with { IssuedAt = now.AddSeconds(1) }, caller with { Client = SecurityCaller().Client } })
            IssueFailed(await store.IssueAsync(invalid));
        var old = caller with { AuthenticatedAt = now.AddSeconds(-290) };
        var handle = Assert.IsType<string>((await store.IssueAsync(old)).Handle);
        clock.Set(now.AddSeconds(10));
        Assert.Equal(ReviewPersistenceError.Denied, await store.ValidateAsync(caller, handle));
        Assert.Null(await store.RevokeAsync(old, handle));
        await ScsEffects(1, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task ScsUnboundCandidateCannotIssue()
    {
        await ScsSetup(limited: true);
        IssueFailed(await CandidateSessions().IssueAsync(CbiAuthentication()));
        await ScsEffects(0, history: 0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task ScsUnrelatedProvenanceFailsClosed()
    {
        await ScsSetup(mismatch: true);
        IssueFailed(await CandidateSessions().IssueAsync(CbiAuthentication()));
        await ScsEffects(0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task ScsAdmissionCannotAuthorizeUnlistedActivation()
    {
        // The limited target permits MFA validation and review only. Simulate historical review.
        await SeedLifecycleHistory(limited: true);
        foreach (var action in new[] { ReviewerLifecycleAction.BindIdentity, ReviewerLifecycleAction.ValidateMfa, ReviewerLifecycleAction.Review })
            Assert.True((await LbiSend(await LbiRequest(action))).Succeeded);
        await StageSecurityReader(CandidateIssue, CandidateLocal);
        IssueFailed(await CandidateSessions().IssueAsync(CbiAuthentication()));
        await LbiCounts(3, 3);
        await SourceCounts(3, 0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task ScsCancellationReleasesSourceLocks()
    {
        var plan = await ScsSetup();
        using var cancel = new CancellationTokenSource();
        await using var blocker = await Hold("SELECT * FROM \"ReviewAuthorities\" FOR UPDATE");
        var issue = CandidateSessions().IssueAsync(CbiAuthentication(), cancel.Token);
        await WaitForLock(CandidateIssue);
        cancel.Cancel();
        IssueFailed(await issue, ReviewPersistenceError.Unavailable);
        await End(blocker);
        await ManagedWithdraw(plan);
        await ScsEffects(0, withdrawals: 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task ScsRevocationWinsWhileValidationWaits()
    {
        await ScsSetup();
        var handle = await ScsIssue();
        await using var blocker = await Hold($"UPDATE \"ReviewV2Sessions\" SET \"Revoked\"=true, \"Epoch\"=2 WHERE \"EnrollmentId\"='{candidate.Id}' AND \"SessionHash\"<>'{Local(candidate.Actor, ReviewV2Purpose.CandidateAttestation)}'");
        var validation = CandidateSessions().ValidateAsync(CbiAuthentication(), handle);
        await WaitForLock(CandidateLocal);
        await End(blocker);
        Assert.Equal(ReviewPersistenceError.Denied, await validation);
        await ScsEffects(1, 1);
    }

    private enum CandidateOperation { Issue, Validate, Revoke }

    private async Task ScsOrder(CandidateOperation op, bool withdrawalFirst)
    {
        var plan = await ScsSetup();
        var caller = CbiAuthentication();
        var store = CandidateSessions();
        var handle = op == CandidateOperation.Issue ? null : await ScsIssue();
        var withdraw = await PrepareManagedWithdrawal(plan);
        async Task<ReviewPersistenceError?> Run()
        {
            if (op == CandidateOperation.Validate) return await store.ValidateAsync(caller, handle!);
            if (op == CandidateOperation.Revoke) return await store.RevokeAsync(caller, handle!);
            var issue = await store.IssueAsync(caller);
            handle = issue.Handle;
            return issue.Error;
        }
        var role = op == CandidateOperation.Issue ? CandidateIssue : CandidateLocal;
        await using var blocker = await Hold(withdrawalFirst ?
            $"SELECT pg_advisory_xact_lock(hashtextextended('{ConsentLock(plan)}',0))" :
            op == CandidateOperation.Issue ? "SELECT * FROM \"ReviewAuthorities\" FOR UPDATE" : "SELECT * FROM \"ReviewV2Sessions\" FOR UPDATE");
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
        Assert.Equal(withdrawalFirst && op != CandidateOperation.Revoke ? ReviewPersistenceError.Denied : (ReviewPersistenceError?)null, await operation);
        if (withdrawalFirst && op == CandidateOperation.Issue) Assert.Null(handle);
        else
        {
            Assert.NotNull(handle);
            Assert.Equal(ReviewPersistenceError.Denied, await store.ValidateAsync(caller, handle));
        }
        IssueFailed(await store.IssueAsync(caller));
        await ScsEffects(handle is null ? 0 : 1, op == CandidateOperation.Revoke ? 1 : 0, 1);
    }

    [ReviewPersistenceDatabaseFact] public Task ScsWithdrawalBeforeIssue() => ScsOrder(CandidateOperation.Issue, true);
    [ReviewPersistenceDatabaseFact] public Task ScsIssueBeforeWithdrawal() => ScsOrder(CandidateOperation.Issue, false);
    [ReviewPersistenceDatabaseFact] public Task ScsWithdrawalBeforeValidation() => ScsOrder(CandidateOperation.Validate, true);
    [ReviewPersistenceDatabaseFact] public Task ScsValidationBeforeWithdrawal() => ScsOrder(CandidateOperation.Validate, false);
    [ReviewPersistenceDatabaseFact] public Task ScsWithdrawalBeforeRevoke() => ScsOrder(CandidateOperation.Revoke, true);
    [ReviewPersistenceDatabaseFact] public Task ScsRevokeBeforeWithdrawal() => ScsOrder(CandidateOperation.Revoke, false);

    [ReviewPersistenceDatabaseFact]
    public async Task ScsSourceWithdrawalAndExpiredDenial()
    {
        var plan = await ScsSetup();
        var caller = CbiAuthentication();
        var handle = await ScsIssue();
        var withdraw = await PrepareManagedWithdrawal(plan, true);
        Assert.Null((await withdraw()).Error);
        Assert.Equal(ReviewPersistenceError.Denied, await CandidateSessions().ValidateAsync(caller, handle));
        clock.Set(caller.ExpiresAt.AddSeconds(1));
        Assert.Null(await CandidateSessions().RevokeAsync(caller, handle));
        await ScsEffects(1, 1, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task ScsRecoveryFenceDeniesExceptLogout()
    {
        await ScsSetup();
        var handle = await ScsIssue();
        await Sql("UPDATE \"ReviewV2SubjectFences\" SET \"RecoveryBlocked\"=true, \"Epoch\"=\"Epoch\"+1");
        IssueFailed(await CandidateSessions().IssueAsync(CbiAuthentication()));
        Assert.NotNull(await CandidateSessions().ValidateAsync(CbiAuthentication(), handle));
        Assert.Null(await CandidateSessions().RevokeAsync(CbiAuthentication(), handle));
        await ScsEffects(1, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task ScsExpiryDuringInsertRollsBack()
    {
        var plan = await ScsSetup();
        await using var blocker = await Hold("LOCK TABLE \"ReviewV2Sessions\" IN SHARE MODE");
        var issue = CandidateSessions().IssueAsync(CbiAuthentication());
        await WaitForLock(CandidateIssue);
        clock.Set(plan.Bundle.ValidUntil);
        await End(blocker);
        IssueFailed(await issue);
        await ScsEffects(0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task ScsFailedRevocationRollsBackAndRetries()
    {
        await ScsSetup();
        var handle = await ScsIssue();
        await Sql("CREATE FUNCTION fail_candidate() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'fixture'; END $$; REVOKE ALL ON FUNCTION fail_candidate() FROM PUBLIC; CREATE TRIGGER fail_candidate AFTER UPDATE ON \"ReviewV2Sessions\" FOR EACH ROW EXECUTE FUNCTION fail_candidate()");
        Assert.Equal(ReviewPersistenceError.Unavailable, await CandidateSessions().RevokeAsync(CbiAuthentication(), handle));
        await ScsEffects(1);
        await Sql("DROP TRIGGER fail_candidate ON \"ReviewV2Sessions\"; DROP FUNCTION fail_candidate()");
        Assert.Null(await CandidateSessions().RevokeAsync(CbiAuthentication(), handle));
        await ScsEffects(1, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task ScsConcurrentLastSlot()
    {
        await ScsSetup();
        for (var i = 0; i < 18; i++) await ScsIssue();
        var attempts = await Task.WhenAll(CandidateSessions().IssueAsync(CbiAuthentication()), CandidateSessions().IssueAsync(CbiAuthentication()));
        Assert.Single(attempts, x => x.Handle is not null);
        IssueFailed(Assert.Single(attempts, x => x.Handle is null));
        await ScsEffects(19);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task ScsWrongKeyAndOvergrant()
    {
        await ScsSetup();
        var handle = await ScsIssue();
        IssueFailed(await CandidateSessions(proofCipher).IssueAsync(CbiAuthentication()), ReviewPersistenceError.Unavailable);
        Assert.NotNull(await CandidateSessions(proofCipher).RevokeAsync(CbiAuthentication(), handle));
        await Sql($"GRANT SELECT ON \"ReviewV2SessionSecrets\" TO \"review_candidatesession_{id}\"");
        Assert.NotNull(await CandidateSessions().ValidateAsync(CbiAuthentication(), handle));
        Assert.NotNull(await CandidateSessions().RevokeAsync(CbiAuthentication(), handle));
        await ScsEffects(1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task ScsNoOtherCredentialsOrProofAccess()
    {
        await ScsSetup();
        foreach (var connection in sources.Where(x => x.Key is not (CandidateIssue or CandidateLocal)).Select(x => x.Value).Concat(privateSources.Values))
        {
            await using var old = new NpgsqlConnection(connection);
            await Assert.ThrowsAnyAsync<NpgsqlException>(() => old.OpenAsync());
        }
        foreach (var role in new[] { CandidateIssue, CandidateLocal })
        {
            await using var connection = new NpgsqlConnection(sources[role]);
            await connection.OpenAsync();
            foreach (var sql in new[] { "SELECT * FROM \"ReviewV2SessionSecrets\"", "SELECT * FROM \"ReviewV2ProofRoots\"",
                "SELECT * FROM \"ReviewV2Challenges\"", "SELECT * FROM \"ReviewV2SecurityWebRecords\"", "SELECT * FROM \"ReviewV2DenialEffects\"",
                "UPDATE \"ReviewAuthorities\" SET \"Active\"=true", "UPDATE \"ReviewV2Sessions\" SET \"ValidUntil\"=now()",
                role == CandidateIssue ? "UPDATE \"ReviewV2Sessions\" SET \"Revoked\"=true" : "INSERT INTO \"ReviewV2Sessions\" DEFAULT VALUES" })
            {
                await using var command = new NpgsqlCommand(sql, connection);
                Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync())).SqlState);
            }
        }
        await ScsEffects(0);
    }
}
