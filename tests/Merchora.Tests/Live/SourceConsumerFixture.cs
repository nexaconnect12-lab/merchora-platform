using Merchora.Application.Sources;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;
using static Merchora.Tests.OfflineReviewEligibilityTests;

namespace Merchora.Tests.Live;

public sealed partial class ReviewPersistenceDatabaseTests
{
    private string[]? consumerRetirement;

    private async Task PrepareConsumerFixture()
    {
        // This separate pre-cutover fixture needs a single bounded materialization.
        // Never reopen a retired profile or bypass quarantine on a staged schema.
        Assert.Null(consumerRetirement);
        await using var db = Owner();
        Assert.False(await db.Set<SourceManagedScopeRow>().AnyAsync());
        var retired = RetireReviews().ToList();
        retired.AddRange(await CreatePrivateAndLegacyProfiles());
        string Name(SourceStorageRole role) => new NpgsqlConnectionStringBuilder(sourceConnections[role]).Username!;
        retired.Add(Name(SourceStorageRole.AuditReader));
        foreach (var role in retired)
        {
            Assert.Contains(role, roles);
            await Sql($"ALTER ROLE \"{role}\" NOLOGIN");
        }
        retired.Add(Name(SourceStorageRole.Reader));
        retired.Add(Name(SourceStorageRole.Materializer));
        consumerRetirement = retired.ToArray();
    }

    // The delivery queue is never an authorization cache. The pre-cutover reader
    // must deny a locally withdrawn candidate even while both session files are stale.
    private async Task<bool> ConsumerEligible()
    {
        await using var db = Owner();
        if (consumerRetirement is null || await db.Set<SourceManagedScopeRow>().AnyAsync() || !await CurrentCandidate())
            return false;
        var id = sourceFixture.Request.AdmissionId;
        var row = await db.Set<SourceAdmissionRow>().SingleOrDefaultAsync(x => x.Id == id && !x.Invalidated);
        if (row is null) return false;
        var admission = SourceStorageCodec.Open<SourceAdmissionProposal>(sourceCodec, "admission/" + id.ToString("D"), row.Ciphertext);
        return admission.Bundle.Target == sourceFixture.Request.Target &&
            (await SourceStore(SourceStorageRole.Reader).ReadGuardAsync([admission.Bundle.Dependencies])).Allowed;
    }

    // The controller takes no target, URL, epoch or cohort from a caller.
    private async Task<object> ConsumerPlan(SourceApiState state, bool current)
    {
        Assert.NotNull(consumerRetirement);
        await SourceCounts(3, 1);
        var target = sourceFixture.Request.Target;
        var candidate = sourceProviderCredentials[SourceServicePurpose.Candidate];
        Assert.Equal(candidate.Actor, target.Actor);
        Assert.Equal(G(1), target.ScopeId);
        Assert.Equal(target, state.Network.LastConsent!.Target);
        Assert.Equal(SourceStorageCodec.Hash(candidate.SessionId.ToString("D")), state.Network.LastConsent.CandidateSessionDigest);
        await using var db = Owner();
        await db.Database.OpenConnectionAsync();
        var root = SourceStorageCodec.Key(state.ConsentRoot);
        var guard = await db.Set<SourceGuardRow>().AsNoTracking().SingleAsync(x => x.Key == root && x.Withdrawn);
        var tombstone = SourceStorageCodec.Open<SourceDependencySnapshot>(sourceCodec, "root/" + root, guard.Ciphertext);
        Assert.True(tombstone.Withdrawn && tombstone.Target == target && tombstone.Pin.Key == state.ConsentRoot &&
            tombstone.Pin.Revision == guard.Revision && tombstone.Pin.Epoch == guard.Epoch && tombstone.Pin.Digest == guard.Digest);
        var op = await db.Set<SourceOperationRow>().SingleAsync(x => x.Id == guard.WithdrawalOperation && x.Kind == 1);
        Assert.Equal(root, op.TargetKey);
        var member = await db.Set<SourceManifestMemberRow>().SingleAsync(x => x.OperationId == op.Id);
        Assert.Equal(sourceFixture.Request.AdmissionId, member.AdmissionId);
        Assert.Equal(0, member.Ordinal);
        Assert.True(await db.Set<SourceAuditRow>().AnyAsync(x => x.OperationId == op.Id && x.EventId == op.EventId));
        Assert.True(await db.Set<SourceReceiptRow>().AnyAsync(x => x.OperationId == op.Id && x.EventId == op.EventId));
        var original = await db.Set<SourceManifestRow>().AsNoTracking().SingleAsync(x => x.OperationId == op.Id);
        var cohort = SourceStorageCodec.Open<SourceCohortManifest>(sourceCodec, "manifest/" + op.Id.ToString("D"), original.Ciphertext);
        Assert.Equal(original.Digest, OfflineSourceWithdrawal.ManifestDigest(cohort));
        Assert.Equal(target.ScopeId, Assert.Single(cohort.Scopes));
        Assert.True(original.MemberCount == 1 && original.RootKey == root && original.RecoveryBlocked);
        if (!current)
        {
            Assert.False(await db.Set<SourceManagedScopeRow>().AnyAsync());
            var result = await SourceStore(SourceStorageRole.Materializer).MaterializeAsync(op.Id, 0, 1);
            Assert.True(result.Error is null && result.LocalMaterialized && result.RecoveryBlocked && result.Cursor == 1);
            await Cutover().StageAsync(G(1), G(9800), consumerRetirement);
        }
        var marker = await db.Set<SourceManagedScopeRow>().SingleAsync();
        Assert.True(!marker.Enabled && marker.Epoch == 1 && marker.ScopeId == G(1));
        var drained = await db.Set<SourceCutoverRoleRow>().Where(x => x.Drained).Select(x => x.RoleName).ToArrayAsync();
        Assert.True(S4Coverage.Exact(consumerRetirement, drained));
        await using var check = new NpgsqlCommand("""
            SELECT obj_description(current_schema()::regnamespace, 'pg_namespace') LIKE 'merchora-source-quarantine/1/%'
              AND NOT EXISTS (SELECT FROM pg_roles WHERE rolname = ANY(@retired)
                AND (rolcanlogin OR has_schema_privilege(oid, current_schema(), 'USAGE')))
              AND NOT EXISTS (SELECT FROM pg_stat_activity WHERE usename = ANY(@retired))
            """, (NpgsqlConnection)db.Database.GetDbConnection());
        check.Parameters.AddWithValue("retired", consumerRetirement);
        Assert.Equal(true, await check.ExecuteScalarAsync());
        var manifest = await db.Set<SourceManifestRow>().SingleAsync(x => x.OperationId == op.Id);
        Assert.True(manifest.RootKey == root && manifest.MemberCount == 1 && manifest.Cursor == 1 &&
            manifest.LocalMaterialized && manifest.RecoveryBlocked);
        Assert.True(await db.Set<SourceMaterializationRow>().AnyAsync(x => x.OperationId == op.Id && x.AdmissionId == member.AdmissionId));
        Assert.True(await db.Set<SourceAdmissionRow>().AnyAsync(x => x.Id == member.AdmissionId && x.Invalidated && x.ScopeId == target.ScopeId));
        var digest = SourceStorageCodec.Hash(Convert.ToBase64String(SourceAcquisitionWire.Encode(new
        {
            format = "owned-s6/1", op.Id, op.EventId, op.Digest, target, guard.Revision, guard.Epoch,
            root, manifest = manifest.Digest, member.AdmissionId, candidate.SessionId, candidate.Purpose,
            source = sourceFixture.IdentitySource.Id, generation = sourceFixture.IdentitySource.Generation,
            consent = sourceFixture.ConsentSource.Id, version = sourceFixture.ConsentSource.Generation
        })));
        return new { kind = "ok", digest, epoch = guard.Epoch, generation = target.Generation,
            binding = ConsentBinding(), recoveryBlocked = manifest.RecoveryBlocked, managed = marker.Enabled };
    }
}
