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
    private string operatorHandle = null!;
    private string reviewerHandle = null!;
    private const ReviewStorageRole SlrRole = ReviewStorageRole.ManagedLifecycleReader;
    private const string ContextPath = "transition-context", ConfirmPath = "confirmation-context";
    private string OriginalPath => $"operations/{G(9901):D}";

    private async Task<(SourceAdmissionProposal Sponsor, SourceAdmissionProposal Target, SourceAdmissionProposal Reviewer)>
        SlrSetup(bool reviewed = false, bool mismatch = false, bool limited = false)
    {
        var plans = await SeedLifecycleHistory(reviewed, mismatch, limited);
        await StageSecurityReader(SlrRole, IssueRole, SessionRole);
        operatorHandle = Assert.IsType<string>((await IssuerStore().IssueAsync(SecurityCaller())).Handle);
        reviewerHandle = Assert.IsType<string>((await IssuerStore().IssueAsync(SecurityCaller(peer))).Handle);
        return plans;
    }

    private async Task<(SourceAdmissionProposal Sponsor, SourceAdmissionProposal Target, SourceAdmissionProposal Reviewer)>
        SeedLifecycleHistory(bool reviewed = false, bool mismatch = false, bool limited = false)
    {
        var sponsor = await ManagedParticipant(proposer, 10, true, true);
        var reviewer = await ManagedParticipant(peer, 11, false, true);
        await using var db = Owner();
        var authority = ReviewSnapshotCodec.Authority(await db.Set<ReviewAuthorityRow>().SingleAsync(x => x.EnrollmentId == candidate.Id));
        var target = await ManagedParticipant(authority, 12, false, !limited);
        var bundle = target.Bundle;
        var source = sourceFixture.IdentitySource;
        await LbiSetup(admitted: new(ReviewV2SourcePin.FormatVersion, source.Id, source.Generation, G(1),
            candidate.Actor, candidate.HumanReference, mismatch ? G(91) : bundle.Id, bundle.Revision, 0,
            bundle.ValidFrom, bundle.ValidUntil, false));
        // Generate historical rows before retiring all mutation and private credentials.
        if (!limited)
            Assert.True((await LbiSend(await LbiRequest(ReviewerLifecycleAction.BindIdentity, G(9901)))).Succeeded);
        if (reviewed)
        {
            Assert.True((await LbiSend(await LbiRequest(ReviewerLifecycleAction.ValidateMfa))).Succeeded);
            Assert.True((await LbiSend(await LbiRequest(ReviewerLifecycleAction.Review))).Succeeded);
        }
        return (sponsor, target, reviewer);
    }

    private async Task StageSecurityReader(params ReviewStorageRole[] retained)
    {
        var retired = sources.Where(x => !retained.Contains(x.Key)).Select(x => x.Value).Concat(privateSources.Values)
            .Concat(sourceConnections.Where(x => x.Key != SourceStorageRole.Withdrawal).Select(x => x.Value))
            .Select(x => new NpgsqlConnectionStringBuilder(x).Username!);
        await Cutover().StageAsync(G(1), G(9800), retired);
        Assert.False((await Cutover().InspectAsync(G(1))).ManagedEnabled);
    }

    private Task<ReviewV2LifecycleReadResult> SlrRead(string path, ReviewAuthority? actor = null,
        Func<CancellationToken, Task>? barrier = null, string? session = null, ReviewV2PrivateCodec? key = null,
        ReviewV2CallerFacts? caller = null)
    {
        var profile = ReviewV2Profile.For(ReviewV2Purpose.SecurityManagement);
        var reader = new SourceBoundLifecycleReads(sources[SlrRole], G(1),
            new(Issuer, PublicIssuer, profile.Audience, profile.Client), clock, key ?? sourceCodec, barrier);
        Assert.True(ReviewV2Wire.TryRoute("GET", $"/api/admin/v2/reviewer-enrollments/{candidate.Id:D}/{path}", out var route));
        return reader.ReadAsync(route!, caller ?? SecurityCaller(actor), session ?? (actor == peer ? reviewerHandle : operatorHandle));
    }

    private static void SlrClosed(ReviewV2LifecycleReadResult result)
    {
        Assert.NotNull(result.Error);
        Assert.Null(result.Confirmation);
        Assert.Null(result.Context);
        Assert.Null(result.Receipt);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SlrMinimalMatchingContextsAndOriginalReceipt()
    {
        await SlrSetup(true);
        var view = Assert.IsType<ReviewV2LifecycleView>((await SlrRead(ContextPath)).Context);
        Assert.Contains(ReviewerLifecycleAction.Activate, view.Actions);
        var confirmation = Assert.IsType<ReviewV2SecurityConfirmation>((await SlrRead(ConfirmPath)).Confirmation);
        Assert.Equal(view.AuthorityBindingDigest, confirmation.AuthorityBindingDigest);
        Assert.Equal(3, confirmation.Revision);
        var original = Assert.IsType<ReviewV2LifecycleOriginal>((await SlrRead(OriginalPath)).Receipt);
        Assert.Equal(G(9901), original.OperationId);
        Assert.Equal(1, original.Revision);
        await LbiCounts(3, 3);
        await SourceCounts(3, 0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SlrAdmissionLimitsActions()
    {
        await SlrSetup(limited: true);
        Assert.Empty(Assert.IsType<ReviewV2LifecycleView>((await SlrRead(ContextPath)).Context).Actions);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SlrMissingAndForeignOperation()
    {
        await SlrSetup();
        Assert.NotNull((await SlrRead(ContextPath, peer)).Context);
        SlrClosed(await SlrRead(OriginalPath, peer));
        SlrClosed(await SlrRead($"operations/{G(9999):D}"));
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SlrSessionAndPurposeIsolation()
    {
        await SlrSetup();
        SlrClosed(await SlrRead(ContextPath, session: Local(peer.Actor)));
        SlrClosed(await SlrRead(ConfirmPath, caller: V2Caller()));
        SlrClosed(await SlrRead(OriginalPath, caller: SecurityCaller() with { SessionDigest = H("foreign") }));
        SlrClosed(await SlrRead(ContextPath, key: proofCipher));
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SlrUnrelatedProvenanceCannotAdoptHistory()
    {
        await SlrSetup(mismatch: true);
        foreach (var path in new[] { ContextPath, ConfirmPath, OriginalPath }) SlrClosed(await SlrRead(path));
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SlrExpiryBeforeFinalSnapshot()
    {
        var plans = await SlrSetup();
        var caller = SecurityCaller();
        SlrClosed(await SlrRead(ConfirmPath, caller: caller, barrier: _ =>
        {
            clock.Set(plans.Target.Bundle.ValidUntil);
            return Task.CompletedTask;
        }));
        Assert.Equal(plans.Target.Bundle.ValidUntil, clock.GetUtcNow());
        Assert.True(clock.GetUtcNow() < caller.ExpiresAt);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SlrSourceWithdrawalBeforeReceipt()
    {
        var plans = await SlrSetup();
        Assert.NotNull((await SlrRead(OriginalPath)).Receipt);
        var withdraw = await PrepareManagedWithdrawal(plans.Target, true);
        Assert.Null((await withdraw()).Error);
        SlrClosed(await SlrRead(OriginalPath));
        await LbiCounts(1, 1);
    }

    private string[] LifecyclePaths => [ContextPath, ConfirmPath, OriginalPath];

    [ReviewPersistenceDatabaseFact]
    public async Task SlrRejectsLegacyAndStoredSessionDigestsOnEveryProjection()
    {
        var plans = await SlrSetup();
        var digest = SourceBoundSecuritySessions.LocalDigest(plans.Sponsor.Bundle.Dependencies, operatorHandle);
        foreach (var path in LifecyclePaths)
        {
            Assert.Null((await SlrRead(path)).Error);
            foreach (var invalid in new[] { Local(proposer.Actor), digest, reviewerHandle, H("unknown"), "" })
                SlrClosed(await SlrRead(path, session: invalid));
        }
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SlrIssuedSessionsDoNotExposePrivateBindingsOrWriteHistory()
    {
        var plans = await SlrSetup(true);
        var digest = SourceBoundSecuritySessions.LocalDigest(plans.Sponsor.Bundle.Dependencies, operatorHandle);
        await using var db = Owner();
        var before = await db.Set<ReviewV2SessionRow>().AsNoTracking().OrderBy(x => x.SessionHash).ToArrayAsync();
        Assert.Equal(5, before.Length);
        foreach (var path in LifecyclePaths)
        {
            var result = await SlrRead(path);
            Assert.Null(result.Error);
            var json = System.Text.Json.JsonSerializer.Serialize(result);
            foreach (var value in new[] { operatorHandle, reviewerHandle, digest, SecurityCaller().SessionDigest,
                plans.Sponsor.Bundle.Digest, plans.Target.Bundle.Digest, proposer.Actor.Subject, candidate.Actor.Subject })
                Assert.False(json.Contains(value, StringComparison.Ordinal));
        }
        var after = await db.Set<ReviewV2SessionRow>().AsNoTracking().OrderBy(x => x.SessionHash).ToArrayAsync();
        Assert.True(System.Text.Json.JsonSerializer.Serialize(before) == System.Text.Json.JsonSerializer.Serialize(after));
        Assert.Equal(3, await db.Set<ReviewV2SessionSecretRow>().CountAsync());
        await LbiCounts(3, 3);
        await SourceCounts(3, 0);
    }

    private async Task SlrRevokeBeforeRelease(string path)
    {
        await SlrSetup();
        var sibling = Assert.IsType<string>((await IssuerStore().IssueAsync(SecurityCaller())).Handle);
        var calls = 0;
        SlrClosed(await SlrRead(path, barrier: async ct =>
        {
            calls++;
            Assert.Null(await Sessions().RevokeAsync(SecurityCaller(), operatorHandle, ct));
        }));
        Assert.Equal(1, calls);
        foreach (var route in LifecyclePaths)
        {
            SlrClosed(await SlrRead(route));
            Assert.Null((await SlrRead(route, session: sibling)).Error);
        }
        await LbiCounts(1, 1);
    }

    [ReviewPersistenceDatabaseFact] public Task SlrIssuedRevocationDuringContext() => SlrRevokeBeforeRelease(ContextPath);
    [ReviewPersistenceDatabaseFact] public Task SlrIssuedRevocationDuringConfirmation() => SlrRevokeBeforeRelease(ConfirmPath);

    [ReviewPersistenceDatabaseFact]
    public async Task SlrIssuedDeadlineWinsOverFreshCaller()
    {
        await SlrSetup();
        var fresh = SecurityCaller();
        var shortCaller = fresh with { ExpiresAt = clock.GetUtcNow().AddSeconds(10) };
        var handle = Assert.IsType<string>((await IssuerStore().IssueAsync(shortCaller)).Handle);
        SlrClosed(await SlrRead(OriginalPath, session: handle, caller: fresh, barrier: _ =>
        {
            clock.Set(shortCaller.ExpiresAt);
            return Task.CompletedTask;
        }));
        Assert.Equal(shortCaller.ExpiresAt, clock.GetUtcNow());
        foreach (var path in LifecyclePaths)
        {
            SlrClosed(await SlrRead(path, session: handle));
            Assert.Null((await SlrRead(path)).Error);
        }
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SlrChangedSessionEpochWithoutRevocationDenies()
    {
        var plans = await SlrSetup();
        var hash = SourceBoundSecuritySessions.LocalDigest(plans.Sponsor.Bundle.Dependencies, operatorHandle);
        SlrClosed(await SlrRead(ContextPath, barrier: _ =>
            Sql($"UPDATE \"ReviewV2Sessions\" SET \"Epoch\"=2 WHERE \"SessionHash\"='{hash}'")));
        Assert.Equal(ReviewPersistenceError.Denied, await Sessions().ValidateAsync(SecurityCaller(), operatorHandle));
        foreach (var path in LifecyclePaths) SlrClosed(await SlrRead(path));
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SlrAuthorityLossDuringIssuedConfirmation()
    {
        await SlrSetup();
        SlrClosed(await SlrRead(ConfirmPath, barrier: _ =>
            Sql($"UPDATE \"ReviewAuthorities\" SET \"Active\"=false WHERE \"Subject\"='{proposer.Actor.Subject}'")));
        Assert.Equal(ReviewPersistenceError.Denied, await Sessions().ValidateAsync(SecurityCaller(), operatorHandle));
        foreach (var path in LifecyclePaths) SlrClosed(await SlrRead(path));
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SlrIssuedCallerMustRemainFreshAndPurposeBound()
    {
        await SlrSetup();
        var caller = SecurityCaller();
        foreach (var invalid in new[] { caller with { Assurance = "weak" }, caller with { Roles = V2Caller().Roles },
            caller with { ExpiresAt = clock.GetUtcNow() }, caller with { SessionDigest = H("wrong-provider") },
            caller with { Client = "foreign" }, caller with { Audience = "foreign" } })
            foreach (var path in LifecyclePaths) SlrClosed(await SlrRead(path, caller: invalid));
    }

    private async Task SlrRace(string path, int participant)
    {
        var plans = await SlrSetup(true);
        var plan = new[] { plans.Sponsor, plans.Target, plans.Reviewer }[participant];
        var calls = 0;
        SlrClosed(await SlrRead(path, barrier: async _ => { calls++; await ManagedWithdraw(plan); }));
        Assert.Equal(1, calls);
        foreach (var route in new[] { ContextPath, ConfirmPath, OriginalPath }) SlrClosed(await SlrRead(route));
        await SourceCounts(3, 1);
        await LbiCounts(3, 3);
    }

    [ReviewPersistenceDatabaseFact] public Task SlrOperatorWithdrawnDuringContext() => SlrRace(ContextPath, 0);
    [ReviewPersistenceDatabaseFact] public Task SlrTargetWithdrawnDuringConfirmation() => SlrRace(ConfirmPath, 1);
    [ReviewPersistenceDatabaseFact] public Task SlrReviewerWithdrawnDuringReceipt() => SlrRace(OriginalPath, 2);

    [ReviewPersistenceDatabaseFact]
    public async Task SlrSeparateProposerWithdrawal()
    {
        var plans = await SlrSetup();
        Assert.NotNull((await SlrRead(ConfirmPath, peer)).Confirmation);
        await ManagedWithdraw(plans.Sponsor);
        SlrClosed(await SlrRead(ConfirmPath, peer));
        SlrClosed(await SlrRead(ContextPath, peer));
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SlrSessionRevocationDuringReceipt()
    {
        await SlrSetup();
        Assert.NotNull((await SlrRead(OriginalPath)).Receipt);
        SlrClosed(await SlrRead(OriginalPath, barrier: async ct =>
            Assert.Null(await Sessions().RevokeAsync(SecurityCaller(), operatorHandle, ct))));
        Assert.Equal(ReviewPersistenceError.Denied, await Sessions().ValidateAsync(SecurityCaller(), operatorHandle));
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SlrFencesAndSelectOnly()
    {
        await SlrSetup();
        foreach (var connection in sources.Where(x => x.Key is not (SlrRole or IssueRole or SessionRole)).Select(x => x.Value).Concat(privateSources.Values))
        {
            await using var old = new NpgsqlConnection(connection);
            await Assert.ThrowsAnyAsync<NpgsqlException>(() => old.OpenAsync());
        }
        await using var reader = new NpgsqlConnection(sources[SlrRole]);
        await reader.OpenAsync();
        foreach (var sql in new[] { "SELECT * FROM \"ReviewAudit\"", "SELECT * FROM \"ReviewV2SessionSecrets\"",
            "SELECT * FROM \"ReviewV2ProofRoots\"", "DELETE FROM \"ReviewV2LifecycleReceipts\"", "UPDATE \"ReviewV2Sessions\" SET \"Revoked\"=true" })
        {
            await using var command = new NpgsqlCommand(sql, reader);
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync())).SqlState);
        }
        await LbiCounts(1, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SlrOvergrantFailsClosed()
    {
        await SlrSetup();
        var roleName = new NpgsqlConnectionStringBuilder(sources[SlrRole]).Username;
        await Sql($"GRANT SELECT ON \"ReviewAudit\" TO \"{roleName}\"");
        SlrClosed(await SlrRead(ContextPath));
    }
}
