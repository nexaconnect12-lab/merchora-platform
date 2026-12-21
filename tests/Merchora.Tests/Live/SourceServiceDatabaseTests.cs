using System.Collections.Immutable;
using System.Net;
using System.Text;
using System.Text.Json;
using Merchora.Api;
using Merchora.Application;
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
    private sealed class SourceApiState(GeneratedSourceFixture network, SourceServiceFactory host) : IAsyncDisposable
    {
        internal readonly GeneratedSourceFixture Network = network;
        internal readonly SourceServiceFactory Host = host;
        internal Guid RequestId = Guid.NewGuid(), CandidatePermit, SourcePermit, IncidentPermit;
        internal SourceDependencyKey ConsentRoot = null!, SourceRoot = null!;
        public async ValueTask DisposeAsync() { try { await Host.DisposeAsync(); } finally { await Network.DisposeAsync(); } }
    }
    private async Task<SourceApiState> SourceApiSetup(bool admitted = true, bool sweep = false)
    {
        string Issuer(SourceServicePurpose purpose) => sourceProviderNetwork?.Profiles.Single(p=>p.Purpose==purpose).Issuer??SourceServiceFactory.Issuer(id, purpose);
        var network = await GeneratedSourceFixture.StartAsync(f =>
        {
            if (sweep) f.Rebase(Now);
            if (sourceProviderNetwork?.Informed == true) ApplyConsentPolicy(f);
            if(sourceProviderNetwork is not null)f.Rebase(sourceProviderNetwork.Epoch);
            var target = f.Request.Target with { Actor = new(Issuer(SourceServicePurpose.Candidate), f.Request.Target.Actor.Subject) };
            if(sourceProviderNetwork is not null)target=target with{Actor=sourceProviderCredentials[SourceServicePurpose.Candidate].Actor};
            var issuers = new[] { Issuer(SourceServicePurpose.Candidate), Issuer(SourceServicePurpose.Operator), Issuer(SourceServicePurpose.Incident), f.Request.Target.Actor.Issuer }.ToImmutableArray();
            if (sweep) issuers = issuers.Add(OfflineReviewEligibilityTests.Issuer);
            SourceEnrollment Source(SourceEnrollment source) => source with { TargetIssuers = issuers, Approval = source.Approval with { TargetIssuers = issuers, Service = sourceProviderNetwork is not null&&source.Id==G(100)?sourceProviderCredentials[SourceServicePurpose.Source].Actor:new(Issuer(SourceServicePurpose.Source), source.Approval.Service.Subject) } };
            f.IdentitySource = Source(f.IdentitySource); f.ConsentSource = Source(f.ConsentSource);
            f.Acquisition = f.Acquisition with { Target = target }; f.Request = f.Request with { Target = target };
            f.Identity = f.Identity with { Target = target, Stamp = f.Identity.Stamp with { Service = f.IdentitySource.Approval.Service } };
            f.Consent = f.Consent with { Target = target, Stamp = f.Consent.Stamp with { Service = f.ConsentSource.Approval.Service } };
        });
        SourceServiceFactory? host = null;
        try
        {
            await SourceSetup(network.Facts, false); sourceCaller = sourceCaller with { Actor = sourceProviderNetwork is null?new(Issuer(SourceServicePurpose.Operator), sourceCaller.Actor.Subject):sourceProviderCredentials[SourceServicePurpose.Operator].Actor };
            if(sourceProviderNetwork is not null)sourceCaller=sourceCaller with{SessionDigest=SourceStorageCodec.Hash(sourceProviderCredentials[SourceServicePurpose.Operator].SessionId.ToString("D"))};
            if (sweep) clock.Set(Now);
            var actor = sourceCaller;
            async Task<SourceAdmissionProposal> Bootstrap(int number, IdentityKey who, SourceHuman human, ReviewAuthority? authority = null)
            {
                var f = new OfflineSourceAdmissionTests.Fixture(number);
                if (sourceProviderNetwork?.Informed == true) ApplyConsentPolicy(f);
                if(sourceProviderNetwork is not null)f.Rebase(sourceProviderNetwork.Epoch);
                if (sweep) f.Rebase(Now);
                f.IdentitySource = sourceFixture.IdentitySource; f.ConsentSource = sourceFixture.ConsentSource;
                var target = f.Request.Target with { Actor = who, Human = human };
                if (authority is not null)
                {
                    target = target with { EnrollmentId = authority.EnrollmentId, Generation = authority.Generation };
                    f.Request = f.Request with { Actions = f.Consent.Actions };
                }
                f.Acquisition = f.Acquisition with { Target = target, RequesterHuman = new(human.NamespaceId, G(80)) };
                f.Request = f.Request with { Target = target };
                f.Identity = f.Identity with { Target = target, Stamp = f.Identity.Stamp with { Service = f.IdentitySource.Approval.Service, KeyDigest = f.IdentitySource.Approval.KeyDigest } };
                f.Consent = f.Consent with { Target = target, Stamp = f.Consent.Stamp with { Service = f.ConsentSource.Approval.Service, KeyDigest = f.ConsentSource.Approval.KeyDigest }, IdentityDigest = SourceAdmissionRules.IdentityDigest(f.Identity)! };
                sourceCaller = new(new(Issuer(SourceServicePurpose.Operator), "owner-fixture-bootstrap"), f.Acquisition.RequesterHuman, f.Acquisition.OperatorSessionDigest);
                try
                {
                    await SourceSeed(f);
                    var admitted = await SourceAdmitted(f);
                    if (sweep && number == 70)
                    {
                        var bootstrap = sourceCaller;
                        trustedRetry = () => SourceAdmit(f, bootstrap);
                        Assert.Null((await trustedRetry()).Error);
                    }
                    return admitted;
                }
                finally { sourceCaller = actor; }
            }
            var operatorAdmission = await Bootstrap(70, actor.Actor, actor.Human);
            var incidentCaller = new SourceStoreCaller(sourceProviderNetwork is null?new(Issuer(SourceServicePurpose.Incident), "generated-incident"):sourceProviderCredentials[SourceServicePurpose.Incident].Actor, new(actor.Human.NamespaceId, G(71)), new('8', 64));
            var incidentAdmission = await Bootstrap(71, incidentCaller.Actor, incidentCaller.Human);
            if (sweep)
            {
                await using var ownerDb = Owner();
                var targetAuthority = ReviewSnapshotCodec.Authority(await ownerDb.Set<ReviewAuthorityRow>().SingleAsync(x => x.EnrollmentId == candidate.Id));
                var index = 80;
                foreach (var authority in new[] { completer, decider, proposer, peer, targetAuthority })
                {
                    var plan = await Bootstrap(++index, authority.Actor, new(G(2), authority.HumanReference), authority);
                    await Cutover().BindAsync(authority, plan, sourceCodec);
                    sweepAdmissions.Add(authority.Actor, plan);
                }
            }
            acquisitionPermit = Guid.NewGuid();
            var permit = new SourceAcquisitionPermit(actor, sourceFixture.Request, sourceFixture.IdentitySource.Id, sourceFixture.IdentitySource.Generation,
                sourceFixture.ConsentSource.Id, sourceFixture.ConsentSource.Generation, sourceFixture.Policy.Id, sourceFixture.Policy.Version, clock.GetUtcNow().AddSeconds(-1), clock.GetUtcNow().AddMinutes(3));
            await using (var db = Owner()) { db.Add(SourceStorageCodec.Trust(sourceCodec, PostgresSourceStore.AcquisitionPermitKey(acquisitionPermit), 3, permit)); await db.SaveChangesAsync(); }
            host = new(id, clock, sourceConnections, sourceKey, network,sourceProviderNetwork);
            network.KnownConsentId = sourceFixture.Consent.ConsentId;
            var state = new SourceApiState(network, host) { CandidatePermit = Guid.NewGuid(), SourcePermit = sourceFixture.IdentitySource.Approval.ApprovalId, IncidentPermit = Guid.NewGuid(),
                ConsentRoot = new(SourceDependencyKind.Consent, sourceFixture.Consent.ConsentId, sourceFixture.Request.Target.Generation),
                SourceRoot = new(SourceDependencyKind.Source, sourceFixture.IdentitySource.Id, sourceFixture.IdentitySource.Generation) };
            var now = clock.GetUtcNow();
            var candidateCaller = new SourceStoreCaller(sourceFixture.Request.Target.Actor, sourceFixture.Request.Target.Human, new('7', 64));
            var source = sourceFixture.IdentitySource; var sourcePrincipal = new SourceStoreCaller(source.Approval.Service, source.Approval.OperatorHuman, new('6', 64));
            var candidatePermit = new SourceWithdrawalPermit(SourceWithdrawalPurpose.CandidateConsent, candidateCaller.Actor, candidateCaller.Human, state.CandidatePermit, [G(1)], now.AddSeconds(-1), now.AddMinutes(3), Candidate: sourceFixture.Request.Target);
            var selfPermit = new SourceWithdrawalPermit(SourceWithdrawalPurpose.SourceSelf, sourcePrincipal.Actor, sourcePrincipal.Human, state.SourcePermit, source.Scopes, now.AddSeconds(-1), now.AddMinutes(3), source);
            var incidentPermit = new SourceWithdrawalPermit(SourceWithdrawalPurpose.IndependentIncident, incidentCaller.Actor, incidentCaller.Human, state.IncidentPermit, [G(1)], now.AddSeconds(-1), now.AddMinutes(3));
            await using (var db = Owner())
            {
                foreach (var p in new[] { candidatePermit, selfPermit, incidentPermit }) db.Add(SourceStorageCodec.Trust(sourceCodec, SourceStorageCodec.PermitKey(p.ApprovalId), 2, p));
                foreach (var purpose in Enum.GetValues<SourceServicePurpose>())
                {
                    var caller = purpose switch { SourceServicePurpose.Operator => actor, SourceServicePurpose.Candidate => candidateCaller, SourceServicePurpose.Source => sourcePrincipal, _ => incidentCaller };
                    var credential=sourceProviderNetwork is null?null:sourceProviderCredentials[purpose];
                    var session = new SourceServiceSession(credential?.SessionId??Guid.NewGuid(), caller, purpose, credential?.TokenIdDigest??SourceStorageCodec.Hash(host.TokenId(purpose).ToString("D")), host.CertificateHash(purpose),
                        credential?.AuthenticatedAt??now.AddSeconds(-1), credential?.AuthenticatedAt.AddSeconds(-1)??now.AddSeconds(-2), credential?.AuthenticatedAt.AddMinutes(4)??now.AddMinutes(3), purpose == SourceServicePurpose.Source ? [G(1), G(9)] : [G(1)],
                        purpose == SourceServicePurpose.Operator ? [acquisitionPermit] : [], purpose switch
                        { SourceServicePurpose.Candidate => [new(state.CandidatePermit, state.ConsentRoot)], SourceServicePurpose.Source => [new(state.SourcePermit, state.SourceRoot)],
                            SourceServicePurpose.Incident => [new(state.IncidentPermit, sweep ? SweepConsent : sourceProviderNetwork is null?state.ConsentRoot:new(SourceDependencyKind.Admission,sourceFixture.Request.AdmissionId,sourceFixture.Request.Target.Generation))], _ => [] },
                        purpose switch { SourceServicePurpose.Operator => [operatorAdmission.Bundle.Dependencies], SourceServicePurpose.Incident => [incidentAdmission.Bundle.Dependencies], _ => [] });
                    host.Sessions[purpose] = session; db.Add(PostgresSourceStore.ServiceSession(sourceCodec, session));
                }
                await db.SaveChangesAsync();
            }
            if (admitted) await SourceApiAdmit(state);
            return state;
        }
        catch { if (host is not null) await host.DisposeAsync(); await network.DisposeAsync(); throw; }
    }
    private static async Task<HttpResponseMessage> SourcePost<T>(HttpClient client, string command, T body)
    {
        using var content = new ByteArrayContent(SourceAcquisitionWire.Encode(body)); content.Headers.ContentType = new("application/json");
        return await client.PostAsync("/private/source-service/" + command, content);
    }
    private async Task SourceApiAdmit(SourceApiState state)
    {
        using var client = state.Host.Client(SourceServicePurpose.Operator);
        using var prepared = await SourcePost(client, "prepare", new SourcePrepareCommand(acquisitionPermit, state.RequestId)); Assert.Equal(HttpStatusCode.OK, prepared.StatusCode);
        using var acquired = await SourcePost(client, "acquire", new SourceAcquireCommand(state.RequestId)); Assert.Equal(HttpStatusCode.OK, acquired.StatusCode);
        using var admitted = await SourcePost(client, "admit", new SourceAcquireCommand(state.RequestId)); Assert.Equal(HttpStatusCode.OK, admitted.StatusCode);
    }
    private async Task<SourceWithdrawalRequest> SourceApiPreview(SourceApiState state, SourceServicePurpose purpose)
    {
        using var client = state.Host.Client(purpose);
        var permit = purpose == SourceServicePurpose.Source ? state.SourcePermit : purpose == SourceServicePurpose.Candidate ? state.CandidatePermit : state.IncidentPermit;
        var root = purpose == SourceServicePurpose.Source ? state.SourceRoot : purpose == SourceServicePurpose.Incident && sweepAdmissions.Count > 0 ? SweepConsent : state.ConsentRoot;
        using var response = await SourcePost(client, "withdrawal-preview", new SourceWithdrawalPreviewCommand(permit, root)); Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var selection = SourceAcquisitionWire.Decode<SourceWithdrawalSelection>(await response.Content.ReadAsByteArrayAsync());
        return new(SourceAdmissionRules.WithdrawalFormat, Guid.NewGuid(), Guid.NewGuid(), root, selection.Revision, selection.Epoch,
            purpose == SourceServicePurpose.Candidate ? "fixture_consent_withdrawal" : "fixture_withdrawal", clock.GetUtcNow(), selection.Manifest);
    }

    [ReviewPersistenceDatabaseFact] public async Task SsvOperatorExplicitKnownAcquisitionAdmitsOnceWithMinimalOriginalReplay()
    {
        await using var s = await SourceApiSetup(); using var client = s.Host.Client(SourceServicePurpose.Operator);
        using var replay = await SourcePost(client, "admit", new SourceAcquireCommand(s.RequestId)); Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        var text = await replay.Content.ReadAsStringAsync(); Assert.Contains("\"Replayed\":true", text); Assert.DoesNotContain("generated-person", text); Assert.DoesNotContain("Ciphertext", text); Assert.DoesNotContain("Digest", text);
        Assert.Equal("no-store", replay.Headers.CacheControl!.ToString()); Assert.Equal(1, s.Network.IdentityRequests); await SourceCounts(3, 0);
    }
    [ReviewPersistenceDatabaseFact] public async Task SsvCandidateOnlyWithdrawsMappedConsentWithDeliberateConfirmationThenSelfDenies()
    {
        await using var s = await SourceApiSetup(); var r = await SourceApiPreview(s, SourceServicePurpose.Candidate); using var c = s.Host.Client(SourceServicePurpose.Candidate);
        using var no = await SourcePost(c, "withdraw", new SourceWithdrawCommand(s.CandidatePermit, r, false)); Assert.Equal(HttpStatusCode.BadRequest, no.StatusCode); await SourceCounts(3, 0);
        using var yes = await SourcePost(c, "withdraw", new SourceWithdrawCommand(s.CandidatePermit, r, true)); Assert.Equal(HttpStatusCode.OK, yes.StatusCode);
        using var replay = await SourcePost(c, "withdraw", new SourceWithdrawCommand(s.CandidatePermit, r, true)); Assert.Equal(HttpStatusCode.Forbidden, replay.StatusCode);
        using var foreign = await SourcePost(c, "withdrawal-preview", new SourceWithdrawalPreviewCommand(s.SourcePermit, s.SourceRoot)); Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode); await SourceCounts(3, 1);
    }
    [ReviewPersistenceDatabaseFact] public async Task SsvSourceSelfWithdrawalIsExactGenerationAndHasNoHumanOrBusinessAuthority()
    {
        await using var s = await SourceApiSetup(); using var c = s.Host.Client(SourceServicePurpose.Source);
        using var wrong = await SourcePost(c, "prepare", new SourcePrepareCommand(acquisitionPermit, Guid.NewGuid())); Assert.Equal(HttpStatusCode.Forbidden, wrong.StatusCode);
        using var foreign = await SourcePost(c, "withdrawal-preview", new SourceWithdrawalPreviewCommand(s.SourcePermit, s.SourceRoot with { Generation = 18 })); Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
        var r = await SourceApiPreview(s, SourceServicePurpose.Source);
        using var yes = await SourcePost(c, "withdraw", new SourceWithdrawCommand(s.SourcePermit, r, true)); Assert.Equal(HttpStatusCode.OK, yes.StatusCode);
        using var replay = await SourcePost(c, "withdraw", new SourceWithdrawCommand(s.SourcePermit, r, true)); Assert.Equal(HttpStatusCode.Forbidden, replay.StatusCode); await SourceCounts(3, 1);
    }
    [ReviewPersistenceDatabaseFact] public async Task SsvIndependentIncidentCanDenyWithoutCandidateAndReplayExactly()
    {
        await using var s = await SourceApiSetup(); var r = await SourceApiPreview(s, SourceServicePurpose.Incident); using var c = s.Host.Client(SourceServicePurpose.Incident);
        var results = await Task.WhenAll(SourcePost(c, "withdraw", new SourceWithdrawCommand(s.IncidentPermit, r, true)), SourcePost(c, "withdraw", new SourceWithdrawCommand(s.IncidentPermit, r, true)));
        foreach (var response in results) { using (response) Assert.Equal(HttpStatusCode.OK, response.StatusCode); }
        using var changed = await SourcePost(c, "withdraw", new SourceWithdrawCommand(s.IncidentPermit, r with { EventId = Guid.NewGuid() }, true)); Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode); await SourceCounts(3, 1);
    }
    [ReviewPersistenceDatabaseFact] public async Task SsvExactPurposeRoleAudienceMfaSessionAndCertificateClaimsAreRequired()
    {
        await using var s = await SourceApiSetup(false); using var c = s.Host.Client(SourceServicePurpose.Operator);
        foreach (var change in new Dictionary<string, object?>[] { new() { ["aud"] = "merchora-api" }, new() { ["purpose"] = "Incident" }, new() { ["role"] = "source.incident" },
            new() { ["acr"] = null }, new() { ["gty"] = "password" }, new() { ["sid"] = Guid.NewGuid().ToString("D") }, new() { ["jti"] = Guid.NewGuid().ToString("D") },
            new() { ["exp"] = clock.GetUtcNow().ToUnixTimeSeconds() }, new() { ["iat"] = clock.GetUtcNow().ToUnixTimeSeconds() + 1 }, new() { ["auth_time"] = clock.GetUtcNow().ToUnixTimeSeconds() - 301 },
            new() { ["cnf"] = new { wrong = "certificate" } }, new() { ["jku"] = "https://unapproved.invalid/keys" } })
        {
            c.DefaultRequestHeaders.Authorization = new("Bearer", s.Host.Token(SourceServicePurpose.Operator, change));
            using var response = await SourcePost(c, "prepare", new SourcePrepareCommand(acquisitionPermit, Guid.NewGuid())); Assert.True(response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden);
        }
        await SourceCounts(2, 0);
    }
    [ReviewPersistenceDatabaseFact] public async Task SsvPeerCertificateCannotBorrowAnotherPurposeAndNoCertificateCannotConnect()
    {
        await using var s = await SourceApiSetup(false);
        using var c = s.Host.Client(SourceServicePurpose.Operator, other: SourceServicePurpose.Candidate);
        using var denied = await SourcePost(c, "prepare", new SourcePrepareCommand(acquisitionPermit, Guid.NewGuid())); Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        using var no = s.Host.Client(SourceServicePurpose.Operator, false); await Assert.ThrowsAsync<HttpRequestException>(() => SourcePost(no, "prepare", new SourcePrepareCommand(acquisitionPermit, Guid.NewGuid()))); await SourceCounts(2, 0);
    }
    [ReviewPersistenceDatabaseFact] public async Task SsvCurrentSessionRevocationAfterObservedRootWaitPreventsPreparation()
    {
        await using var s = await SourceApiSetup(false); using var c = s.Host.Client(SourceServicePurpose.Operator);
        var key = SourceStorageCodec.Key(s.SourceRoot); await using var blocker = await Hold($"SELECT * FROM \"SourceGuards\" WHERE \"Key\"='{key}' FOR UPDATE");
        var work = SourcePost(c, "prepare", new SourcePrepareCommand(acquisitionPermit, s.RequestId)); await SourceWait(SourceStorageRole.Acquisition);
        var session = s.Host.Sessions[SourceServicePurpose.Operator]; await Sql($"UPDATE \"SourceServiceSessions\" SET \"Revoked\"=true,\"Revision\"=2 WHERE \"Id\"='{session.Id:D}'");
        await End(blocker); using var denied = await work; Assert.NotEqual(HttpStatusCode.OK, denied.StatusCode); await using var db = Owner(); Assert.Empty(await db.Set<SourceAcquisitionRequestRow>().ToArrayAsync()); await SourceCounts(2, 0);
    }
    [ReviewPersistenceDatabaseFact] public async Task SsvOperatorSourceDependencyWithdrawalDeniesOriginalAdmissionReplay()
    {
        await using var s = await SourceApiSetup(); var session = s.Host.Sessions[SourceServicePurpose.Operator];
        var target = session.Dependencies[0].Target; var key = session.Dependencies[0].Pins.Single(p => p.Key.Kind == SourceDependencyKind.Consent).Key;
        var permit = new SourceWithdrawalPermit(SourceWithdrawalPurpose.CandidateConsent, target.Actor, target.Human, Guid.NewGuid(), [G(1)], clock.GetUtcNow().AddSeconds(-1), clock.GetUtcNow().AddMinutes(2), Candidate: target);
        await using (var db = Owner()) { db.Add(SourceStorageCodec.Trust(sourceCodec, SourceStorageCodec.PermitKey(permit.ApprovalId), 2, permit)); await db.SaveChangesAsync(); }
        var caller = new SourceStoreCaller(target.Actor, target.Human, new('a', 64)); var preview = await SourceStore(SourceStorageRole.Withdrawal).PreviewWithdrawalAsync(caller, permit.ApprovalId, key); Assert.True(preview.Allowed);
        var p = preview.Proposal!; var r = new SourceWithdrawalRequest(SourceAdmissionRules.WithdrawalFormat, Guid.NewGuid(), Guid.NewGuid(), key, p.Revision, p.Epoch, "fixture_consent_withdrawal", clock.GetUtcNow(), p.Manifest);
        Assert.Null((await SourceStore(SourceStorageRole.Withdrawal).WithdrawAsync(caller, permit.ApprovalId, r)).Error);
        using var c = s.Host.Client(SourceServicePurpose.Operator); using var denied = await SourcePost(c, "admit", new SourceAcquireCommand(s.RequestId)); Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode); await SourceCounts(3, 1);
    }
    [ReviewPersistenceDatabaseFact] public async Task SsvRevocationDuringSourceHttpCannotSettleLateAcquisition()
    {
        await using var s = await SourceApiSetup(false); using var c = s.Host.Client(SourceServicePurpose.Operator);
        using var prepare = await SourcePost(c, "prepare", new SourcePrepareCommand(acquisitionPermit, s.RequestId)); Assert.Equal(HttpStatusCode.OK, prepare.StatusCode);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        s.Network.BeforeConsent = async () => { entered.TrySetResult(); await release.Task.WaitAsync(TimeSpan.FromSeconds(10)); };
        var work = SourcePost(c, "acquire", new SourceAcquireCommand(s.RequestId)); await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        try { await Sql($"UPDATE \"SourceServiceSessions\" SET \"Revoked\"=true,\"Revision\"=2 WHERE \"Id\"='{s.Host.Sessions[SourceServicePurpose.Operator].Id:D}'"); } finally { release.TrySetResult(); }
        using var denied = await work; Assert.NotEqual(HttpStatusCode.OK, denied.StatusCode); await using var db = Owner(); Assert.Empty(await db.Set<SourceAcquisitionEvidenceRow>().ToArrayAsync()); await SourceCounts(2, 0);
    }
    [ReviewPersistenceDatabaseFact] public async Task SsvWithdrawalAuditFailureRollsBackEpochAndExactCommandCanRetry()
    {
        await using var s = await SourceApiSetup(); var r = await SourceApiPreview(s, SourceServicePurpose.Incident); using var c = s.Host.Client(SourceServicePurpose.Incident);
        await Sql("CREATE FUNCTION source_service_fail() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'fixture'; END $$; REVOKE ALL ON FUNCTION source_service_fail() FROM PUBLIC; CREATE TRIGGER source_service_fail BEFORE INSERT ON \"SourceAudit\" FOR EACH ROW EXECUTE FUNCTION source_service_fail()");
        using var failed = await SourcePost(c, "withdraw", new SourceWithdrawCommand(s.IncidentPermit, r, true)); Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode); await SourceCounts(3, 0);
        await Sql("DROP TRIGGER source_service_fail ON \"SourceAudit\"; DROP FUNCTION source_service_fail()");
        using var retry = await SourcePost(c, "withdraw", new SourceWithdrawCommand(s.IncidentPermit, r, true)); Assert.Equal(HttpStatusCode.OK, retry.StatusCode); await SourceCounts(3, 1);
    }
    [ReviewPersistenceDatabaseFact] public async Task SsvOnlyExactPrivateCommandsExistAndClosedBodiesCannotOverrideIdentity()
    {
        await using var s = await SourceApiSetup(false); using var c = s.Host.Client(SourceServicePurpose.Operator);
        foreach (var path in new[] { "/api/account/profile", "/api/admin/v2/reviews", "/private/source-service/prepare?x=1", "/private/source-service/Prepare", "/private/source-service/prepare/" })
        { using var response = await c.GetAsync(path); Assert.Equal(HttpStatusCode.NotFound, response.StatusCode); }
        foreach (var body in new[] { "{}", "{\"PermitId\":\"" + acquisitionPermit + "\",\"PermitId\":\"" + acquisitionPermit + "\",\"RequestId\":\"" + s.RequestId + "\"}",
            Encoding.UTF8.GetString(SourceAcquisitionWire.Encode(new SourcePrepareCommand(acquisitionPermit, s.RequestId))).Insert(1, "\"Actor\":\"foreign\",") })
        { using var content = new StringContent(body, Encoding.UTF8, "application/json"); content.Headers.ContentType = new("application/json"); using var response = await c.PostAsync("/private/source-service/prepare", content); Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode); }
        c.DefaultRequestHeaders.Add("Origin", "https://foreign.test"); using var origin = await SourcePost(c, "prepare", new SourcePrepareCommand(acquisitionPermit, s.RequestId)); Assert.Equal(HttpStatusCode.BadRequest, origin.StatusCode); await SourceCounts(2, 0);
    }
    [ReviewPersistenceDatabaseFact] public async Task SsvAuthenticationRoleIsSelectOnlyAndSessionHistoryCannotBeResetOrDowngraded()
    {
        await using var s = await SourceApiSetup(false); await using var conn = new NpgsqlConnection(sourceConnections[SourceStorageRole.Authentication]); await conn.OpenAsync();
        foreach (var sql in new[] { "UPDATE \"SourceServiceSessions\" SET \"Revoked\"=true,\"Revision\"=2", "SELECT * FROM \"SourceTrustRecords\"", "SELECT * FROM \"SourceReceipts\"" })
        { await using var q = new NpgsqlCommand(sql, conn); Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await Assert.ThrowsAsync<PostgresException>(() => q.ExecuteNonQueryAsync())).SqlState); }
        await using var db = Owner(); Assert.Equal(PostgresErrorCodes.CheckViolation, (await Assert.ThrowsAsync<PostgresException>(() => db.GetService<IMigrator>().MigrateAsync("20261219171719_GeneratedSourceAcquisition"))).SqlState);
        await Assert.ThrowsAsync<PostgresException>(() => Sql("DELETE FROM \"SourceServiceSessions\""));
        await Sql("UPDATE \"SourceServiceSessions\" SET \"Revoked\"=true,\"Revision\"=2"); await Assert.ThrowsAsync<PostgresException>(() => Sql("UPDATE \"SourceServiceSessions\" SET \"Revoked\"=false,\"Revision\"=1")); await SourceCounts(2, 0);
    }
    [ReviewPersistenceDatabaseFact] public async Task SsvMixedHostConfigurationIsRejectedBeforeServing()
    {
        await using var s = await SourceApiSetup(false); s.Host.Overrides = new Dictionary<string, string> { ["ReviewV2:SecurityEnabled"] = "true" };
        Assert.ThrowsAny<Exception>(() => s.Host.Client(SourceServicePurpose.Operator)); await SourceCounts(2, 0);
    }
    [ReviewPersistenceDatabaseFact] public async Task SsvEmptySessionMigrationCyclePreservesPriorSourceHistory()
    {
        await SourceSetup(); var p = await SourceAdmitted(); await using var db = Owner();
        await db.GetService<IMigrator>().MigrateAsync("20261219171719_GeneratedSourceAcquisition"); await db.Database.MigrateAsync();
        Assert.False(db.Database.HasPendingModelChanges()); Assert.True((await SourceStore(SourceStorageRole.Reader).ReadGuardAsync([p.Bundle.Dependencies])).Allowed); await SourceCounts(1, 0);
    }
    [ReviewPersistenceDatabaseFact] public async Task SsvSourceWideDenialRequiresEveryCoveredScopeInCurrentSession()
    {
        await using var s = await SourceApiSetup(); var current = s.Host.Sessions[SourceServicePurpose.Source];
        var narrowed = current with { Id = Guid.NewGuid(), Scopes = [G(1)] }; s.Host.Sessions[SourceServicePurpose.Source] = narrowed;
        await using (var db = Owner()) { db.Add(PostgresSourceStore.ServiceSession(sourceCodec, narrowed)); await db.SaveChangesAsync(); }
        using var c = s.Host.Client(SourceServicePurpose.Source);
        using var denied = await SourcePost(c, "withdrawal-preview", new SourceWithdrawalPreviewCommand(s.SourcePermit, s.SourceRoot)); Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode); await SourceCounts(3, 0);
    }
    [ReviewPersistenceDatabaseFact] public async Task SsvCandidateFreshIndependentAuthenticationCanWithdrawExpiredConsent()
    {
        await using var s = await SourceApiSetup(); clock.Set(OfflineSourceAdmissionTests.Now.AddSeconds(181)); var now = clock.GetUtcNow();
        var current = s.Host.Sessions[SourceServicePurpose.Candidate]; var permitId = Guid.NewGuid();
        var renewed = current with { Id = Guid.NewGuid(), AuthenticatedAt = now.AddSeconds(-1), ValidFrom = now.AddSeconds(-2), ValidUntil = now.AddMinutes(1), Withdrawals = [new(permitId, s.ConsentRoot)] };
        s.Host.Sessions[SourceServicePurpose.Candidate] = renewed; s.CandidatePermit = permitId;
        var permit = new SourceWithdrawalPermit(SourceWithdrawalPurpose.CandidateConsent, current.Caller.Actor, current.Caller.Human, permitId, [G(1)], now.AddSeconds(-1), now.AddMinutes(1), Candidate: sourceFixture.Request.Target);
        await using (var db = Owner()) { db.Add(PostgresSourceStore.ServiceSession(sourceCodec, renewed)); db.Add(SourceStorageCodec.Trust(sourceCodec, SourceStorageCodec.PermitKey(permitId), 2, permit)); await db.SaveChangesAsync(); }
        var r = await SourceApiPreview(s, SourceServicePurpose.Candidate); using var c = s.Host.Client(SourceServicePurpose.Candidate);
        using var denied = await SourcePost(c, "withdraw", new SourceWithdrawCommand(permitId, r, true)); Assert.Equal(HttpStatusCode.OK, denied.StatusCode); await SourceCounts(3, 1);
    }
    [ReviewPersistenceDatabaseFact] public async Task SsvTokenExpiryAfterObservedWithdrawalLockWaitCannotCommitDenial()
    {
        await using var s = await SourceApiSetup(); var r = await SourceApiPreview(s, SourceServicePurpose.Incident); using var c = s.Host.Client(SourceServicePurpose.Incident);
        var key = SourceStorageCodec.Key(s.ConsentRoot); await using var blocker = await Hold($"SELECT * FROM \"SourceGuards\" WHERE \"Key\"='{key}' FOR UPDATE");
        var work = SourcePost(c, "withdraw", new SourceWithdrawCommand(s.IncidentPermit, r, true)); await SourceWait(SourceStorageRole.Withdrawal);
        clock.Set(OfflineSourceAdmissionTests.Now.AddSeconds(120)); await End(blocker); using var response = await work; Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode); await SourceCounts(3, 0);
    }
    [ReviewPersistenceDatabaseFact] public async Task SsvIncidentDependencyLossDeniesPreviewAndOriginalReceiptReplay()
    {
        await using var s = await SourceApiSetup(); var r = await SourceApiPreview(s, SourceServicePurpose.Incident); using var c = s.Host.Client(SourceServicePurpose.Incident);
        using var first = await SourcePost(c, "withdraw", new SourceWithdrawCommand(s.IncidentPermit, r, true)); Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var dep = s.Host.Sessions[SourceServicePurpose.Incident].Dependencies[0]; var target = dep.Target; var key = dep.Pins.Single(p => p.Key.Kind == SourceDependencyKind.Consent).Key;
        var permit = new SourceWithdrawalPermit(SourceWithdrawalPurpose.CandidateConsent, target.Actor, target.Human, Guid.NewGuid(), [G(1)], clock.GetUtcNow().AddSeconds(-1), clock.GetUtcNow().AddMinutes(2), Candidate: target);
        await using (var db = Owner()) { db.Add(SourceStorageCodec.Trust(sourceCodec, SourceStorageCodec.PermitKey(permit.ApprovalId), 2, permit)); await db.SaveChangesAsync(); }
        var caller = new SourceStoreCaller(target.Actor, target.Human, new('a', 64)); var p = (await SourceStore(SourceStorageRole.Withdrawal).PreviewWithdrawalAsync(caller, permit.ApprovalId, key)).Proposal!;
        var denial = new SourceWithdrawalRequest(SourceAdmissionRules.WithdrawalFormat, Guid.NewGuid(), Guid.NewGuid(), key, p.Revision, p.Epoch, "fixture_consent_withdrawal", clock.GetUtcNow(), p.Manifest);
        Assert.Null((await SourceStore(SourceStorageRole.Withdrawal).WithdrawAsync(caller, permit.ApprovalId, denial)).Error);
        using var replay = await SourcePost(c, "withdraw", new SourceWithdrawCommand(s.IncidentPermit, r, true)); Assert.Equal(HttpStatusCode.Forbidden, replay.StatusCode);
        using var preview = await SourcePost(c, "withdrawal-preview", new SourceWithdrawalPreviewCommand(s.IncidentPermit, s.ConsentRoot)); Assert.Equal(HttpStatusCode.Forbidden, preview.StatusCode); await SourceCounts(3, 2);
    }
    [ReviewPersistenceDatabaseFact] public async Task SsvOvergrantedAuthenticationProfileRefusesStartupWithoutOwnerFallback()
    {
        await using var s = await SourceApiSetup(false); await Sql($"GRANT SELECT ON \"SourceTrustRecords\" TO \"source_authentication_{id}\"");
        Assert.ThrowsAny<Exception>(() => s.Host.Client(SourceServicePurpose.Operator)); await SourceCounts(2, 0);
    }
    [ReviewPersistenceDatabaseFact] public async Task SsvRateLimitsAreBoundedByActorAndPurposeWithoutBusinessEffects()
    {
        await using var s = await SourceApiSetup(false); using var c = s.Host.Client(SourceServicePurpose.Operator);
        for (var n = 0; n < 61; n++)
        { using var response = await SourcePost(c, "prepare", new SourcePrepareCommand(Guid.NewGuid(), Guid.NewGuid())); Assert.Equal(n < 60 ? HttpStatusCode.Forbidden : HttpStatusCode.TooManyRequests, response.StatusCode); }
        using var candidate = s.Host.Client(SourceServicePurpose.Candidate); using var other = await SourcePost(candidate, "prepare", new SourcePrepareCommand(acquisitionPermit, Guid.NewGuid())); Assert.Equal(HttpStatusCode.Forbidden, other.StatusCode); await SourceCounts(2, 0);
    }
}
