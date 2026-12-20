using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Merchora.Application;
using Merchora.Application.ReviewV2;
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
    private PostgresReviewStore V2Store(ReviewStorageRole role) => new(sources[role], role, G(1),
        new(Issuer, PublicIssuer, "merchora-review-api-v2", "fixture-review-web-v2"), TimeSpan.FromMinutes(20), clock);
    private ReviewV2CallerFacts V2Caller(ReviewAuthority? actor = null, bool readOnly = false)
    {
        var time = clock.GetUtcNow(); Assert.True(ReviewV2RoleMapping.TryMap(ReviewV2Purpose.BusinessReview,
            readOnly ? ["review.read"] : ["review.read", "review.complete"], out var mapped));
        return new((actor ?? completer).Actor, ReviewV2Purpose.BusinessReview, "fixture-review-web-v2", "merchora-review-api-v2", new('a', 64),
            VerificationDecisionPolicy.RequiredAssurance, time.AddMinutes(-1), time.AddMinutes(-1), time.AddMinutes(4), mapped!);
    }
    private ReviewV2Route V2Route(string suffix = "/completions", string method = "POST", Guid? targetSeller = null, Guid? targetCase = null)
    {
        Assert.True(ReviewV2Wire.TryRoute(method, $"/api/admin/v2/seller-verifications/{targetSeller ?? seller.Id:D}/cases/{targetCase ?? review.Id:D}{suffix}", out var route)); return route!;
    }
    private async Task MapV2(long revision = 0, Guid? reference = null, string? digest = null)
    {
        await using var db = Owner(); var evidence = Evidence();
        db.Add(new ReviewV2ReferenceRow { ReferenceId = reference ?? G(900), ScopeId = G(1), SellerId = seller.Id, CaseId = review.Id, InputRevision = revision,
            CriterionCode = evidence.CriterionCode, EvidenceId = evidence.Id, ObjectVersion = evidence.ObjectVersion, EvidenceDigest = digest ?? evidence.Digest });
        await db.SaveChangesAsync();
    }
    private async Task<ReviewV2CompletionCommand> V2Request(Guid? operation = null, Guid? completion = null, Guid? reference = null,ReviewV2Route? route=null)
    {
        var input = await Input(); var binding = input.Binding(policy, Selection(policy));
        string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
        var body = new JsonObject { ["contractVersion"] = "2", ["operationId"] = (operation ?? Guid.NewGuid()).ToString(), ["completionId"] = (completion ?? Guid.NewGuid()).ToString(),
            ["binding"] = new JsonObject { ["sellerRevision"] = Number(binding.SellerRevision), ["inputRevision"] = Number(binding.InputRevision), ["policyId"] = binding.PolicyId.ToString(),
                ["policyVersion"] = Number(binding.PolicyVersion), ["selectionRevision"] = Number(binding.SelectionRevision), ["policyDigest"] = binding.PolicyDigest, ["bundleDigest"] = binding.BundleDigest },
            ["findings"] = new JsonArray(new JsonObject { ["criterionCode"] = "fixture_identity", ["outcome"] = "Satisfied", ["evidenceRef"] = (reference ?? G(900)).ToString() }) };
        Assert.Null(ReviewV2Wire.ParseRequest(route??V2Route(), "application/json", Encoding.UTF8.GetBytes(body.ToJsonString()), out var command));
        return Assert.IsType<ReviewV2CompletionCommand>(command);
    }
    private async Task V2Effects(int count)
    {
        await Effects(count, count, count);
        await using var db = Owner(); Assert.Equal(count, await db.Set<ReviewV2CompletionReceiptRow>().CountAsync());
    }

    [ReviewPersistenceDatabaseFact]
    public async Task V2CompletionStoresCanonicalPinsAndMinimalOriginalReceipt()
    {
        await MapV2(); var command = await V2Request(); var caller = V2Caller();
        var result = await V2Store(ReviewStorageRole.Completion).CompleteV2Async(command, caller); Assert.True(result.Succeeded); Assert.False(result.Replayed);
        var receipt = result.Receipt!; Assert.Equal(command.OperationId, receipt.OperationId); Assert.Equal(command.CompletionId, receipt.CompletionId);
        Assert.Equal(command.Binding.InputRevision, receipt.InputRevision);
        var read = await V2Store(ReviewStorageRole.Reader).ReceiptV2Async(V2Route("/operations/" + command.OperationId, "GET"), caller); Assert.Equal(receipt, read.Receipt);
        var references = await V2Store(ReviewStorageRole.Reader).ReferencesV2Async(V2Route("/review-context", "GET"), caller);
        Assert.Null(references.Error); Assert.Equal(new ReviewV2PublicReference("fixture_identity", G(900)), Assert.Single(references.References));
        await using var db = Owner(); var stored = await db.Set<ReviewV2CompletionReceiptRow>().SingleAsync(); var op = await db.Set<ReviewOperationRow>().SingleAsync();
        Assert.True(ReviewV2Canonical.TryCommand(command, caller.Actor, out var digest)); Assert.Equal(digest, stored.CommandDigest); Assert.Equal(digest, op.BindingDigest);
        var enrollment = ReviewSnapshotCodec.Read<ReviewerEnrollment>((await db.Set<ReviewEnrollmentRow>().SingleAsync(x => x.Id == completer.EnrollmentId)).Payload);
        Assert.True(ReviewV2Canonical.TryAuthority(enrollment, completer, ReviewV2CaseDecisionPermission.None, out var pins));
        Assert.Equal(pins!.ContextDigest, stored.AuthorityContextDigest); Assert.Equal(pins.ProspectiveGrantDigest, stored.ProspectiveGrantDigest);
        var response = new JsonObject { ["contractVersion"] = "2", ["kind"] = "Completion", ["replayed"] = false, ["receipt"] = new JsonObject {
            ["eventId"] = receipt.EventId.ToString(), ["operationId"] = receipt.OperationId.ToString(), ["sellerId"] = receipt.SellerId.ToString(), ["caseId"] = receipt.CaseId.ToString(),
            ["completionId"] = receipt.CompletionId.ToString(), ["inputRevision"] = receipt.InputRevision.ToString(CultureInfo.InvariantCulture), ["recordedAt"] = receipt.RecordedAt.ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", CultureInfo.InvariantCulture) } };
        Assert.True(ReviewV2Wire.ValidateSuccess(command.Route, Encoding.UTF8.GetBytes(response.ToJsonString()), command));
        Assert.DoesNotContain("Digest", receipt.ToString()); Assert.DoesNotContain(caller.Actor.Subject, result.ToString()); await V2Effects(1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task V2ConcurrentExactReplayRejectsChangedBindingAndOtherActors()
    {
        await MapV2(); var command = await V2Request(); var store = V2Store(ReviewStorageRole.Completion);
        var results = await Task.WhenAll(store.CompleteV2Async(command, V2Caller()), store.CompleteV2Async(command, V2Caller()));
        Assert.All(results, r => Assert.True(r.Succeeded)); Assert.Single(results, r => r.Replayed); Assert.Equal(results[0].Receipt, results[1].Receipt);
        Assert.Equal(ReviewPersistenceError.OperationConflict, (await store.CompleteV2Async(await V2Request(command.OperationId), V2Caller())).Error);
        Assert.Equal(ReviewPersistenceError.OperationConflict, (await store.CompleteV2Async(command, V2Caller(decider))).Error);
        var reader = V2Store(ReviewStorageRole.Reader); var route = V2Route("/operations/" + command.OperationId, "GET");
        Assert.Equal(ReviewPersistenceError.Denied, (await reader.ReceiptV2Async(route, V2Caller(decider))).Error);
        Assert.Equal(ReviewPersistenceError.Denied, (await reader.ReceiptV2Async(V2Route("/operations/" + command.OperationId, "GET", G(99)), V2Caller())).Error);
        Assert.Equal(ReviewPersistenceError.Denied, (await reader.ReceiptV2Async(V2Route("/operations/" + Guid.NewGuid(), "GET"), V2Caller())).Error);
        Assert.Equal(ReviewPersistenceError.Denied, (await reader.ReceiptV2Async(route, V2Caller() with { Actor = Identity("missing") })).Error); await V2Effects(1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task V2CommittedReplaySurvivesRetirementReferenceChangeAndLostCompleteButNotReadRevocation()
    {
        await MapV2(); var command = await V2Request(); var store = V2Store(ReviewStorageRole.Completion); var first = await store.CompleteV2Async(command, V2Caller()); Assert.True(first.Succeeded);
        await SetGrant(completer with { Capabilities = ReviewCapability.Read, GrantRevision = 5 });
        await Sql("UPDATE \"ReviewScopes\" SET \"State\"=2; UPDATE \"ReviewInputs\" SET \"Revision\"=1");
        var replay = await store.CompleteV2Async(command, V2Caller(readOnly: true)); Assert.True(replay.Replayed); Assert.Equal(first.Receipt, replay.Receipt);
        Assert.Equal(first.Receipt, (await V2Store(ReviewStorageRole.Reader).ReceiptV2Async(V2Route("/operations/" + command.OperationId, "GET"), V2Caller(readOnly: true))).Receipt);
        Assert.False((await store.CompleteV2Async(await V2Request(), V2Caller())).Succeeded);
        await SetGrant(completer with { Active = false });
        Assert.Equal(ReviewPersistenceError.Denied, (await store.CompleteV2Async(command, V2Caller())).Error);
        Assert.Equal(ReviewPersistenceError.Denied, (await V2Store(ReviewStorageRole.Reader).ReceiptV2Async(V2Route("/operations/" + command.OperationId, "GET"), V2Caller())).Error);
        await using var db = Owner(); Assert.Single(await db.Set<ReviewV2CompletionReceiptRow>().ToArrayAsync()); Assert.Equal(baseline, await BusinessSnapshot());
    }

    [ReviewPersistenceDatabaseFact]
    public async Task V2ReferencesRequireExactCurrentCaseInputVersionDigestAndPublicHandle()
    {
        var reader = V2Store(ReviewStorageRole.Reader); var route = V2Route("/review-context", "GET");
        Assert.Equal(ReviewPersistenceError.Conflict, (await reader.ReferencesV2Async(route, V2Caller())).Error);
        await MapV2(); Assert.Null((await reader.ReferencesV2Async(route, V2Caller())).Error);
        Assert.Equal(ReviewPersistenceError.Conflict, (await V2Store(ReviewStorageRole.Completion).CompleteV2Async(await V2Request(reference: Evidence().Id), V2Caller())).Error);
        Assert.Equal(ReviewPersistenceError.Denied, (await reader.ReferencesV2Async(V2Route("/review-context", "GET", targetCase: G(999)), V2Caller())).Error);
        await Sql("UPDATE \"ReviewInputs\" SET \"Revision\"=1");
        Assert.Equal(ReviewPersistenceError.Conflict, (await reader.ReferencesV2Async(route, V2Caller())).Error);
        await MapV2(1, G(901), new('b', 64));
        Assert.Equal(ReviewPersistenceError.Conflict, (await reader.ReferencesV2Async(route, V2Caller())).Error);
        Assert.Equal(ReviewPersistenceError.Conflict, (await V2Store(ReviewStorageRole.Completion).CompleteV2Async(await V2Request(reference: G(901)), V2Caller())).Error);
        await using var db = Owner(); Assert.Empty(await db.Set<ReviewOperationRow>().ToArrayAsync()); Assert.Equal(baseline, await BusinessSnapshot());
    }

    [ReviewPersistenceDatabaseFact]
    public async Task V2RuntimeRolesCannotMintReferencesEditPinsOrReadAudit()
    {
        await MapV2(); foreach (var kind in Enum.GetValues<ReviewStorageRole>())
        {
            await using var connection = new NpgsqlConnection(sources[kind]); await connection.OpenAsync(); await ReviewPersistencePrivileges.ValidateAsync(connection, schema, kind);
            foreach (var sql in new[] { "UPDATE \"ReviewV2CompletionReceipts\" SET \"CommandDigest\"=repeat('a',64)", "DELETE FROM \"ReviewV2CompletionReceipts\"",
                "INSERT INTO \"ReviewV2References\" DEFAULT VALUES", "UPDATE \"ReviewV2References\" SET \"EvidenceId\"=gen_random_uuid()", "DELETE FROM \"ReviewV2References\"", "SELECT * FROM \"ReviewAudit\"", "SELECT \"ValidateReviewV2Receipt\"()" })
            { await using var query = new NpgsqlCommand(sql, connection); Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await Assert.ThrowsAsync<PostgresException>(async () => await query.ExecuteNonQueryAsync())).SqlState); }
            if (kind is ReviewStorageRole.Input or ReviewStorageRole.Lifecycle)
            { await using var query = new NpgsqlCommand("SELECT * FROM \"ReviewV2CompletionReceipts\"", connection); Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await Assert.ThrowsAsync<PostgresException>(async () => await query.ExecuteNonQueryAsync())).SqlState); }
        }
        var name = new NpgsqlConnectionStringBuilder(sources[ReviewStorageRole.Reader]).Username;
        await Sql($"GRANT UPDATE (\"CommandDigest\") ON \"ReviewV2CompletionReceipts\" TO \"{name}\"");
        await using var unsafeReader = new NpgsqlConnection(sources[ReviewStorageRole.Reader]); await unsafeReader.OpenAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => ReviewPersistencePrivileges.ValidateAsync(unsafeReader, schema, ReviewStorageRole.Reader)); await V2Effects(0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task V2AuditAndReceiptFailuresRollBackReservationCompletionAndPins()
    {
        await MapV2(); var command = await V2Request();
        foreach (var table in new[] { "ReviewAudit", "ReviewV2CompletionReceipts" })
        {
            await Sql($"CREATE FUNCTION fail_v2() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'fixture'; END $$; REVOKE ALL ON FUNCTION fail_v2() FROM PUBLIC; CREATE TRIGGER fail_v2 BEFORE INSERT ON \"{table}\" FOR EACH ROW EXECUTE FUNCTION fail_v2()");
            var failed = await V2Store(ReviewStorageRole.Completion).CompleteV2Async(command, V2Caller()); Assert.Equal(ReviewPersistenceError.Unavailable, failed.Error); Assert.Null(failed.Receipt); await V2Effects(0);
            await Sql($"DROP TRIGGER fail_v2 ON \"{table}\"; DROP FUNCTION fail_v2()");
        }
        Assert.True((await V2Store(ReviewStorageRole.Completion).CompleteV2Async(command, V2Caller())).Succeeded); await V2Effects(1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task V2ConcurrentCompletionIdCollisionAndLegacyBindingCannotCreateExtraReservations()
    {
        await MapV2(); var first = await V2Request(); var other = await V2Request(completion: first.CompletionId); var store = V2Store(ReviewStorageRole.Completion);
        var results = await Task.WhenAll(store.CompleteV2Async(first, V2Caller()), store.CompleteV2Async(other, V2Caller()));
        Assert.Single(results, x => x.Succeeded); Assert.Single(results, x => x.Error == ReviewPersistenceError.OperationConflict); await V2Effects(1);
        var winner = results.Single(x => x.Succeeded).Receipt!;
        Assert.Equal(ReviewPersistenceError.OperationConflict, (await Store(ReviewStorageRole.Completion).CompleteAsync(await Request(winner.OperationId), Caller())).Error);
        var legacy = await Request(); Assert.True((await Store(ReviewStorageRole.Completion).CompleteAsync(legacy, Caller())).Succeeded);
        Assert.Equal(ReviewPersistenceError.OperationConflict, (await store.CompleteV2Async(await V2Request(legacy.OperationId), V2Caller())).Error);
        Assert.Equal(ReviewPersistenceError.Denied, (await V2Store(ReviewStorageRole.Reader).ReceiptV2Async(V2Route("/operations/" + legacy.OperationId, "GET"), V2Caller())).Error);
        await Effects(2, 2, 2); await using var db = Owner(); Assert.Single(await db.Set<ReviewV2CompletionReceiptRow>().ToArrayAsync());
    }

    [ReviewPersistenceDatabaseFact]
    public async Task V2PostWaitRevocationExpiryAndInputRevisionAreRechecked()
    {
        await MapV2(); var command = await V2Request(); var store = V2Store(ReviewStorageRole.Completion);
        await using (var blocker = await Hold("UPDATE \"ReviewAuthorities\" SET \"Active\"=false WHERE \"Subject\"='completer'"))
        { var work = store.CompleteV2Async(command, V2Caller()); await WaitForLock(ReviewStorageRole.Completion); await End(blocker); Assert.Equal(ReviewPersistenceError.Denied, (await work).Error); }
        await SetGrant(completer);
        await using (var blocker = await Hold("SELECT * FROM \"ReviewScopes\" FOR UPDATE"))
        { var work = store.CompleteV2Async(command, V2Caller()); await WaitForLock(ReviewStorageRole.Completion); clock.Set(Now.AddMinutes(6)); await End(blocker); Assert.Equal(ReviewPersistenceError.Denied, (await work).Error); }
        clock.Set(Now);
        await using (var blocker = await Hold("UPDATE \"ReviewInputs\" SET \"Revision\"=1"))
        { var work = store.CompleteV2Async(command, V2Caller()); await WaitForLock(ReviewStorageRole.Completion); await End(blocker); Assert.Equal(ReviewPersistenceError.Conflict, (await work).Error); }
        await using var db = Owner(); Assert.Empty(await db.Set<ReviewOperationRow>().ToArrayAsync()); Assert.Empty(await db.Set<ReviewV2CompletionReceiptRow>().ToArrayAsync()); Assert.Equal(baseline, await BusinessSnapshot());
    }

    [ReviewPersistenceDatabaseFact]
    public async Task V2TimeoutCancellationRetryAndBigintReceiptRemainExact()
    {
        const long large = 9007199254740993; await Sql($"UPDATE \"ReviewInputs\" SET \"Revision\"={large.ToString(CultureInfo.InvariantCulture)}"); await MapV2(large);
        var command = await V2Request(); var store = V2Store(ReviewStorageRole.Completion);
        await using (var blocker = await Hold("SELECT * FROM \"ReviewInputs\" FOR UPDATE"))
        {
            Assert.Equal(ReviewPersistenceError.Unavailable, (await store.CompleteV2Async(command, V2Caller())).Error);
            using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(150)); Assert.Equal(ReviewPersistenceError.Unavailable, (await store.CompleteV2Async(command, V2Caller(), cancel.Token)).Error);
            await End(blocker);
        }
        await using (var db = Owner()) Assert.Empty(await db.Set<ReviewOperationRow>().ToArrayAsync());
        var result = await store.CompleteV2Async(command, V2Caller()); Assert.True(result.Succeeded); Assert.Equal(large, result.Receipt!.InputRevision);
        Assert.Equal(result.Receipt, (await store.CompleteV2Async(command, V2Caller())).Receipt); Assert.Equal(baseline, await BusinessSnapshot());
    }

    [ReviewPersistenceDatabaseFact]
    public async Task V2MigrationReapplyPreservesPriorRowsAndRejectsForgedReceiptParents()
    {
        var old = await Request(); Assert.True((await Store(ReviewStorageRole.Completion).CompleteAsync(old, Caller())).Succeeded);
        string preserved; await using (var db = Owner()) preserved = ReviewSnapshotCodec.Write(await db.Set<ReviewOperationRow>().AsNoTracking().OrderBy(x => x.OperationId).ToArrayAsync());
        await using (var db = Owner()) { await db.GetService<IMigrator>().MigrateAsync("20261216130846_ReviewPolicyLifecyclePersistence"); await db.Database.MigrateAsync(); await db.Database.MigrateAsync(); }
        foreach (var (kind, source) in sources)
        {
            var name = new NpgsqlConnectionStringBuilder(source).Username!; await Sql($"DROP OWNED BY \"{name}\"");
            await using var connection = new NpgsqlConnection(owner); await connection.OpenAsync(); await ReviewPersistencePrivileges.GrantAsync(connection, schema, name, kind);
        }
        await using (var db = Owner()) Assert.Equal(preserved, ReviewSnapshotCodec.Write(await db.Set<ReviewOperationRow>().AsNoTracking().OrderBy(x => x.OperationId).ToArrayAsync()));
        await MapV2(); var command = await V2Request(); Assert.True((await V2Store(ReviewStorageRole.Completion).CompleteV2Async(command, V2Caller())).Succeeded);
        await using var writer = new NpgsqlConnection(sources[ReviewStorageRole.Completion]); await writer.OpenAsync();
        await using var forged = new NpgsqlCommand("""
            INSERT INTO "ReviewV2CompletionReceipts" ("OperationId","EventId","ScopeId","SellerId","CaseId","CompletionId","InputRevision","ContractVersion","CommandFormat","AuthorityFormat","CommandDigest","AuthorityContextDigest","ProspectiveGrantDigest")
            SELECT "OperationId","EventId","ScopeId","SellerId","CaseId","CompletionId","InputRevision",2,1,1,repeat('b',64),"AuthorityContextDigest","ProspectiveGrantDigest" FROM "ReviewV2CompletionReceipts"
            """, writer);
        Assert.Equal(PostgresErrorCodes.CheckViolation, (await Assert.ThrowsAsync<PostgresException>(async () => await forged.ExecuteNonQueryAsync())).SqlState);
        await using var ownerConnection = new NpgsqlConnection(owner); await ownerConnection.OpenAsync();
        foreach (var sql in new[] { "UPDATE \"ReviewV2References\" SET \"InputRevision\"=1", "DELETE FROM \"ReviewV2CompletionReceipts\"" })
        { await using var mutation = new NpgsqlCommand(sql, ownerConnection); Assert.Equal(PostgresErrorCodes.CheckViolation, (await Assert.ThrowsAsync<PostgresException>(async () => await mutation.ExecuteNonQueryAsync())).SqlState); }
        await using (var db = Owner())
        {
            var failure = await Assert.ThrowsAsync<PostgresException>(() => db.GetService<IMigrator>().MigrateAsync("20261216130846_ReviewPolicyLifecyclePersistence"));
            Assert.Equal(PostgresErrorCodes.CheckViolation, failure.SqlState);
            // Earlier empty additive migrations may already have downgraded before
            // the populated v2 boundary refuses. Restore the current schema first.
            await db.Database.MigrateAsync();
            Assert.Single(await db.Set<ReviewV2CompletionReceiptRow>().ToArrayAsync()); Assert.Single(await db.Set<ReviewV2ReferenceRow>().ToArrayAsync());
        }
        await Effects(2, 2, 2);
    }
}
