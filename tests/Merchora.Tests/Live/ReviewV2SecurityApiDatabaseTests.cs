using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Merchora.Api;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;
using static Merchora.Tests.OfflineReviewEligibilityTests;

namespace Merchora.Tests.Live;

public sealed partial class ReviewPersistenceDatabaseTests
{
    private ReviewV2SecurityFactory? securityFactory;
    private HttpClient securityClient = null!;
    private byte[]? securityKey;
    private async Task CloseSecurityApiAsync()
    {
        if(candidateFactory is {} broker){candidateFactory=null;await broker.DisposeAsync();}
        securityClient?.Dispose(); if (securityFactory is { } factory) { securityFactory = null; await factory.DisposeAsync(); }
    }
    private async Task SapiSetup(bool writes = true, IReadOnlyDictionary<string, string>? extra = null, bool start = true)
    {
        if (securityKey is null)
        {
            clock.Set(DateTimeOffset.UtcNow); securityKey = RandomNumberGenerator.GetBytes(32); proofCipher = new(securityKey, "proof");
            var issuer = securityNetwork?.Issuer ?? "https://localhost:12345/realms/merchora-review-admin-" + id;
            IdentityKey Map(IdentityKey a) => new(issuer, NetworkSubject(a.Subject));
            ReviewAuthority MapAuthority(ReviewAuthority a) => a with { Actor = Map(a.Actor), ValidFrom = clock.GetUtcNow().AddHours(-1),
                ValidUntil = clock.GetUtcNow().AddHours(1), CoverageValidUntil = clock.GetUtcNow().AddHours(1),
                Capabilities = a.Actor.Subject is "fixture-operator" or "fixture-peer" ? ReviewCapability.ManageEnrollment | ReviewCapability.ApproveEnrollment | ReviewCapability.SuspendAuthority : a.Capabilities,
                Conflicts = new(Map(a.Actor), Map(a.Conflicts.ReviewedBy), true, true, a.Conflicts.Revision, [], []) };
            await using (var db = Owner())
            {
                var old = await db.Set<ReviewAuthorityRow>().AsNoTracking().ToArrayAsync();
                await db.Set<ReviewAuthorityRow>().ExecuteDeleteAsync();
                foreach (var row in await db.Set<ReviewEnrollmentRow>().ToArrayAsync())
                {
                    var e = ReviewSnapshotCodec.Read<ReviewerEnrollment>(row.Payload); row.Issuer = issuer; row.Subject = Map(e.Actor).Subject;
                    row.Payload = ReviewSnapshotCodec.Write(e with { Actor = Map(e.Actor), ProposedBy = Map(e.ProposedBy) });
                }
                await db.SaveChangesAsync(); foreach (var row in old) db.Add(Row(MapAuthority(ReviewSnapshotCodec.Authority(row)))); await db.SaveChangesAsync();
            }
            completer = MapAuthority(completer); decider = MapAuthority(decider); proposer = MapAuthority(proposer); peer = MapAuthority(peer);
            candidate = candidate with { Actor = Map(candidate.Actor), ProposedBy = Map(candidate.ProposedBy) };
            await LbiSetup();
        }
        securityFactory = new(id, G(1), sources[ReviewStorageRole.LifecycleReaderV2], writes ? sources[ReviewStorageRole.LifecycleV2] : null, securityKey)
        { Extra = extra ?? new Dictionary<string, string>(), IssuerOverride = securityNetwork?.Issuer, PublicIssuerOverride = securityNetwork?.PublicIssuer,
            FixtureCa = securityNetwork is null ? null : Convert.FromBase64String(securityNetwork.Ca) };
        if (!start) return;
        securityClient = securityFactory.PrivateClient(); if (securityNetwork is null) SapiAuthenticate();
    }
    private void SapiAuthenticate(ReviewAuthority? actor = null, Dictionary<string, object?>? changes = null)
    {
        var a = actor ?? proposer;
        securityClient.DefaultRequestHeaders.Authorization = new("Bearer", securityFactory!.Token(a.Actor.Subject, changes));
        securityClient.DefaultRequestHeaders.Remove(ReviewV2SecurityHost.SessionHeader); securityClient.DefaultRequestHeaders.Add(ReviewV2SecurityHost.SessionHeader, Local(a.Actor));
    }
    private string SapiPath(string suffix = "/transition-context", Guid? target = null) => $"/api/admin/v2/reviewer-enrollments/{target ?? candidate.Id:D}{suffix}";
    private static JsonObject SapiBody(ReviewV2LifecycleCommand command) => new() { ["contractVersion"] = "2", ["operationId"] = command.OperationId.ToString(),
        ["generation"] = command.Generation.ToString(System.Globalization.CultureInfo.InvariantCulture), ["expectedRevision"] = command.ExpectedRevision.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ["authorityBindingDigest"] = command.AuthorityBindingDigest, ["action"] = command.Action.ToString(), ["reasonCode"] = command.ReasonCode,
        ["identityAttestationRef"] = command.IdentityAttestation?.Value, ["mfaAttestationRef"] = command.MfaAttestation?.Value };
    private Task<HttpResponseMessage> SapiPost(ReviewV2LifecycleCommand command) => securityClient.PostAsync(SapiPath("/transitions"), new StringContent(SapiBody(command).ToJsonString(), Encoding.UTF8, "application/json"));
    private static async Task SapiError(HttpResponseMessage response, int status, string code)
    {
        Assert.Equal(status, (int)response.StatusCode); Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal("{\"error\":\"" + code + "\"}", await response.Content.ReadAsStringAsync());
    }
    private async Task SapiActive()
    {
        foreach (var action in new[] { ReviewerLifecycleAction.BindIdentity, ReviewerLifecycleAction.ValidateMfa, ReviewerLifecycleAction.Review, ReviewerLifecycleAction.Activate })
        {
            clock.Set(DateTimeOffset.UtcNow); var a = action == ReviewerLifecycleAction.Review ? peer : proposer; SapiAuthenticate(a);
            var command = await LbiRequest(action); var response = await SapiPost(command); Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(ReviewV2Wire.ValidateSuccess(command.Route, await response.Content.ReadAsByteArrayAsync(), command));
        }
        SapiAuthenticate();
    }
    [ReviewPersistenceDatabaseFact]
    public async Task SapiPrivateReadContextIsSelectOnlyMinimalAndDoesNotRegisterWriter()
    {
        await SapiSetup(false); var response = await securityClient.GetAsync(SapiPath()); Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(ReviewV2Wire.TryRoute("GET", SapiPath(), out var route)); var bytes = await response.Content.ReadAsByteArrayAsync(); Assert.True(ReviewV2Wire.ValidateSuccess(route!, bytes));
        var text = Encoding.UTF8.GetString(bytes); Assert.DoesNotContain(securityFactory!.Issuer, text); Assert.DoesNotContain(proposer.Actor.Subject, text);
        Assert.DoesNotContain(candidate.HumanReference.ToString(), text); Assert.DoesNotContain(Local(proposer.Actor), text);
        Assert.Null(securityFactory.Services.GetService<ReviewV2LifecycleCommands>()); Assert.Null(securityFactory.Services.GetService<PostgresReviewStore>());
        await using var connection = new NpgsqlConnection(sources[ReviewStorageRole.LifecycleReaderV2]); await connection.OpenAsync();
        foreach (var sql in new[] { "SELECT * FROM \"ReviewV2SessionSecrets\"", "SELECT * FROM \"ReviewV2ProofSteps\"", "SELECT * FROM \"ReviewAudit\"", "UPDATE \"ReviewV2Sessions\" SET \"Revoked\"=true" })
        { await using var q = new NpgsqlCommand(sql, connection); Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await Assert.ThrowsAsync<PostgresException>(() => q.ExecuteNonQueryAsync())).SqlState); }
        await LbiCounts(0, 0);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task SapiOnlyThreeExactSecurityRoutesExistAndReadModeKeepsPostClosed()
    {
        await SapiSetup(false);
        await SapiError(await securityClient.PostAsync(SapiPath("/transitions"), new StringContent("{}")), 404, "resource_unavailable");
        foreach (var path in new[] { "/api/account/profile", "/api/admin/v2/seller-verifications/queue", SapiPath("/confirmation-context"), SapiPath("/attestations") })
            Assert.Equal(HttpStatusCode.NotFound, (await securityClient.GetAsync(path)).StatusCode);
        foreach (var type in new[] { typeof(IReviewV2Reads), typeof(IVerificationCommands), typeof(ISellerOnboarding), typeof(IReviewAttestationResolver), typeof(IReviewInputSupplier), typeof(PostgresReviewV2Outbox) })
            Assert.Null(securityFactory!.Services.GetService(type));
        await LbiCounts(0, 0);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task SapiRealTlsRequiresPinnedServiceKeyPlusOperatorBearerAndSessionReference()
    {
        await SapiSetup(false);
        using var missing = securityFactory!.PrivateClient(false); await Assert.ThrowsAnyAsync<HttpRequestException>(() => missing.GetAsync(SapiPath()));
        using var wrong = ReviewV2SecurityFactory.Certificate("merchora-review-security-svc-" + id, true);
        using var unpinned = securityFactory.PrivateClient(true, wrong); await Assert.ThrowsAnyAsync<HttpRequestException>(() => unpinned.GetAsync(SapiPath()));
        securityClient.DefaultRequestHeaders.Authorization = null;
        await SapiError(await securityClient.GetAsync(SapiPath()), 401, "invalid_authentication");
        SapiAuthenticate(); securityClient.DefaultRequestHeaders.Remove(ReviewV2SecurityHost.SessionHeader);
        await SapiError(await securityClient.GetAsync(SapiPath()), 401, "invalid_authentication"); await LbiCounts(0, 0);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task SapiSecurityJwtPurposeRoleMfaAndClaimAmbiguityFailuresNeverReachWrites()
    {
        await SapiSetup();
        foreach (var changes in new[] { new Dictionary<string,object?> { ["aud"] = "merchora-review-api-v2" }, new() { ["azp"] = "fixture-review-web-v2" },
            new() { ["aud"] = "merchora-review-enrollment-proof-v2", ["azp"] = "fixture-review-enrollment-v2" }, new() { ["acr"] = "password" },
            new() { ["resource_access"] = ReviewV2SecurityFactory.Roles("review.read") }, new() { ["resource_access"] = ReviewV2SecurityFactory.Roles("review.enrollment.manage", "review.enrollment.manage") },
            new() { ["iss"] = securityFactory!.PublicIssuer }, new() { ["typ"] = "ID" }, new() { ["gty"] = "client_credentials" }, new() { ["sub"] = "service-account-fixture" },
            new() { ["aud"] = new[] { ReviewV2SecuritySettings.Profile.Audience, "another-resource" } }, new() { ["auth_time"] = DateTimeOffset.UtcNow.AddMinutes(-6).ToUnixTimeSeconds() } })
        { SapiAuthenticate(changes: changes); await SapiError(await securityClient.GetAsync(SapiPath()), 401, "invalid_authentication"); }
        var valid = securityFactory!.Token(); var payload = Microsoft.IdentityModel.Tokens.Base64UrlEncoder.Decode(valid.Split('.')[1]);
        securityClient.DefaultRequestHeaders.Authorization = new("Bearer", securityFactory.Sign(payload.Replace("\"sub\":", "\"sub\":\"ambiguous\",\"sub\":", StringComparison.Ordinal)));
        await SapiError(await securityClient.GetAsync(SapiPath()), 401, "invalid_authentication");
        await LbiCounts(0, 0);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task SapiPrivateSessionCannotBorrowPeerCandidateOrRevokedSession()
    {
        await SapiSetup(); var command = await LbiRequest(ReviewerLifecycleAction.BindIdentity);
        foreach (var hash in new[] { Local(peer.Actor), Local(candidate.Actor, ReviewV2Purpose.CandidateAttestation), H("unknown-session") })
        { securityClient.DefaultRequestHeaders.Remove(ReviewV2SecurityHost.SessionHeader); securityClient.DefaultRequestHeaders.Add(ReviewV2SecurityHost.SessionHeader, hash);
            await SapiError(await securityClient.GetAsync(SapiPath()), 403, "access_denied"); }
        SapiAuthenticate(); await Sql($"UPDATE \"ReviewV2Sessions\" SET \"Revoked\"=true,\"Epoch\"=\"Epoch\"+1 WHERE \"SessionHash\"='{Local(proposer.Actor)}'");
        await SapiError(await SapiPost(command), 403, "access_denied"); await LbiCounts(0, 0);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task SapiFourStepActivationSuspendAndRevokeHaveExactAtomicEffects()
    {
        await SapiSetup(); await SapiActive(); await LbiCounts(4, 4);
        Assert.Equal(HttpStatusCode.OK, (await SapiPost(await LbiRequest(ReviewerLifecycleAction.Suspend))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SapiPost(await LbiRequest(ReviewerLifecycleAction.Revoke))).StatusCode); await LbiCounts(6, 4, 4);
        using var doc = JsonDocument.Parse(await securityClient.GetStringAsync(SapiPath())); Assert.Equal("Revoked", doc.RootElement.GetProperty("state").GetString());
        Assert.Equal("Pending", doc.RootElement.GetProperty("reconciliation").GetString()); Assert.Empty(doc.RootElement.GetProperty("actions").EnumerateArray());
        await using var audit = Owner(); foreach (var row in await audit.Set<ReviewAuditRow>().AsNoTracking().ToArrayAsync())
        { using var data = JsonDocument.Parse(row.Payload); var value = data.RootElement.GetProperty("Value");
            Assert.Equal(VerificationDecisionPolicy.RequiredAssurance, value.GetProperty("assurance").GetString()); Assert.True(value.TryGetProperty("actorAuthority", out _));
            Assert.DoesNotContain("access_token", row.Payload); Assert.DoesNotContain("id_token", row.Payload); }
    }
    [ReviewPersistenceDatabaseFact]
    public async Task SapiExactConcurrentReplayAndOriginalReceiptSurviveLostActionPermission()
    {
        await SapiSetup(); var command = await LbiRequest(ReviewerLifecycleAction.BindIdentity);
        var responses = await Task.WhenAll(SapiPost(command), SapiPost(command)); Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var texts = await Task.WhenAll(responses.Select(r => r.Content.ReadAsStringAsync())); Assert.Single(texts, t => JsonNode.Parse(t)!["replayed"]!.GetValue<bool>());
        await SetGrant(proposer with { Capabilities = ReviewCapability.SuspendAuthority, GrantRevision = 5 });
        SapiAuthenticate(changes: new() { ["resource_access"] = ReviewV2SecurityFactory.Roles("review.authority.deny") });
        Assert.Equal(HttpStatusCode.OK, (await SapiPost(command)).StatusCode);
        var receipt = await securityClient.GetAsync(SapiPath("/operations/" + command.OperationId)); Assert.Equal(HttpStatusCode.OK, receipt.StatusCode);
        Assert.DoesNotContain("replayed", await receipt.Content.ReadAsStringAsync()); await LbiCounts(1, 1);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task SapiReceiptActorAndUnknownTargetHaveGenericUnavailableShape()
    {
        await SapiSetup(); var command = await LbiRequest(ReviewerLifecycleAction.BindIdentity); Assert.Equal(HttpStatusCode.OK, (await SapiPost(command)).StatusCode);
        SapiAuthenticate(peer); await SapiError(await securityClient.GetAsync(SapiPath("/operations/" + command.OperationId)), 404, "resource_unavailable");
        await SapiError(await securityClient.GetAsync(SapiPath("/operations/" + Guid.NewGuid())), 404, "resource_unavailable");
        await SapiError(await securityClient.GetAsync(SapiPath(target: Guid.NewGuid())), 404, "resource_unavailable"); await LbiCounts(1, 1);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task SapiTransactionalReceiptFailureRollsBackProofAndStateThenSameBodyRetries()
    {
        await SapiSetup(); var command = await LbiRequest(ReviewerLifecycleAction.BindIdentity);
        await Sql("CREATE FUNCTION fail_sapi() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'fixture'; END $$; REVOKE ALL ON FUNCTION fail_sapi() FROM PUBLIC; CREATE TRIGGER fail_sapi BEFORE INSERT ON \"ReviewV2LifecycleReceipts\" FOR EACH ROW EXECUTE FUNCTION fail_sapi()");
        await SapiError(await SapiPost(command), 503, "operation_unavailable"); await LbiCounts(0, 0);
        await Sql("DROP TRIGGER fail_sapi ON \"ReviewV2LifecycleReceipts\"; DROP FUNCTION fail_sapi()"); Assert.Equal(HttpStatusCode.OK, (await SapiPost(command)).StatusCode); await LbiCounts(1, 1);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task SapiOutboxFailureCannotReportCommittedDenial()
    {
        await SapiSetup(); await SapiActive(); var command = await LbiRequest(ReviewerLifecycleAction.Suspend);
        await Sql("CREATE FUNCTION fail_sapi() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'fixture'; END $$; REVOKE ALL ON FUNCTION fail_sapi() FROM PUBLIC; CREATE TRIGGER fail_sapi BEFORE INSERT ON \"ReviewV2DenialEffects\" FOR EACH ROW EXECUTE FUNCTION fail_sapi()");
        await SapiError(await SapiPost(command), 503, "operation_unavailable"); await LbiCounts(4, 4);
        using var doc = JsonDocument.Parse(await securityClient.GetStringAsync(SapiPath())); Assert.Equal("Active", doc.RootElement.GetProperty("state").GetString());
    }
    [ReviewPersistenceDatabaseFact]
    public async Task SapiActualAuthorityLockWaitReloadsCommittedRevocation()
    {
        await SapiSetup(); var command = await LbiRequest(ReviewerLifecycleAction.BindIdentity);
        await using var blocker = await Hold($"UPDATE \"ReviewAuthorities\" SET \"Active\"=false WHERE \"Subject\"='{proposer.Actor.Subject}'");
        var work = SapiPost(command); await WaitForLock(ReviewStorageRole.LifecycleV2); await End(blocker);
        await SapiError(await work, 403, "access_denied"); await LbiCounts(0, 0);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task SapiCurrentReconciliationNeverTurnsUnknownOrFavorableProbeIntoLogoutSuccess()
    {
        await SapiSetup(); await SapiActive(); Assert.Equal(HttpStatusCode.OK, (await SapiPost(await LbiRequest(ReviewerLifecycleAction.Suspend))).StatusCode);
        await using var db = Owner(); var effect = await db.Set<ReviewV2DenialEffectRow>().FirstAsync();
        clock.Set(DateTimeOffset.UtcNow); var outbox = new PostgresReviewV2Outbox(privateSources[ReviewV2PrivateRole.Outbox], OutboxBudget(), clock);
        Assert.Null((await outbox.ChangeAsync(effect.Id, 0, new(ReviewV2OutboxAction.Claim, Guid.NewGuid()))).Error); clock.Set(clock.GetUtcNow().AddSeconds(15));
        Assert.Null((await outbox.ChangeAsync(effect.Id, 1, new(ReviewV2OutboxAction.Expire, Guid.Empty))).Error);
        Assert.Null((await outbox.ChangeAsync(effect.Id, 2, new(ReviewV2OutboxAction.Probe, Guid.Empty, true, false, H("fixture-evidence")))).Error);
        using var doc = JsonDocument.Parse(await securityClient.GetStringAsync(SapiPath())); Assert.Equal("Blocked", doc.RootElement.GetProperty("reconciliation").GetString()); await LbiCounts(5, 4, 2);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task SapiWireSchemaSizeMediaRawPathAndReasonFailuresWriteNothing()
    {
        await SapiSetup(); var command = await LbiRequest(ReviewerLifecycleAction.BindIdentity); var body = SapiBody(command);
        await SapiError(await securityClient.PostAsync(SapiPath("/transitions"), new StringContent("{}")), 415, "unsupported_media");
        await SapiError(await securityClient.PostAsync(SapiPath("/transitions"), new StringContent(new string('x', 4097), Encoding.UTF8, "application/json")), 413, "request_too_large");
        body["actor"] = "untrusted"; await SapiError(await securityClient.PostAsync(SapiPath("/transitions"), new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")), 400, "invalid_request");
        body = SapiBody(command); body["reasonCode"] = "unreviewed_reason"; await SapiError(await securityClient.PostAsync(SapiPath("/transitions"), new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")), 400, "invalid_request");
        await SapiError(await securityClient.GetAsync(SapiPath()+"?scope=other"), 400, "invalid_request"); await LbiCounts(0, 0);
        await SapiError(await securityClient.PostAsync(SapiPath("/transitions"), SapiChunked.Json(new string('x',4097))), 413, "request_too_large");
    }
    [ReviewPersistenceDatabaseFact]
    public async Task SapiStartupRejectsReaderOvergrantBeforeServing()
    {
        await SapiSetup(false, start: false); await Sql($"GRANT SELECT ON \"ReviewV2SessionSecrets\" TO \"review_lifecyclereaderv2_{id}\"");
        Assert.ThrowsAny<InvalidOperationException>(() => securityFactory!.PrivateClient());
    }
    [ReviewPersistenceDatabaseFact]
    public async Task SapiStartupRejectsMixedPurposeMissingWriterAndBrokerFlags()
    {
        foreach (var extra in new[] { new Dictionary<string,string> { ["ReviewV2:ReadEnabled"] = "true" }, new() { ["ReviewV2:AttestationsEnabled"] = "true" },
            new() { ["ReviewV2:SecurityTransitionsEnabled"] = "true" }, new() { ["ConnectionStrings:ReviewV2Lifecycle"] = owner } })
        { await SapiSetup(false, extra, false); Assert.ThrowsAny<InvalidOperationException>(() => securityFactory!.PrivateClient()); await CloseSecurityApiAsync(); }
    }
    [ReviewPersistenceDatabaseFact]
    public async Task SapiWrongPrivateProofKeyFailsGenericallyWithoutStateOrCredentialLeak()
    {
        await SapiSetup(true, new Dictionary<string,string> { ["ReviewV2:SecurityProofKey"] = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) });
        var command = await LbiRequest(ReviewerLifecycleAction.BindIdentity); await SapiError(await SapiPost(command), 503, "operation_unavailable"); await LbiCounts(0, 0);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task SapiSecurityPurposeRateWindowIsBoundedAndHasNoWrites()
    {
        await SapiSetup(false); for (var i = 0; i < 60; i++) Assert.Equal(HttpStatusCode.OK, (await securityClient.GetAsync(SapiPath())).StatusCode);
        await SapiError(await securityClient.GetAsync(SapiPath()), 429, "rate_limited"); await LbiCounts(0, 0);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task SapiCurrentIndependentReviewerLossRemovesActivateAndDeniesFreshProof()
    {
        await SapiSetup();
        foreach (var action in new[] { ReviewerLifecycleAction.BindIdentity, ReviewerLifecycleAction.ValidateMfa, ReviewerLifecycleAction.Review })
        { clock.Set(DateTimeOffset.UtcNow); SapiAuthenticate(action == ReviewerLifecycleAction.Review ? peer : proposer); Assert.Equal(HttpStatusCode.OK, (await SapiPost(await LbiRequest(action))).StatusCode); }
        await SetGrant(peer with { Active = false }); SapiAuthenticate();
        using var context = JsonDocument.Parse(await securityClient.GetStringAsync(SapiPath()));
        Assert.DoesNotContain(context.RootElement.GetProperty("actions").EnumerateArray(), x => x.GetProperty("action").GetString() == "Activate");
        clock.Set(DateTimeOffset.UtcNow); await SapiError(await SapiPost(await LbiRequest(ReviewerLifecycleAction.Activate)), 409, "binding_conflict"); await LbiCounts(3, 3);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task SapiLatestDenialCannotHideEarlierUnsafeProviderSubjectWork()
    {
        await SapiSetup(); await SapiActive(); Assert.Equal(HttpStatusCode.OK, (await SapiPost(await LbiRequest(ReviewerLifecycleAction.Suspend))).StatusCode);
        await using var db = Owner(); var older = await db.Set<ReviewV2DenialEffectRow>().FirstAsync(); clock.Set(DateTimeOffset.UtcNow);
        var outbox = new PostgresReviewV2Outbox(privateSources[ReviewV2PrivateRole.Outbox], OutboxBudget(), clock);
        Assert.Null((await outbox.ChangeAsync(older.Id, 0, new(ReviewV2OutboxAction.Claim, Guid.NewGuid()))).Error); clock.Set(clock.GetUtcNow().AddSeconds(15));
        Assert.Null((await outbox.ChangeAsync(older.Id, 1, new(ReviewV2OutboxAction.Expire, Guid.Empty))).Error);
        var command = await LbiRequest(ReviewerLifecycleAction.Revoke); Assert.Equal(HttpStatusCode.OK, (await SapiPost(command)).StatusCode);
        foreach (var effect in await db.Set<ReviewV2DenialEffectRow>().AsNoTracking().Where(x => x.OperationId == command.OperationId).ToArrayAsync())
        {
            var lease = Guid.NewGuid(); Assert.Null((await outbox.ChangeAsync(effect.Id, 0, new(ReviewV2OutboxAction.Claim, lease))).Error);
            Assert.Null((await outbox.ChangeAsync(effect.Id, 1, new(ReviewV2OutboxAction.Settle, lease, true, true, H("synthetic-postcondition")))).Error);
        }
        using var context = JsonDocument.Parse(await securityClient.GetStringAsync(SapiPath())); Assert.Equal("Blocked", context.RootElement.GetProperty("reconciliation").GetString());
        await LbiCounts(6, 4, 4);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task SapiSelfDenialReturnsInitialReceiptThenLosesOrdinaryReplayAccess()
    {
        await SapiSetup(); await SapiActive(); await using var db = Owner();
        var self = ReviewSnapshotCodec.Authority(await db.Set<ReviewAuthorityRow>().AsNoTracking().SingleAsync(x => x.EnrollmentId == candidate.Id));
        clock.Set(DateTimeOffset.UtcNow); await Session(self, ReviewV2Purpose.SecurityManagement); SapiAuthenticate(self);
        var command = await LbiRequest(ReviewerLifecycleAction.Revoke, actorOverride: self); Assert.Equal(HttpStatusCode.OK, (await SapiPost(command)).StatusCode);
        await SapiError(await SapiPost(command), 403, "access_denied");
        await SapiError(await securityClient.GetAsync(SapiPath("/operations/" + command.OperationId)), 403, "access_denied");
        SapiAuthenticate(); await SapiError(await securityClient.GetAsync(SapiPath("/operations/" + command.OperationId)), 404, "resource_unavailable"); await LbiCounts(5, 4, 2);
    }
    private sealed class SapiChunked(string value) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => stream.WriteAsync(Encoding.UTF8.GetBytes(value)).AsTask();
        protected override bool TryComputeLength(out long length) { length = 0; return false; }
        public static SapiChunked Json(string value) { var c = new SapiChunked(value); c.Headers.ContentType = new("application/json"); return c; }
    }
}
