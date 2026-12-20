using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;

namespace Merchora.Tests.Live;

public sealed partial class ReviewV2ApiDatabaseTests
{
    private string decisionSource = "";
    private async Task ProvisionDecisions()
    {
        var role = "review_decision_" + id; var password = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)); roles.Add(role);
        await Sql($"CREATE ROLE \"{role}\" LOGIN NOINHERIT PASSWORD '{password}'");
        await using (var db = new NpgsqlConnection(owner)) { await db.OpenAsync(); await ReviewPersistencePrivileges.GrantAsync(db, Schema, role, ReviewStorageRole.Decision); }
        decisionSource = new NpgsqlConnectionStringBuilder(owner) { Username = role, Password = password }.ConnectionString;
        await using (var db = Owner()) {
            var revision = (await db.SellerProfiles.SingleAsync(x => x.Id == seller.Id)).VerificationRevision;
            db.Add(new ReviewV2ManagedCase { SellerId = seller.Id, CaseId = review.Id, ScopeId = scope, CutoverId = Guid.NewGuid(), LegacyRevision = revision });
            db.Add(new ReviewV2DecisionGrant { ScopeId = scope, Issuer = Issuer, Subject = decider.Actor.Subject, EnrollmentId = decider.EnrollmentId, Generation = decider.Generation,
                GrantRevision = decider.GrantRevision, Permissions = 3 }); await db.SaveChangesAsync();
        }
    }
    private async Task EnableDecisions()
    {
        await ProvisionDecisions(); client.Dispose(); await factory.DisposeAsync(); factory = new ReviewV2ApiFactory { Id = id, Scope = scope, Database = reader, Extra = new Dictionary<string,string> {
            ["ReviewV2:DecisionEnabled"] = "true", ["ConnectionStrings:ReviewV2Decisions"] = decisionSource } }; client = factory.CreateClient(); DecisionAuthenticate();
    }
    private void DecisionAuthenticate(string subject = "fixture-decider") => Authenticate(subject, "review.read", "review.decide", "review.decision.suspend", "review.decision.reopen");
    private async Task<JsonObject> DecisionBody(string action = "Approve", Guid? operation = null)
    {
        var context = await Get(Path());
        return new JsonObject { ["contractVersion"] = "2", ["operationId"] = (operation ?? Guid.NewGuid()).ToString(), ["binding"] = JsonNode.Parse(context.GetProperty("binding").GetRawText()),
            ["command"] = action, ["reasonCode"] = "fixture_" + action.ToLowerInvariant(), ["completionId"] = action == "Approve" ? completionId.ToString() : null };
    }
    private async Task<JsonElement> DecisionPost(JsonObject body, int status = 200)
    {
        using var response = await client.PostAsync(Path("/decisions"), new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"));
        Assert.Equal(status, (int)response.StatusCode); Assert.Equal("no-store", response.Headers.CacheControl?.ToString()); var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.True(ReviewV2Wire.TryRoute("POST", Path("/decisions"), out var route)); Assert.Null(ReviewV2Wire.ParseRequest(route!, "application/json", Encoding.UTF8.GetBytes(body.ToJsonString()), out var command));
        Assert.True(status == 200 ? ReviewV2Wire.ValidateSuccess(route!, bytes, command) : ReviewV2Wire.ValidateError(status, bytes));
        var text = Encoding.UTF8.GetString(bytes); foreach (var forbidden in new[] { "private-v2-marker", "fixture-decider", "fixture-completer", "AuthorityDigest", "eyJ" }) Assert.DoesNotContain(forbidden, text);
        return JsonDocument.Parse(bytes).RootElement.Clone();
    }
    [ReviewV2ApiDatabaseFact]
    public async Task V2DecisionsExecuteAllFiveEdgesWithoutChangingReadinessStoresOrLegacyHistory()
    {
        await EnableDecisions(); var actions = new[] { "Approve", "Suspend", "Reopen", "Reject", "Reopen" }; var expected = 0;
        foreach (var action in actions) {
            var body = await DecisionBody(action); var result = await DecisionPost(body); expected++;
            Assert.Equal(expected.ToString(CultureInfo.InvariantCulture), result.GetProperty("receipt").GetProperty("revision").GetString());
            Assert.True((await DecisionPost(body)).GetProperty("replayed").GetBoolean());
        }
        await DecisionPost(await DecisionBody(), 409); // Reopen invalidates the old revision-bound completion.
        await using var db = Owner(); Assert.Equal(5, await db.Set<ReviewV2DecisionReceiptRow>().CountAsync()); Assert.Equal(6, await db.Set<ReviewOperationRow>().CountAsync());
        Assert.Equal(6, await db.Set<ReviewAuditRow>().CountAsync()); Assert.Equal(0, await db.Set<SellerVerificationEvent>().CountAsync());
        var target = await db.SellerProfiles.SingleAsync(x => x.Id == seller.Id); Assert.Equal(SellerVerificationStatus.PendingVerification, target.VerificationStatus); Assert.Equal(5, target.VerificationRevision);
        Assert.False((await db.Set<SellerVerificationCase>().SingleAsync(x => x.Id == review.Id)).ReviewCompleted);
        Assert.All(await db.Stores.ToArrayAsync(), x => Assert.Equal(StorePublicationStatus.Unpublished, x.PublicationStatus));
        Assert.Equal("Stale", (await Get(Path("/completions/" + completionId + "/context"))).GetProperty("state").GetString());
    }
    [ReviewV2ApiDatabaseFact]
    public async Task V2ApprovalRequiresCurrentIndependentHumanAndSignedGrantedDecide()
    {
        await EnableDecisions(); var body = await DecisionBody(); var before = await Snapshot();
        Authenticate("fixture-decider", "review.read"); await DecisionPost(body, 403); Assert.Equal(before, await Snapshot());
        DecisionAuthenticate("fixture-completer"); await DecisionPost(body, 409); Assert.Equal(before, await Snapshot());
        DecisionAuthenticate(); await SetAuthority(decider with { HumanReference = completer.HumanReference }); before = await Snapshot(); await DecisionPost(body, 409); Assert.Equal(before, await Snapshot());
        await SetAuthority(decider); await SetAuthority(decider with { Conflicts = new(decider.Actor, new(Issuer, "fixture-conflict-peer"), true, true, 1, [seller.UserProfileId], []) });
        before = await Snapshot(); await DecisionPost(body, 403); Assert.Equal(before, await Snapshot());
    }
    [ReviewV2ApiDatabaseFact]
    public async Task V2ApprovalRejectsRevokedCompleterStaleBindingsAndChangedCompletion()
    {
        await EnableDecisions(); var body = await DecisionBody();
        foreach (var changed in new[] { completer with { Active = false }, completer with { GrantRevision = 2 }, completer with { CoverageValidUntil = now.AddSeconds(-1) } }) {
            await SetAuthority(changed); var before = await Snapshot(); await DecisionPost(body, 409); Assert.Equal(before, await Snapshot());
        }
        await SetAuthority(completer); var wrong = (JsonObject)body.DeepClone(); wrong["binding"]!["selectionRevision"] = "2"; await DecisionPost(wrong, 409);
        wrong = (JsonObject)body.DeepClone(); wrong["completionId"] = Guid.NewGuid().ToString(); await DecisionPost(wrong, 409);
        await Sql("UPDATE \"ReviewInputs\" SET \"Revision\"=\"Revision\"+1"); var snapshot = await Snapshot(); await DecisionPost(body, 409); Assert.Equal(snapshot, await Snapshot());
    }
    [ReviewV2ApiDatabaseFact]
    public async Task V2DecisionConcurrentExactReplaySurvivesRetirementButNotCurrentReadLoss()
    {
        await EnableDecisions(); var body = await DecisionBody(); var responses = await Task.WhenAll(DecisionPost(body), DecisionPost(body)); Assert.Single(responses, x => !x.GetProperty("replayed").GetBoolean());
        var wrong = (JsonObject)body.DeepClone(); wrong["completionId"] = Guid.NewGuid().ToString(); await DecisionPost(wrong, 409);
        await SetAuthority(decider with { Capabilities = ReviewCapability.Read }); Authenticate("fixture-decider", "review.read");
        await SetAuthority(completer with { Active = false }); await Sql("UPDATE \"ReviewScopes\" SET \"State\"=3; UPDATE \"ReviewInputs\" SET \"Revision\"=\"Revision\"+1");
        var before = await Snapshot(); var replay = await DecisionPost(body); Assert.True(replay.GetProperty("replayed").GetBoolean());
        Assert.Equal(replay.GetProperty("receipt").GetRawText(), (await Get(Path("/operations/" + body["operationId"]!.GetValue<string>()))).GetProperty("receipt").GetRawText()); Assert.Equal(before, await Snapshot());
        DecisionAuthenticate("fixture-completer"); await Get(Path("/operations/" + body["operationId"]!.GetValue<string>()), 403);
        DecisionAuthenticate(); await SetAuthority(decider with { Active = false }); before = await Snapshot(); await DecisionPost(body, 403); Assert.Equal(before, await Snapshot());
    }
    [ReviewV2ApiDatabaseFact]
    public async Task V2DecisionAuditFailureRollsBackAndRawStatusUpdateCannotBypassAtomicReceipt()
    {
        await EnableDecisions(); var body = await DecisionBody(); var before = await Snapshot();
        foreach (var table in new[] { "ReviewAudit", "ReviewV2DecisionReceipts" }) {
            await Sql($"ALTER TABLE \"{table}\" ADD CONSTRAINT fixture_fail CHECK (false) NOT VALID"); await DecisionPost(body, 503); Assert.Equal(before, await Snapshot());
            await Sql($"ALTER TABLE \"{table}\" DROP CONSTRAINT fixture_fail");
        }
        await using var db = new NpgsqlConnection(decisionSource); await db.OpenAsync(); await ReviewPersistencePrivileges.ValidateAsync(db, Schema, ReviewStorageRole.Decision);
        await using (var update = new NpgsqlCommand("UPDATE \"SellerProfiles\" SET \"VerificationStatus\"=1,\"VerificationRevision\"=1 WHERE \"Id\"=@id", db)) {
            update.Parameters.AddWithValue("id", seller.Id); Assert.Equal(PostgresErrorCodes.CheckViolation, (await Assert.ThrowsAsync<PostgresException>(async () => await update.ExecuteNonQueryAsync())).SqlState);
        }
        Assert.Equal(before, await Snapshot()); await DecisionPost(body);
    }
    [ReviewV2ApiDatabaseFact]
    public async Task V2DecisionSpecialPermissionsCannotAliasAuthorityDenialOrOldGrantMasks()
    {
        await EnableDecisions(); await DecisionPost(await DecisionBody()); var suspend = await DecisionBody("Suspend");
        await SetAuthority(decider with { Capabilities = ReviewCapability.Read | ReviewCapability.SuspendAuthority }); Authenticate("fixture-decider", "review.read", "review.decide");
        var before = await Snapshot(); await DecisionPost(suspend, 403); Assert.Equal(before, await Snapshot());
        Authenticate("fixture-decider", "review.read", "review.decision.suspend"); await using (var db = Owner()) await db.Set<ReviewV2DecisionGrant>().ExecuteUpdateAsync(x => x.SetProperty(g => g.Generation, 2));
        before = await Snapshot(); await DecisionPost(suspend, 403); Assert.Equal(before, await Snapshot());
        await using (var db = Owner()) await db.Set<ReviewV2DecisionGrant>().ExecuteUpdateAsync(x => x.SetProperty(g => g.Generation, 1));
        await DecisionPost(suspend); // Only the separate exact case permission intersects here.
    }
    [ReviewV2ApiDatabaseFact]
    public async Task V2ManagedFenceDeniesLegacyReadsReceiptsReplayAndRawLedgerBypass()
    {
        await EnableDecisions(); var role = "legacy_fence_" + id; var password = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)); roles.Add(role);
        await Sql($"CREATE ROLE \"{role}\" LOGIN NOINHERIT PASSWORD '{password}'");
        await using (var db = new NpgsqlConnection(owner)) { await db.OpenAsync(); await VerificationRuntimePrivileges.GrantAsync(db, Schema, role); }
        var source = new NpgsqlConnectionStringBuilder(owner) { Username = role, Password = password }.ConnectionString;
        await VerificationCommandRoleBoundary.ValidateAsync(source, Schema, "writer", default);
        await using (var db = Owner()) {
            db.AddRange(new VerificationReviewerGrant { Issuer = Issuer, Subject = decider.Actor.Subject, Active = true, Revision = 1, Permissions = 15 },
                new VerificationReviewerConflict { Issuer = Issuer, Subject = decider.Actor.Subject, ReviewedByIssuer = Issuer, ReviewedBySubject = "fixture-peer", Active = true, CoverageReviewed = true, Revision = 1, PublicProfileIds = [], RelatedSellerIds = [] });
            await db.SaveChangesAsync();
        }
        var policyLegacy = new VerificationDecisionPolicy(Issuer, PublicIssuer, "merchora-admin-api", "fixture-admin-web", new([new("fixture_reject", VerificationCommand.Reject)]));
        var auth = new VerificationAuthentication(decider.Actor, "merchora-admin-api", "fixture-admin-web", VerificationDecisionPolicy.RequiredAssurance, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(2), true, true, (VerificationPermission)15);
        var options = new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql(source).Options; var before = await Snapshot();
        var denied = await new PostgresVerificationDecisions(options, policyLegacy, TimeProvider.System).DecideAsync(new(Guid.NewGuid(), seller.Id, review.Id, 0, VerificationCommand.Reject, "fixture_reject"), auth);
        Assert.Equal(VerificationPersistenceError.Unavailable, denied.Error);
        await using (var db = new PlatformDbContext(options)) {
            var reads = new VerificationReads(db, policyLegacy, TimeProvider.System); Assert.Null((await reads.FindAsync(auth, seller.Id, default)).Value);
        }
        var commands = new VerificationCommands(new(options, options, options), policyLegacy, VerificationReasonCatalog.Empty, TimeProvider.System);
        Assert.Equal(VerificationPersistenceError.Unavailable, (await commands.ContextAsync(seller.Id, auth, default)).Error);
        Assert.Equal(VerificationPersistenceError.Unavailable, (await commands.ReceiptAsync(seller.Id, operationId, auth, default)).Error);
        await using (var db = new PlatformDbContext(options)) {
            await using var tx = await db.Database.BeginTransactionAsync();
            await db.SellerProfiles.Where(x => x.Id == seller.Id).ExecuteUpdateAsync(x => x.SetProperty(s => s.VerificationStatus, SellerVerificationStatus.Rejected).SetProperty(s => s.VerificationRevision, 1));
            db.Add(new SellerVerificationEvent { Id = Guid.NewGuid(), OperationId = Guid.NewGuid(), SellerId = seller.Id, CaseId = review.Id, TenantId = tenant.Id,
                ActorIssuer = Issuer, ActorSubject = decider.Actor.Subject, Command = 1, ReasonCode = "fixture_reject", PreviousStatus = SellerVerificationStatus.PendingVerification,
                NextStatus = SellerVerificationStatus.Rejected, ExpectedRevision = 0, NextRevision = 1, DecidedAt = now, AuthenticatedAt = now, Assurance = VerificationDecisionPolicy.RequiredAssurance, GrantRevision = 1, ConflictDeclarationRevision = 1 });
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync()); Assert.Equal(PostgresErrorCodes.CheckViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState); await tx.RollbackAsync();
        }
        Assert.Equal(before, await Snapshot());
        await Sql($"REVOKE USAGE ON SCHEMA \"{Schema}\" FROM \"{role}\"");
        await using (var revoked = new NpgsqlConnection(source)) {
            await revoked.OpenAsync(); await using var query = new NpgsqlCommand($"SELECT * FROM \"{Schema}\".\"SellerProfiles\"", revoked);
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await Assert.ThrowsAsync<PostgresException>(async () => await query.ExecuteNonQueryAsync())).SqlState);
        }
        await DecisionPost(await DecisionBody());
    }
    [ReviewV2ApiDatabaseFact]
    public async Task V2DecisionRechecksCompleterRevocationAfterAnObservedAuthorityLockWait()
    {
        await EnableDecisions(); var body = await DecisionBody();
        await using var held = Owner(); await using var tx = await held.Database.BeginTransactionAsync();
        var authority = await held.Set<ReviewAuthorityRow>().SingleAsync(x => x.Subject == completer.Actor.Subject);
        authority.Active = false; authority.GrantPayload = ReviewSnapshotCodec.Authority(completer with { Active = false }); await held.SaveChangesAsync();
        var pending = DecisionPost(body, 409); var observed = false;
        await using (var monitor = new NpgsqlConnection(owner)) {
            await monitor.OpenAsync(); for (var attempt = 0; attempt < 25; attempt++) {
                await using var wait = new NpgsqlCommand("SELECT EXISTS(SELECT 1 FROM pg_stat_activity WHERE usename=@role AND wait_event_type='Lock')", monitor);
                wait.Parameters.AddWithValue("role", "review_decision_" + id); if (await wait.ExecuteScalarAsync() is true) { observed = true; break; } await Task.Delay(40);
            }
        }
        Assert.True(observed); await tx.CommitAsync(); var before = await Snapshot(); await pending; Assert.Equal(before, await Snapshot());
    }
    [ReviewV2ApiDatabaseFact]
    public async Task V2DecisionPrivilegeOvergrantAndPopulatedCutoverDowngradeFailClosed()
    {
        await EnableDecisions(); var body = await DecisionBody(); var before = await Snapshot();
        await Sql($"GRANT UPDATE (\"GrantPayload\") ON \"ReviewAuthorities\" TO \"review_decision_{id}\""); await DecisionPost(body, 503); Assert.Equal(before, await Snapshot());
        await Sql($"REVOKE UPDATE (\"GrantPayload\") ON \"ReviewAuthorities\" FROM \"review_decision_{id}\"");
        await using (var db = Owner()) {
            var error = await Assert.ThrowsAsync<PostgresException>(() => db.GetService<IMigrator>().MigrateAsync("20261216152607_ReviewV2ReferenceReceipts")); Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
            await db.Database.MigrateAsync(); // Restore earlier empty additions after the populated boundary refuses.
        }
        Assert.Equal(before, await Snapshot()); await DecisionPost(body);
    }
    [ReviewV2ApiDatabaseFact]
    public async Task V2CutoverPreservesOriginalLegacyHistoryAndRejectsCrossFormatOperationReuse()
    {
        var legacyOperation = Guid.NewGuid(); var eventId = Guid.NewGuid();
        await using (var db = Owner()) {
            await using var tx = await db.Database.BeginTransactionAsync();
            await db.SellerProfiles.Where(x => x.Id == seller.Id).ExecuteUpdateAsync(x => x.SetProperty(s => s.VerificationStatus, SellerVerificationStatus.Rejected).SetProperty(s => s.VerificationRevision, 1));
            db.Add(new SellerVerificationEvent { Id = eventId, OperationId = legacyOperation, SellerId = seller.Id, CaseId = review.Id, TenantId = tenant.Id,
                ActorIssuer = Issuer, ActorSubject = decider.Actor.Subject, Command = 1, ReasonCode = "fixture_reject", PreviousStatus = SellerVerificationStatus.PendingVerification,
                NextStatus = SellerVerificationStatus.Rejected, ExpectedRevision = 0, NextRevision = 1, DecidedAt = now, AuthenticatedAt = now, Assurance = VerificationDecisionPolicy.RequiredAssurance,
                GrantRevision = 1, ConflictDeclarationRevision = 1 }); await db.SaveChangesAsync(); await tx.CommitAsync();
        }
        await EnableDecisions(); var body = await DecisionBody("Reopen", legacyOperation); var before = await Snapshot(); await DecisionPost(body, 409); Assert.Equal(before, await Snapshot());
        await Get(Path("/operations/" + legacyOperation), 404); body["operationId"] = Guid.NewGuid().ToString(); await DecisionPost(body);
        await using var check = Owner(); var original = await check.Set<SellerVerificationEvent>().SingleAsync(); Assert.Equal(eventId, original.Id); Assert.Equal(legacyOperation, original.OperationId); Assert.Equal(1, original.NextRevision);
        Assert.Equal(0, (await check.Set<ReviewOperationRow>().SingleAsync(x => x.OperationId == legacyOperation)).Kind);
        Assert.Equal(1, (await check.Set<ReviewV2ManagedCase>().SingleAsync()).LegacyRevision);
        Assert.Equal(2, (await check.SellerProfiles.SingleAsync(x => x.Id == seller.Id)).VerificationRevision);
    }
    [ReviewV2ApiDatabaseFact]
    public async Task V2CutoverRejectsUnreconciledHistoryBeforeAnyManagedRootIsCreated()
    {
        await Sql("UPDATE \"SellerProfiles\" SET \"VerificationRevision\"=1,\"VerificationStatus\"=1 WHERE \"Id\"='" + seller.Id + "'");
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => EnableDecisions()); Assert.Equal(PostgresErrorCodes.CheckViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
        await using var db = Owner(); Assert.Empty(await db.Set<ReviewV2ManagedCase>().ToArrayAsync()); Assert.Empty(await db.Set<ReviewV2DecisionGrant>().ToArrayAsync());
    }
    [ReviewV2ApiDatabaseFact]
    public async Task V2DecisionMigrationEmptyDownUpPreservesPriorCompletionAndRequiresExplicitRoleProvisioning()
    {
        var before = await Snapshot();
        await using (var db = Owner()) await db.GetService<IMigrator>().MigrateAsync("20261216152607_ReviewV2ReferenceReceipts");
        await using (var unavailable = NewFactory()) Assert.Throws<InvalidOperationException>(() => unavailable.CreateClient());
        await using (var db = Owner()) await db.Database.MigrateAsync();
        foreach (var kind in new[] { "reader", "completion" }) await Sql($"GRANT SELECT ON \"ReviewV2ManagedCases\",\"ReviewV2DecisionGrants\",\"ReviewV2DecisionReceipts\" TO \"review_{kind}_{id}\"");
        Assert.Equal(before, await Snapshot()); await Get(Path()); await EnableDecisions(); await DecisionPost(await DecisionBody());
    }
    [ReviewV2ApiDatabaseFact]
    public async Task V2CompetingDecisionOperationsAtOneRevisionHaveOneAtomicWinner()
    {
        await EnableDecisions(); var approve = await DecisionBody(); var reject = await DecisionBody("Reject");
        var responses = await Task.WhenAll(new[] { approve, reject }.Select(x => client.PostAsync(Path("/decisions"), new StringContent(x.ToJsonString(), Encoding.UTF8, "application/json"))));
        try { Assert.Single(responses, x => (int)x.StatusCode == 200); Assert.Single(responses, x => (int)x.StatusCode == 409); }
        finally { foreach (var response in responses) response.Dispose(); }
        await using var db = Owner(); Assert.Single(await db.Set<ReviewV2DecisionReceiptRow>().ToArrayAsync()); Assert.Equal(2, await db.Set<ReviewOperationRow>().CountAsync());
        Assert.Equal(2, await db.Set<ReviewAuditRow>().CountAsync()); Assert.Equal(1, (await db.SellerProfiles.SingleAsync(x => x.Id == seller.Id)).VerificationRevision);
    }
    [ReviewV2ApiDatabaseFact]
    public async Task V2ApprovalReloadsWithdrawalAfterAnObservedCompletionLockWait()
    {
        await EnableDecisions(); var body = await DecisionBody();
        await using var held = Owner(); await using var tx = await held.Database.BeginTransactionAsync();
        var row = await held.Set<ReviewCompletionRow>().SingleAsync(); row.Payload = ReviewSnapshotCodec.Write(completed! with { Withdrawn = true }); await held.SaveChangesAsync();
        var pending = DecisionPost(body, 409); var observed = false;
        await using (var monitor = new NpgsqlConnection(owner)) {
            await monitor.OpenAsync(); for (var attempt = 0; attempt < 25; attempt++) {
                await using var wait = new NpgsqlCommand("SELECT EXISTS(SELECT 1 FROM pg_stat_activity WHERE usename=@role AND wait_event_type='Lock')", monitor);
                wait.Parameters.AddWithValue("role", "review_decision_" + id); if (await wait.ExecuteScalarAsync() is true) { observed = true; break; } await Task.Delay(40);
            }
        }
        Assert.True(observed); await tx.CommitAsync(); var before = await Snapshot(); await pending; Assert.Equal(before, await Snapshot());
    }
}
