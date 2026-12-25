using System.Security.Cryptography;
using Merchora.Application.Sources;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;

namespace Merchora.Tests.Live;

public sealed partial class ReviewPersistenceDatabaseTests
{
    private Guid acquisitionPermit;
    private async Task<GeneratedSourceFixture> AcquisitionSetup()
    {
        var network = await GeneratedSourceFixture.StartAsync();
        try
        {
            await SourceSetup(network.Facts, false);
            acquisitionPermit = Guid.NewGuid();
            var permit = new SourceAcquisitionPermit(sourceCaller, sourceFixture.Request, sourceFixture.IdentitySource.Id, sourceFixture.IdentitySource.Generation,
                sourceFixture.ConsentSource.Id, sourceFixture.ConsentSource.Generation, sourceFixture.Policy.Id, sourceFixture.Policy.Version,
                clock.GetUtcNow().AddSeconds(-1), clock.GetUtcNow().AddMinutes(5));
            await using var db = Owner(); db.Add(SourceStorageCodec.Trust(sourceCodec, PostgresSourceStore.AcquisitionPermitKey(acquisitionPermit), 3, permit)); await db.SaveChangesAsync();
            return network;
        }
        catch { await network.DisposeAsync(); throw; }
    }
    private async Task<Guid> Prepared()
    {
        var id = Guid.NewGuid(); var result = await SourceStore(SourceStorageRole.Acquisition).PrepareAcquisitionAsync(sourceCaller, acquisitionPermit, id);
        Assert.Null(result.Error); Assert.Equal(id, result.Proposal!.Id); return id;
    }
    private Task<SourceOutcome<SourceAcquisitionHandle>> Acquire(Guid id, GeneratedSourceFixture fixture, SourceStoreCaller? caller = null, GeneratedSourceNetwork? network = null) =>
        SourceStore(SourceStorageRole.Acquisition).AcquireAsync(caller ?? sourceCaller, id, network ?? fixture.Network);
    private async Task NoAcquired()
    {
        await using var db = Owner(); Assert.Empty(await db.Set<SourceAcquisitionEvidenceRow>().ToArrayAsync()); Assert.Empty(await db.Set<SourceAcquisitionRow>().ToArrayAsync()); await SourceCounts(0, 0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SaiGeneratedIndependentMtlsAssertionsAdmitAndReplayAcrossAdapterRestart()
    {
        await using var f = await AcquisitionSetup(); var id = await Prepared(); Assert.Null((await Acquire(id, f)).Error);
        var result = await SourceStore(SourceStorageRole.Admission).AdmitAcquiredAsync(sourceCaller, id); Assert.Null(result.Error);
        Assert.True((await SourceStore(SourceStorageRole.Admission).AdmitAcquiredAsync(sourceCaller, id)).Replayed);
        Assert.True((await Acquire(id, f)).Replayed); Assert.Equal(1, f.IdentityRequests); Assert.Equal(1, f.ConsentRequests);
        Assert.True((await SourceStore(SourceStorageRole.Reader).ReadGuardAsync([result.Admission!.Bundle.Dependencies])).Allowed);
        await using var db = Owner(); var saved = await db.Set<SourceAcquisitionEvidenceRow>().SingleAsync();
        var evidence = SourceStorageCodec.Open<SourceAcquisitionEvidence>(sourceCodec, "acquire-evidence/" + id.ToString("D"), saved.Ciphertext);
        Assert.NotEqual(evidence.IdentityProvenance.KeyDigest, evidence.ConsentProvenance.KeyDigest);
        Assert.Equal(f.IdentityProfile.ServerCertificateSha256, evidence.IdentityProvenance.CertificateSha256);
        Assert.Equal(clock.GetUtcNow(), evidence.IdentityProvenance.VerifiedAt);
        foreach (var text in new[] { saved.Ciphertext, (await db.Set<SourceAcquisitionRequestRow>().SingleAsync()).Ciphertext })
        { Assert.DoesNotContain("generated-person", text); Assert.DoesNotContain("identity.test", text); Assert.DoesNotContain(SourceAcquisitionWire.TokenType, text); }
        await SourceCounts(1, 0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SaiConcurrentPreparationKeepsOneNonceAndExactOwnerSession()
    {
        await using var f = await AcquisitionSetup(); var id = Guid.NewGuid();
        var result = await Task.WhenAll(SourceStore(SourceStorageRole.Acquisition).PrepareAcquisitionAsync(sourceCaller, acquisitionPermit, id),
            SourceStore(SourceStorageRole.Acquisition).PrepareAcquisitionAsync(sourceCaller, acquisitionPermit, id));
        Assert.All(result, r => Assert.Null(r.Error)); Assert.Single(result, r => r.Replayed);
        await using var db = Owner(); Assert.Single(await db.Set<SourceAcquisitionRequestRow>().ToArrayAsync());
        Assert.NotNull((await SourceStore(SourceStorageRole.Acquisition).PrepareAcquisitionAsync(sourceCaller with { SessionDigest = new('1', 64) }, acquisitionPermit, id)).Error);
        await NoAcquired();
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SaiConcurrentSignedDeliveryHasOneImmutablePair()
    {
        await using var f = await AcquisitionSetup(); var id = await Prepared(); var results = await Task.WhenAll(Acquire(id, f), Acquire(id, f));
        Assert.All(results, r => Assert.Null(r.Error)); Assert.Single(results, r => r.Replayed);
        await using var db = Owner(); Assert.Single(await db.Set<SourceAcquisitionEvidenceRow>().ToArrayAsync()); Assert.Single(await db.Set<SourceAcquisitionRow>().ToArrayAsync());
        Assert.Null((await SourceStore(SourceStorageRole.Admission).AdmitAcquiredAsync(sourceCaller, id)).Error); await SourceCounts(1, 0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SaiInvalidSignaturePurposeMetadataBindingAndConsentNeverPersist()
    {
        await using var f = await AcquisitionSetup(); var id = await Prepared();
        foreach (var fault in new[] { "signature", "algorithm", "purpose", "kid", "service", "audience", "duplicate", "metadata", "nonce", "target", "generation", "consent", "policy", "redirect", "oversize" })
        { f.Fault = fault; Assert.NotNull((await Acquire(id, f)).Error); await NoAcquired(); }
        f.Fault = null; Assert.Null((await Acquire(id, f)).Error); Assert.Null((await SourceStore(SourceStorageRole.Admission).AdmitAcquiredAsync(sourceCaller, id)).Error); await SourceCounts(1, 0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SaiPinnedTlsAndClientCertificateAreIndependentFromSigningKey()
    {
        await using var f = await AcquisitionSetup(); var id = await Prepared();
        using var wrong = ReviewV2SecurityFactory.Certificate("merchora-source-client-" + Guid.NewGuid().ToString("N"), true);
        using (var client = new GeneratedSourceNetwork([f.IdentityProfile, f.ConsentProfile], wrong)) Assert.NotNull((await Acquire(id, f, network: client)).Error);
        using (var pin = new GeneratedSourceNetwork([f.IdentityProfile with { ServerCertificateSha256 = new('0', 64) }, f.ConsentProfile], f.Client)) Assert.NotNull((await Acquire(id, f, network: pin)).Error);
        using var key = RSA.Create(2048);
        using (var signer = new GeneratedSourceNetwork([f.IdentityProfile with { PublicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()) }, f.ConsentProfile], f.Client)) Assert.NotNull((await Acquire(id, f, network: signer)).Error);
        Assert.Equal(0, f.IdentityRequests); await NoAcquired();
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SaiForeignActorSessionPermitAndRolesCannotAcquireOrReadFacts()
    {
        await using var f = await AcquisitionSetup(); var id = await Prepared();
        foreach (var caller in new[] { sourceCaller with { Actor = new(sourceCaller.Actor.Issuer, "foreign") }, sourceCaller with { SessionDigest = new('0', 64) },
            sourceCaller with { Human = sourceFixture.Request.Target.Human } })
        { Assert.NotNull((await Acquire(id, f, caller)).Error); Assert.NotNull((await SourceStore(SourceStorageRole.Admission).AdmitAcquiredAsync(caller, id)).Error); }
        Assert.NotNull((await SourceStore(SourceStorageRole.Acquisition).PrepareAcquisitionAsync(sourceCaller, Guid.NewGuid(), Guid.NewGuid())).Error);
        Assert.NotNull((await SourceStore(SourceStorageRole.Reader).AcquireAsync(sourceCaller, id, f.Network)).Error);
        Assert.Equal(0, f.IdentityRequests); await NoAcquired();
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SaiAuditedSourceWithdrawalDuringHttpPreventsLatePersistenceWithoutHoldingDatabaseLocks()
    {
        await using var f = await AcquisitionSetup(); var id = await Prepared();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        f.BeforeConsent = async () => { entered.TrySetResult(); await release.Task.WaitAsync(TimeSpan.FromSeconds(10)); };
        var work = Acquire(id, f); await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        try
        {
            var permit = await SourceSelfPermit(); var request = await SourceRequest(sourceFixture.Plan(), permit, SourceDependencyKind.Source);
            Assert.Null((await SourceStore(SourceStorageRole.Withdrawal).WithdrawAsync(SourcePrincipal(permit), permit.ApprovalId, request)).Error);
        }
        finally { release.TrySetResult(); }
        Assert.NotNull((await work).Error); await using var db = Owner(); Assert.Empty(await db.Set<SourceAcquisitionEvidenceRow>().ToArrayAsync()); Assert.Empty(await db.Set<SourceAcquisitionRow>().ToArrayAsync()); await SourceCounts(0, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SaiExpiryDuringHttpCannotRefreshOriginalObservationOrAcquisition()
    {
        await using var f = await AcquisitionSetup(); var id = await Prepared(); f.BeforeConsent = () => { clock.Set(OfflineSourceAdmissionTests.Now.AddSeconds(120)); return Task.CompletedTask; };
        Assert.NotNull((await Acquire(id, f)).Error); await NoAcquired();
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SaiPreparationResamplesAuthorityAfterObservedGuardWait()
    {
        await using var f = await AcquisitionSetup(); var key = SourceStorageCodec.Key(new(SourceDependencyKind.Source, sourceFixture.IdentitySource.Id, sourceFixture.IdentitySource.Generation));
        await using var blocker = await Hold($"SELECT * FROM \"SourceGuards\" WHERE \"Key\"='{key}' FOR UPDATE");
        var work = SourceStore(SourceStorageRole.Acquisition).PrepareAcquisitionAsync(sourceCaller, acquisitionPermit, Guid.NewGuid()); await SourceWait(SourceStorageRole.Acquisition);
        clock.Set(OfflineSourceAdmissionTests.Now.AddMinutes(5)); await End(blocker); Assert.NotNull((await work).Error);
        await using var db = Owner(); Assert.Empty(await db.Set<SourceAcquisitionRequestRow>().ToArrayAsync()); await NoAcquired();
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SaiEvidenceFailureRollsBackAcquisitionAndExactRequestCanRetry()
    {
        await using var f = await AcquisitionSetup(); var id = await Prepared();
        await Sql("CREATE FUNCTION acquire_fail() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'fixture'; END $$; REVOKE ALL ON FUNCTION acquire_fail() FROM PUBLIC; CREATE TRIGGER acquire_fail BEFORE INSERT ON \"SourceAcquisitionEvidence\" FOR EACH ROW EXECUTE FUNCTION acquire_fail()");
        Assert.NotNull((await Acquire(id, f)).Error); await NoAcquired(); await Sql("DROP TRIGGER acquire_fail ON \"SourceAcquisitionEvidence\"; DROP FUNCTION acquire_fail()");
        Assert.Null((await Acquire(id, f)).Error); Assert.Null((await SourceStore(SourceStorageRole.Admission).AdmitAcquiredAsync(sourceCaller, id)).Error); await SourceCounts(1, 0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SaiAdmissionAuditFailureRetainsVerifiedPairWithoutConsumption()
    {
        await using var f = await AcquisitionSetup(); var id = await Prepared(); Assert.Null((await Acquire(id, f)).Error);
        await Sql("CREATE FUNCTION acquire_fail() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'fixture'; END $$; REVOKE ALL ON FUNCTION acquire_fail() FROM PUBLIC; CREATE TRIGGER acquire_fail BEFORE INSERT ON \"SourceAudit\" FOR EACH ROW EXECUTE FUNCTION acquire_fail()");
        Assert.NotNull((await SourceStore(SourceStorageRole.Admission).AdmitAcquiredAsync(sourceCaller, id)).Error);
        await using (var db = Owner()) { Assert.Null((await db.Set<SourceAcquisitionRow>().SingleAsync()).ConsumedBy); Assert.Single(await db.Set<SourceAcquisitionEvidenceRow>().ToArrayAsync()); }
        await SourceCounts(0, 0); await Sql("DROP TRIGGER acquire_fail ON \"SourceAudit\"; DROP FUNCTION acquire_fail()");
        Assert.Null((await SourceStore(SourceStorageRole.Admission).AdmitAcquiredAsync(sourceCaller, id)).Error); Assert.Equal(1, f.IdentityRequests); await SourceCounts(1, 0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SaiAdmissionCannotReplaceVerifiedFactsOrSelectedOperation()
    {
        await using var f = await AcquisitionSetup(); var id = await Prepared(); Assert.Null((await Acquire(id, f)).Error);
        var identity = f.LastIdentity!; var consent = f.LastConsent!;
        Assert.NotNull((await SourceStore(SourceStorageRole.Admission).AdmitAsync(sourceCaller, sourceFixture.Request, id,
            identity with { ProvenanceId = Guid.NewGuid() }, consent)).Error);
        Assert.NotNull((await SourceStore(SourceStorageRole.Admission).AdmitAsync(sourceCaller, sourceFixture.Request with { OperationId = Guid.NewGuid() }, id, identity, consent)).Error);
        await SourceCounts(0, 0); Assert.Null((await SourceStore(SourceStorageRole.Admission).AdmitAcquiredAsync(sourceCaller, id)).Error); await SourceCounts(1, 0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SaiPopulatedRequestDowngradeAndProvenanceRewriteAreRefused()
    {
        await using var f = await AcquisitionSetup(); var id = await Prepared(); Assert.Null((await Acquire(id, f)).Error);
        await using var db = Owner(); Assert.Equal(PostgresErrorCodes.CheckViolation, (await Assert.ThrowsAsync<PostgresException>(() => db.GetService<IMigrator>().MigrateAsync("20261219015433_SourceAdmissionPersistence"))).SqlState);
        await Assert.ThrowsAsync<PostgresException>(() => Sql("UPDATE \"SourceAcquisitionEvidence\" SET \"Ciphertext\"=repeat('x',80)"));
        await Assert.ThrowsAsync<PostgresException>(() => Sql("DELETE FROM \"SourceAcquisitionRequests\"")); Assert.False(db.Database.HasPendingModelChanges()); await SourceCounts(0, 0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SaiEmptyAcquisitionMigrationCyclePreservesPriorBusinessHistory()
    {
        var before = await BusinessSnapshot(); await using var db = Owner(); await db.GetService<IMigrator>().MigrateAsync("20261219015433_SourceAdmissionPersistence"); await db.Database.MigrateAsync();
        Assert.Equal(before, await BusinessSnapshot()); Assert.False(db.Database.HasPendingModelChanges());
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SaiAcquisitionRoleCannotCreateTrustGrantsOrHistoryAndOvergrantFailsClosed()
    {
        await using var f = await AcquisitionSetup(); var name = "source_acquisition_" + id;
        await using var conn = new NpgsqlConnection(sourceConnections[SourceStorageRole.Acquisition]); await conn.OpenAsync();
        foreach (var sql in new[] { "DELETE FROM \"SourceAcquisitions\"", "UPDATE \"SourceTrustRecords\" SET \"Kind\"=0", "SELECT * FROM \"ReviewEnrollments\"", "SELECT * FROM \"SourceAudit\"", "UPDATE \"SourceGuards\" SET \"Epoch\"=0" })
        { await using var command = new NpgsqlCommand(sql, conn); Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync())).SqlState); }
        await Sql($"GRANT SELECT ON \"SourceAudit\" TO \"{name}\"");
        Assert.NotNull((await SourceStore(SourceStorageRole.Acquisition).PrepareAcquisitionAsync(sourceCaller, acquisitionPermit, Guid.NewGuid())).Error);
        await Sql($"REVOKE SELECT ON \"SourceAudit\" FROM \"{name}\"; REVOKE SELECT ON \"SourceGuards\" FROM \"{name}\"");
        Assert.NotNull((await SourceStore(SourceStorageRole.Acquisition).PrepareAcquisitionAsync(sourceCaller, acquisitionPermit, Guid.NewGuid())).Error); await NoAcquired();
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SaiRawAcquisitionWithoutVerifiedEvidenceCannotCommit()
    {
        await using var f = await AcquisitionSetup(); var id = await Prepared();
        await using var db = Owner(); var pending = SourceStorageCodec.Open<SourceAcquisitionPending>(sourceCodec, "acquire-request/" + id.ToString("D"), (await db.Set<SourceAcquisitionRequestRow>().SingleAsync()).Ciphertext);
        db.Add(new SourceAcquisitionRow { Id = id, ActorHash = SourceStorageCodec.ActorHash(sourceCaller.Actor), Ciphertext = SourceStorageCodec.Seal(sourceCodec, "acquisition/" + id.ToString("D"), pending.Challenge.Acquisition) });
        Assert.Equal(PostgresErrorCodes.CheckViolation, (await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync())).InnerException is PostgresException e ? e.SqlState : ""); await NoAcquired();
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SaiRetainedRequestBudgetDeniesExpansionButPreservesExactPreparationReplay()
    {
        await using var f = await AcquisitionSetup(); var first = await Prepared(); for (var n = 1; n < 20; n++) await Prepared();
        Assert.NotNull((await SourceStore(SourceStorageRole.Acquisition).PrepareAcquisitionAsync(sourceCaller, acquisitionPermit, Guid.NewGuid())).Error);
        Assert.True((await SourceStore(SourceStorageRole.Acquisition).PrepareAcquisitionAsync(sourceCaller, acquisitionPermit, first)).Replayed);
        await using var db = Owner(); Assert.Equal(20, await db.Set<SourceAcquisitionRequestRow>().CountAsync()); await NoAcquired();
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SaiWrongEncryptionKeyAndLegacyFixtureCannotEnterAcquiredAdmission()
    {
        await using var f = await AcquisitionSetup(); var id = await Prepared();
        Assert.NotNull((await SourceStore(SourceStorageRole.Acquisition, new(RandomNumberGenerator.GetBytes(32), "session")).AcquireAsync(sourceCaller, id, f.Network)).Error);
        Assert.NotNull((await SourceStore(SourceStorageRole.Admission).AdmitAcquiredAsync(sourceCaller, sourceFixture.Acquisition.Id)).Error); await NoAcquired();
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SaiAuditedWithdrawalDeniesVerifiedAcquisitionAndOriginalAdmissionReplay()
    {
        await using var f = await AcquisitionSetup(); var id = await Prepared(); Assert.Null((await Acquire(id, f)).Error);
        var admitted = await SourceStore(SourceStorageRole.Admission).AdmitAcquiredAsync(sourceCaller, id); Assert.Null(admitted.Error);
        var permit = await SourceSelfPermit(); var request = await SourceRequest(admitted.Admission!, permit, SourceDependencyKind.Source);
        Assert.Null((await SourceStore(SourceStorageRole.Withdrawal).WithdrawAsync(SourcePrincipal(permit), permit.ApprovalId, request)).Error);
        Assert.NotNull((await Acquire(id, f)).Error); Assert.NotNull((await SourceStore(SourceStorageRole.Admission).AdmitAcquiredAsync(sourceCaller, id)).Error);
        Assert.Equal(1, f.IdentityRequests); await SourceCounts(1, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SaiCancelledSourceHttpCreatesNoPartialPairAndSameRequestCanRetry()
    {
        await using var f = await AcquisitionSetup(); var id = await Prepared();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        f.BeforeConsent = async () => { entered.TrySetResult(); await release.Task.WaitAsync(TimeSpan.FromSeconds(10)); };
        using var cancellation = new CancellationTokenSource();
        var work = SourceStore(SourceStorageRole.Acquisition).AcquireAsync(sourceCaller, id, f.Network, cancellation.Token);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10)); cancellation.Cancel();
        try { Assert.NotNull((await work).Error); await NoAcquired(); } finally { release.TrySetResult(); }
        f.BeforeConsent = null; Assert.Null((await Acquire(id, f)).Error);
        Assert.Null((await SourceStore(SourceStorageRole.Admission).AdmitAcquiredAsync(sourceCaller, id)).Error); await SourceCounts(1, 0);
    }
}
