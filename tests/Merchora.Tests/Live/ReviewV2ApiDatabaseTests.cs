using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace Merchora.Tests.Live;

public sealed class ReviewV2ApiDatabaseFactAttribute : FactAttribute
{
    public ReviewV2ApiDatabaseFactAttribute() { if (Environment.GetEnvironmentVariable("MERCHORA_REVIEW_V2_API_DATABASE") is null) Skip = "Run scripts/test-review-v2-reads.mjs with Docker."; }
}
[Trait("Category", "Live")]
public sealed partial class ReviewV2ApiDatabaseTests : IAsyncLifetime
{
    private sealed record NetworkInput(string Issuer, string PublicIssuer, string Subject, string CompleterSubject, byte[] Ca, string Database, bool Completions, bool Decisions);
    private readonly NetworkInput? network;
    private string? networkSnapshot;
    private string? networkBusinessSnapshot;
    public ReviewV2ApiDatabaseTests() { }
    private ReviewV2ApiDatabaseTests(NetworkInput input)
    {
        var match = Regex.Match(input.Issuer, "^https://localhost:[0-9]{4,5}/realms/merchora-review-admin-([a-f0-9]{32})$");
        if (!match.Success || !Guid.TryParseExact(input.Subject, "D", out _) || !Guid.TryParseExact(input.CompleterSubject, "D", out _) || input.Subject == input.CompleterSubject ||
            input.PublicIssuer != new Uri(input.Issuer).GetLeftPart(UriPartial.Authority) + "/realms/merchora-review-public-" + match.Groups[1].Value) throw new ArgumentException("Owned v2 identity fixture required.");
        id = match.Groups[1].Value; network = input;
    }
    public static async Task<ReviewV2ApiDatabaseTests> CreateNetworkAsync(string issuer, string publicIssuer, string subject, string completerSubject, byte[] ca, string database, bool completions = false, bool decisions = false)
    {
        var fixture = new ReviewV2ApiDatabaseTests(new(issuer, publicIssuer, subject, completerSubject, ca, database, completions, decisions));
        await fixture.InitializeAsync(); fixture.networkSnapshot = await fixture.Snapshot(); fixture.networkBusinessSnapshot = await fixture.Snapshot(true); return fixture;
    }
    public object NetworkReady => new { kind = "ready", origin = client.BaseAddress!.GetLeftPart(UriPartial.Authority), sellerId = seller.Id, caseId = review.Id,
        foreignSeller = foreign.Id, foreignCase, completionId, operationId, inputRevision = InputRevision.ToString(CultureInfo.InvariantCulture), database = "postgres-select-only" };
    public async Task NetworkControlAsync(string action)
    {
        if (network is null || networkSnapshot is null) throw new InvalidOperationException();
        if (action.StartsWith("completion-", StringComparison.Ordinal) && network.Completions)
        {
            Assert.True(int.TryParse(action[11..], out var count) && count is >= 1 and <= 4);
            Assert.Equal(networkBusinessSnapshot, await Snapshot(true)); await using var db = Owner();
            Assert.Equal(count + 1, await db.Set<ReviewCompletionRow>().CountAsync()); Assert.Equal(count + 1, await db.Set<ReviewOperationRow>().CountAsync());
            Assert.Equal(count + 1, await db.Set<ReviewAuditRow>().CountAsync()); Assert.Equal(count + 1, await db.Set<ReviewV2CompletionReceiptRow>().CountAsync());
            Assert.All(await db.Set<ReviewOperationRow>().Where(x => x.OperationId != operationId).ToArrayAsync(), x => { Assert.Equal(1, x.Kind); Assert.Equal(scope, x.ScopeId); Assert.Equal(review.Id, x.TargetId); Assert.Equal(network.Subject, x.Subject); });
            networkSnapshot = await Snapshot(); return;
        }
        if (action.StartsWith("decision-", StringComparison.Ordinal) && network.Decisions)
        {
            Assert.True(int.TryParse(action[9..], out var count) && count is >= 1 and <= 5);
            Assert.Equal(networkBusinessSnapshot, await Snapshot(true)); await using var db = Owner();
            Assert.Equal(count, await db.Set<ReviewV2DecisionReceiptRow>().CountAsync()); Assert.Equal(count + 1, await db.Set<ReviewOperationRow>().CountAsync());
            Assert.Equal(count + 1, await db.Set<ReviewAuditRow>().CountAsync()); Assert.Equal(1, await db.Set<ReviewCompletionRow>().CountAsync());
            var target = await db.SellerProfiles.SingleAsync(x => x.Id == seller.Id); Assert.Equal(count, target.VerificationRevision);
            Assert.Equal(new[] { SellerVerificationStatus.Verified, SellerVerificationStatus.Suspended, SellerVerificationStatus.PendingVerification, SellerVerificationStatus.Rejected, SellerVerificationStatus.PendingVerification }[count-1],target.VerificationStatus);
            Assert.All(await db.Set<ReviewOperationRow>().Where(x => x.OperationId != operationId).ToArrayAsync(),x => { Assert.Equal(4,x.Kind); Assert.Equal(network.Subject,x.Subject); Assert.Equal(review.Id,x.TargetId); Assert.Equal(scope,x.ScopeId); });
            networkSnapshot = await Snapshot(); return;
        }
        Assert.Equal(networkSnapshot, await Snapshot());
        switch (action)
        {
            case "verify":
                await using (var connection = new NpgsqlConnection(reader)) {
                    await connection.OpenAsync(); await ReviewPersistencePrivileges.ValidateAsync(connection, Schema, ReviewStorageRole.Reader);
                    await using (var identity = new NpgsqlCommand("SELECT current_user", connection)) Assert.Equal("review_reader_" + id, await identity.ExecuteScalarAsync());
                    foreach (var sql in new[] { "SELECT * FROM \"ReviewAudit\"", "SELECT * FROM \"StoreConfigurations\"", "UPDATE \"ReviewInputs\" SET \"Revision\"=1", "INSERT INTO \"ReviewOperations\" DEFAULT VALUES", "CREATE TABLE escape(id int)" }) {
                        await using var query = new NpgsqlCommand(sql, connection); Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await Assert.ThrowsAsync<PostgresException>(async () => await query.ExecuteNonQueryAsync())).SqlState);
                    }
                }
                break;
            case "revoke": await SetAuthority(decider with { Active = false }); break;
            case "restore": await SetAuthority(decider); break;
            case "remove-decide": await SetAuthority(decider with { Capabilities = ReviewCapability.Read }); break;
            case "remove-complete": await SetAuthority(decider with { Capabilities = ReviewCapability.Read }); break;
            case "selection-change": await Sql("UPDATE \"ReviewScopes\" SET \"Revision\"=2 WHERE \"ScopeId\"='" + scope + "'"); break;
            case "selection-restore": await Sql("UPDATE \"ReviewScopes\" SET \"Revision\"=1 WHERE \"ScopeId\"='" + scope + "'"); break;
            case "stale": await using (var db = Owner()) await db.Set<ReviewInputRow>().Where(x => x.CaseId == review.Id).ExecuteUpdateAsync(x => x.SetProperty(r => r.Revision, r => r.Revision + 1)); break;
            case "deny-read": case "restore-read": await Sql($"{(action == "deny-read" ? "REVOKE" : "GRANT")} SELECT ON \"ReviewInputs\" {(action == "deny-read" ? "FROM" : "TO")} \"review_reader_{id}\""); break;
            default: throw new ArgumentException("Unknown fixture control.");
        }
        networkSnapshot = await Snapshot();
        networkBusinessSnapshot = await Snapshot(true);
    }
    private readonly string id = Guid.NewGuid().ToString("N");
    private readonly Guid scope = Guid.NewGuid();
    private readonly DateTimeOffset now = DateTimeOffset.UtcNow;
    private string owner = "", reader = "", writer = "";
    private readonly List<string> roles = [];
    private ReviewV2ApiFactory factory = null!;
    private HttpClient client = null!;
    private OfflineReviewPolicy policy = null!;
    private ReviewAuthority completer = null!, decider = null!;
    private SellerProfile seller = null!, foreign = null!;
    private Tenant tenant = null!;
    private SellerVerificationCase review = null!;
    private readonly Guid foreignCase = Guid.NewGuid();
    private ReviewCompletion? completed;
    private readonly Guid reference = Guid.NewGuid(), completionId = Guid.NewGuid(), operationId = Guid.NewGuid();
    private const long InputRevision = 9007199254740993;
    private string Issuer => network?.Issuer ?? "https://localhost:12345/realms/merchora-review-admin-" + id;
    private string PublicIssuer => network?.PublicIssuer ?? "https://localhost:12345/realms/merchora-review-public-" + id;
    private string Schema => "review_it_" + id;
    private PlatformDbContext Owner() => new(new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql(owner).Options);
    private async Task Sql(string sql) { await using var db = Owner(); await db.Database.ExecuteSqlRawAsync(sql); }
    private ReviewPolicySelection Selection => new(policy.Id, policy.Digest, scope, 1, ReviewPolicyState.Active, now.AddHours(-1), now.AddHours(2));
    private ReviewEvidenceReference Evidence => new(Guid.Parse("00000000-0000-0000-0000-000000000003"), "fixture_identity", "fixture_record", "fixture_retention", Guid.NewGuid(), new('a', 64), Guid.NewGuid(), now.AddMinutes(-2), now.AddHours(3), now.AddDays(1), false);
    private string Path(string suffix = "/review-context", Guid? sellerId = null, Guid? caseId = null) => $"/api/admin/v2/seller-verifications/{sellerId ?? seller.Id:D}/cases/{caseId ?? review.Id:D}{suffix}";
    private void Authenticate(string subject = "fixture-decider", params string[] signedRoles) => client.DefaultRequestHeaders.Authorization = new("Bearer", factory.Token(new() {
        ["sub"] = subject, ["resource_access"] = ReviewV2ApiFactory.Roles(signedRoles.Length == 0 ? ["review.read", "review.decide"] : signedRoles) }));
    private string Subject(string value) => network is null ? value : value == "fixture-decider" ? network.Subject : network.CompleterSubject;
    private ReviewAuthority Authority(string subject, int human) => new(new(Issuer, Subject(subject)), new Guid(human, 0, 0, new byte[8]), scope, ReviewerEnrollmentState.Active, true,
        ReviewCapability.Read | ReviewCapability.Complete | ReviewCapability.Decide, 1, 1, now.AddDays(-1), now.AddHours(2), now.AddHours(2),
        new(new(Issuer, Subject(subject)), new(Issuer, "fixture-conflict-peer"), true, true, 1, [], []), Guid.NewGuid(), 1, Guid.NewGuid());
    private static ReviewerEnrollment Enrollment(ReviewAuthority a) => new(a.EnrollmentId, a.Generation, a.Actor, a.HumanReference, a.ScopeId, a.State, a.LifecycleRevision,
        new(a.Actor.Issuer, "fixture-proposer"), Guid.Parse("00000000-0000-0000-0000-000000000099"), null, null, null);
    public async Task InitializeAsync()
    {
        var raw = network?.Database ?? Environment.GetEnvironmentVariable("MERCHORA_REVIEW_V2_API_DATABASE"); if (raw is null) return;
        var settings = new NpgsqlConnectionStringBuilder(raw);
        if (network is null && Environment.GetEnvironmentVariable("MERCHORA_REVIEW_V2_API_OWNED") != "1" || settings.Host != "127.0.0.1" || settings.Database != "admin_disposable" || settings.Username != "postgres" ||
            settings.SearchPath is not null || settings.IncludeErrorDetail || settings.LogParameters) throw new InvalidOperationException("Fresh owned PostgreSQL required.");
        settings.SearchPath = Schema; settings.Pooling = false; owner = settings.ConnectionString;
        try
        {
            await Sql($"CREATE SCHEMA \"{Schema}\""); await using (var db = Owner()) await db.Database.MigrateAsync();
            policy = new(Guid.NewGuid(), 1, scope, TimeSpan.FromHours(1), true, [new("fixture_identity", "fixture_record", "fixture_retention", TimeSpan.FromHours(3))],
                [new("fixture_approve", VerificationCommand.Approve), new("fixture_reject", VerificationCommand.Reject), new("fixture_suspend", VerificationCommand.Suspend), new("fixture_reopen", VerificationCommand.Reopen)]);
            completer = Authority("fixture-completer", 1); decider = Authority("fixture-decider", 2); var evidence = Evidence;
            await using (var db = Owner())
            {
                var profile = new UserProfile(PublicIssuer, "generated-owner", now); seller = new(profile.Id, now); tenant = new(seller.Id, "Fixture", now);
                review = new() { Id = Guid.NewGuid(), SellerId = seller.Id, SubmitterProfileId = profile.Id, Eligible = true, ReviewCompleted = false };
                var store = new Store(tenant.Id, "Fixture", "fixture", now); var other = new UserProfile(PublicIssuer, "other-owner", now); foreign = new(other.Id, now);
                var foreignScope = Guid.NewGuid(); var foreignPolicy = new OfflineReviewPolicy(Guid.NewGuid(), 1, foreignScope, TimeSpan.FromHours(1), true,
                    policy.Criteria, [new("fixture_approve", VerificationCommand.Approve)]);
                db.AddRange(profile, seller, tenant, new TenantMember(tenant.Id, profile.Id, now), review, store, other, foreign, new Tenant(foreign.Id, "Foreign fixture", now),
                    new SellerVerificationCase { Id = foreignCase, SellerId = foreign.Id, SubmitterProfileId = other.Id, Eligible = true },
                    new ReviewPolicyRow { Id = foreignPolicy.Id, ScopeId = foreignScope, Version = 1, Digest = foreignPolicy.Digest, Payload = ReviewSnapshotCodec.Policy(foreignPolicy) },
                    new ReviewScopeRow { ScopeId = foreignScope, PolicyId = foreignPolicy.Id, Revision = 1, State = (int)ReviewPolicyState.Active, ValidFrom = now.AddHours(-1), ValidUntil = now.AddHours(2) },
                    new ReviewInputRow { ScopeId = foreignScope, CaseId = foreignCase, SellerId = foreign.Id, Revision = 0, Payload = ReviewSnapshotCodec.Write(new[] { evidence }) },
                    new StoreConfiguration { TenantId = tenant.Id, StoreId = store.Id, BusinessCountry = "SG", DefaultCurrency = "SGD", PreferredLanguage = "en", Revision = 1, UpdatedAt = now, DeliveryPolicy = "private-v2-marker" },
                    new ReviewPolicyRow { Id = policy.Id, ScopeId = scope, Version = 1, Digest = policy.Digest, Payload = ReviewSnapshotCodec.Policy(policy) },
                    new ReviewScopeRow { ScopeId = scope, PolicyId = policy.Id, Revision = 1, State = (int)ReviewPolicyState.Active, ValidFrom = Selection.ValidFrom, ValidUntil = Selection.ValidUntil },
                    new ReviewInputRow { CaseId = review.Id, SellerId = seller.Id, ScopeId = scope, Revision = InputRevision, Payload = ReviewSnapshotCodec.Write(new[] { evidence }) },
                    new ReviewV2ReferenceRow { ReferenceId = reference, ScopeId = scope, SellerId = seller.Id, CaseId = review.Id, InputRevision = InputRevision, CriterionCode = evidence.CriterionCode,
                        EvidenceId = evidence.Id, ObjectVersion = evidence.ObjectVersion, EvidenceDigest = evidence.Digest });
                foreach (var a in new[] { completer, decider }) db.AddRange(new ReviewAuthorityRow { ScopeId = scope, Issuer = Issuer, Subject = a.Actor.Subject, EnrollmentId = a.EnrollmentId,
                    Generation = 1, LifecycleRevision = 1, State = 4, Active = true, GrantPayload = ReviewSnapshotCodec.Authority(a) }, new ReviewEnrollmentRow {
                    Id = a.EnrollmentId, ScopeId = scope, Issuer = Issuer, Subject = a.Actor.Subject, Generation = 1, Revision = 1, State = 4, Payload = ReviewSnapshotCodec.Write(Enrollment(a)) });
                await db.SaveChangesAsync();
            }
            foreach (var kind in new[] { ReviewStorageRole.Reader, ReviewStorageRole.Completion })
            {
                var role = "review_" + kind.ToString().ToLowerInvariant() + "_" + id; var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)); roles.Add(role);
                await Sql($"CREATE ROLE \"{role}\" LOGIN NOINHERIT PASSWORD '{password}'");
                await using var connection = new NpgsqlConnection(owner); await connection.OpenAsync(); await ReviewPersistencePrivileges.GrantAsync(connection, Schema, role, kind);
                var source = new NpgsqlConnectionStringBuilder(owner) { Username = role, Password = password }.ConnectionString;
                if (kind == ReviewStorageRole.Reader) reader = source; else writer = source;
            }
            var bundle = new ReviewInputBundle(scope, new(seller.Id, review.Id, tenant.Id, seller.UserProfileId, review.SubmitterProfileId, seller.VerificationStatus, 0, true, false), InputRevision, [evidence]);
            var binding = bundle.Binding(policy, Selection);
            var body = new JsonObject { ["contractVersion"] = "2", ["operationId"] = operationId.ToString(), ["completionId"] = completionId.ToString(),
                ["binding"] = new JsonObject { ["sellerRevision"] = "0", ["inputRevision"] = InputRevision.ToString(CultureInfo.InvariantCulture), ["policyId"] = policy.Id.ToString(), ["policyVersion"] = "1", ["selectionRevision"] = "1", ["policyDigest"] = binding.PolicyDigest, ["bundleDigest"] = binding.BundleDigest },
                ["findings"] = new JsonArray(new JsonObject { ["criterionCode"] = "fixture_identity", ["outcome"] = "Satisfied", ["evidenceRef"] = reference.ToString() }) };
            Assert.True(ReviewV2Wire.TryRoute("POST", Path("/completions"), out var route)); Assert.Null(ReviewV2Wire.ParseRequest(route!, "application/json", Encoding.UTF8.GetBytes(body.ToJsonString()), out var command));
            Assert.True(ReviewV2RoleMapping.TryMap(ReviewV2Purpose.BusinessReview, ["review.read", "review.complete"], out var rolesMapped));
            var caller = new ReviewV2CallerFacts(completer.Actor, ReviewV2Purpose.BusinessReview, "fixture-review-web-v2", "merchora-review-api-v2", new('b', 64), VerificationDecisionPolicy.RequiredAssurance,
                now.AddSeconds(-1), now, now.AddMinutes(2), rolesMapped!);
            var storeAdapter = new PostgresReviewStore(writer, ReviewStorageRole.Completion, scope, new(Issuer, PublicIssuer, caller.Audience, caller.Client), TimeSpan.FromMinutes(20), TimeProvider.System);
            Assert.True((await storeAdapter.CompleteV2Async(Assert.IsType<ReviewV2CompletionCommand>(command), caller)).Succeeded);
            await using (var db = Owner()) completed = ReviewSnapshotCodec.Read<ReviewCompletion>((await db.Set<ReviewCompletionRow>().SingleAsync()).Payload);
            if (network?.Decisions == true) await ProvisionDecisions();
            factory = NewFactory(network?.Completions == true, network?.Decisions == true);
            if (network is not null) factory.UseKestrel(options => options.Listen(System.Net.IPAddress.Loopback, 0));
            client = factory.CreateClient(); if (network is null) Authenticate();
        }
        catch { await DisposeAsync(); throw; }
    }
    private ReviewV2ApiFactory NewFactory(bool commands = false, bool decisions = false) => new() { Id = id, Scope = scope, Database = reader, IssuerOverride = network?.Issuer, PublicIssuerOverride = network?.PublicIssuer, FixtureCa = network?.Ca,
        Extra = new Dictionary<string, string> { ["ReviewV2:CompletionEnabled"] = commands ? "true" : "false", ["ConnectionStrings:ReviewV2Completion"] = commands ? writer : "",
            ["ReviewV2:DecisionEnabled"] = decisions ? "true" : "false", ["ConnectionStrings:ReviewV2Decisions"] = decisions ? decisionSource : "" } };
    [ReviewV2ApiDatabaseFact]
    public async Task CompletionHttpRequiresCurrentAuthorityAndExactBindingsWithAtomicReplayAndReceipt()
    {
        client.Dispose(); await factory.DisposeAsync(); factory = NewFactory(true); client = factory.CreateClient();
        Authenticate("fixture-decider", "review.read", "review.complete"); var context = await Get(Path());
        var operation = Guid.NewGuid(); var completion = Guid.NewGuid();
        var body = new JsonObject { ["contractVersion"] = "2", ["operationId"] = operation.ToString(), ["completionId"] = completion.ToString(),
            ["binding"] = JsonNode.Parse(context.GetProperty("binding").GetRawText()), ["findings"] = new JsonArray(new JsonObject {
                ["criterionCode"] = "fixture_identity", ["outcome"] = "Satisfied", ["evidenceRef"] = reference.ToString() }) };
        async Task<JsonElement> Post(JsonObject payload, int status = 200) {
            using var response = await client.PostAsync(Path("/completions"), new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json"));
            Assert.Equal(status, (int)response.StatusCode); Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
            var bytes = await response.Content.ReadAsByteArrayAsync(); Assert.DoesNotContain("private-v2-marker", Encoding.UTF8.GetString(bytes));
            Assert.True(ReviewV2Wire.TryRoute("POST", Path("/completions"), out var route)); Assert.Null(ReviewV2Wire.ParseRequest(route!, "application/json", Encoding.UTF8.GetBytes(payload.ToJsonString()), out var command));
            Assert.True(status == 200 ? ReviewV2Wire.ValidateSuccess(route!, bytes, command) : ReviewV2Wire.ValidateError(status, bytes)); return JsonDocument.Parse(bytes).RootElement.Clone();
        }
        var before = await Snapshot(); Authenticate("fixture-decider", "review.read"); await Post(body, 403); Assert.Equal(before, await Snapshot());
        Authenticate("fixture-decider", "review.read", "review.complete"); var wrong = (JsonObject)body.DeepClone(); wrong["binding"]!["bundleDigest"] = new string('c', 64); await Post(wrong, 409); Assert.Equal(before, await Snapshot());
        var results = await Task.WhenAll(Post(body), Post(body)); Assert.Single(results, x => !x.GetProperty("replayed").GetBoolean());
        var committed = await Snapshot(); await using (var db = Owner()) {
            Assert.Equal(2, await db.Set<ReviewCompletionRow>().CountAsync()); Assert.Equal(2, await db.Set<ReviewOperationRow>().CountAsync());
            Assert.Equal(2, await db.Set<ReviewAuditRow>().CountAsync()); Assert.Equal(2, await db.Set<ReviewV2CompletionReceiptRow>().CountAsync());
            Assert.Equal(SellerVerificationStatus.PendingVerification, (await db.SellerProfiles.SingleAsync(x => x.Id == seller.Id)).VerificationStatus);
        }
        await Post(wrong, 409); Assert.Equal(committed, await Snapshot());
        await SetAuthority(decider with { Capabilities = ReviewCapability.Read }); Authenticate("fixture-decider", "review.read");
        await Sql("UPDATE \"ReviewInputs\" SET \"Revision\"=\"Revision\"+1; UPDATE \"ReviewScopes\" SET \"State\"=3");
        var replay = await Post(body); Assert.True(replay.GetProperty("replayed").GetBoolean());
        Assert.Equal(replay.GetProperty("receipt").GetRawText(), (await Get(Path("/operations/" + operation))).GetProperty("receipt").GetRawText());
        await SetAuthority(decider with { Active = false }); var revoked = await Snapshot(); await Post(body, 403); Assert.Equal(revoked, await Snapshot());
    }
    public async Task DisposeAsync()
    {
        client?.Dispose(); if (factory is not null) await factory.DisposeAsync();
        if (owner.Length == 0) return;
        if (Schema != "review_it_" + id || roles.Any(x => x != "review_reader_" + id && x != "review_completion_" + id && x != "review_decision_" + id && x != "legacy_fence_" + id)) throw new InvalidOperationException("Ownership mismatch.");
        await Sql($"DROP SCHEMA IF EXISTS \"{Schema}\" CASCADE"); foreach (var role in roles) await Sql($"DROP ROLE \"{role}\""); roles.Clear(); owner = "";
    }
    private async Task<string> Snapshot(bool businessOnly = false)
    {
        await using var connection = new NpgsqlConnection(owner); await connection.OpenAsync(); var parts = new List<string>();
        foreach (var table in new[] { "UserProfiles", "SellerProfiles", "Tenants", "TenantMembers", "Stores", "StoreMembers", "StoreMemberships", "StoreConfigurations", "SellerVerificationCases", "SellerVerificationEvents",
            "VerificationReviewerGrants", "VerificationReviewerConflicts", "ReviewPolicies", "ReviewScopes", "ReviewInputs", "ReviewEnrollments", "ReviewAuthorities", "ReviewOperations", "ReviewAudit", "ReviewCompletions", "ReviewV2References", "ReviewV2CompletionReceipts", "ReviewV2ManagedCases", "ReviewV2DecisionGrants", "ReviewV2DecisionReceipts" })
        {
            if (businessOnly && new[] { "ReviewOperations", "ReviewAudit", "ReviewCompletions", "ReviewV2CompletionReceipts", "ReviewV2DecisionReceipts" }.Contains(table)) continue;
            var projection = businessOnly && network?.Decisions == true && table == "SellerProfiles" ? "to_jsonb(t)-'VerificationStatus'-'VerificationRevision'" : "to_jsonb(t)";
            await using var query = new NpgsqlCommand($"SELECT COALESCE(jsonb_agg(v ORDER BY v::text),'[]'::jsonb)::text FROM (SELECT {projection} v FROM \"{table}\" t) r", connection);
            parts.Add((string)(await query.ExecuteScalarAsync())!);
        }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', parts))));
    }
    private async Task<JsonElement> Get(string path, int status = 200)
    {
        using var response = await client.GetAsync(path); Assert.Equal(status, (int)response.StatusCode); Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        var bytes = await response.Content.ReadAsByteArrayAsync(); var text = Encoding.UTF8.GetString(bytes);
        foreach (var forbidden in new[] { "private-v2-marker", "fixture-completer", "fixture-decider", "HumanReference", "AuthorityContextDigest", "ProvenanceId", "ObjectVersion", "eyJ", "generated-private-session" }) Assert.DoesNotContain(forbidden, text);
        Assert.True(ReviewV2Wire.TryRoute("GET", path, out var route)); Assert.True(status == 200 ? ReviewV2Wire.ValidateSuccess(route!, bytes) : ReviewV2Wire.ValidateError(status, bytes));
        return JsonDocument.Parse(bytes).RootElement.Clone();
    }
    [ReviewV2ApiDatabaseFact]
    public async Task ReviewAndKnownCompletionContextsAreScopedMinimalAndLossless()
    {
        var before = await Snapshot(); var context = await Get(Path()); Assert.Equal(InputRevision.ToString(CultureInfo.InvariantCulture), context.GetProperty("binding").GetProperty("inputRevision").GetString());
        Assert.Equal(reference.ToString(), context.GetProperty("criteria")[0].GetProperty("evidenceRef").GetString());
        Assert.Equal("Reject", context.GetProperty("decisionOptions")[0].GetProperty("command").GetString());
        var completion = await Get(Path("/completions/" + completionId + "/context")); Assert.Equal("Effective", completion.GetProperty("state").GetString()); Assert.Equal("Approve", completion.GetProperty("decisionOptions")[0].GetProperty("command").GetString());
        Authenticate("fixture-completer", "review.read", "review.decide"); Assert.Empty((await Get(Path("/completions/" + completionId + "/context"))).GetProperty("decisionOptions").EnumerateArray());
        Authenticate("fixture-decider", "review.read"); Assert.Empty((await Get(Path())).GetProperty("decisionOptions").EnumerateArray()); Assert.Equal(before, await Snapshot());
        await SetAuthority(decider with { HumanReference = completer.HumanReference }); Authenticate(); before = await Snapshot();
        Assert.Empty((await Get(Path("/completions/" + completionId + "/context"))).GetProperty("decisionOptions").EnumerateArray()); Assert.Equal(before, await Snapshot());
        await using (var db = Owner()) await db.SellerProfiles.Where(x => x.Id == seller.Id).ExecuteUpdateAsync(x => x.SetProperty(s => s.VerificationStatus, SellerVerificationStatus.Verified).SetProperty(s => s.VerificationRevision, long.MaxValue));
        before = await Snapshot(); context = await Get(Path()); Assert.Equal("Verified", context.GetProperty("status").GetString());
        Assert.Equal(long.MaxValue.ToString(CultureInfo.InvariantCulture), context.GetProperty("binding").GetProperty("sellerRevision").GetString()); Assert.Empty(context.GetProperty("decisionOptions").EnumerateArray()); Assert.Equal(before, await Snapshot());
    }
    [ReviewV2ApiDatabaseFact]
    public async Task ReceiptOnlyConfirmsTheOriginalActorAndOriginalRevision()
    {
        var before = await Snapshot(); await Get(Path("/operations/" + operationId), 404); Authenticate("fixture-completer", "review.read");
        var receipt = await Get(Path("/operations/" + operationId)); Assert.Equal(InputRevision.ToString(CultureInfo.InvariantCulture), receipt.GetProperty("receipt").GetProperty("inputRevision").GetString());
        await Get(Path("/operations/" + Guid.NewGuid()), 404); await Get(Path("/operations/" + operationId, foreign.Id), 404); Assert.Equal(before, await Snapshot());
        await Sql("UPDATE \"ReviewInputs\" SET \"Revision\"=\"Revision\"+1; UPDATE \"ReviewScopes\" SET \"State\"=3"); before = await Snapshot();
        Assert.Equal(receipt.GetRawText(), (await Get(Path("/operations/" + operationId))).GetRawText()); await Get(Path(), 404); Assert.Equal(before, await Snapshot());
    }
    [ReviewV2ApiDatabaseFact]
    public async Task HiddenForeignAndConflictedTargetsShareTheSameUnavailableShape()
    {
        var before = await Snapshot(); var missing = await Get(Path(caseId: Guid.NewGuid()), 404); Assert.Equal(missing.GetRawText(), (await Get(Path(sellerId: foreign.Id), 404)).GetRawText());
        Assert.Equal(missing.GetRawText(), (await Get(Path(sellerId: foreign.Id, caseId: foreignCase), 404)).GetRawText());
        await Get(Path("/completions/" + Guid.NewGuid() + "/context"), 404); Assert.Equal(before, await Snapshot());
        var conflict = decider with { Conflicts = new(decider.Actor, new(Issuer, "fixture-conflict-peer"), true, true, 2, [seller.UserProfileId], []) };
        await SetAuthority(conflict); before = await Snapshot(); Assert.Equal(missing.GetRawText(), (await Get(Path(), 404)).GetRawText()); Assert.Equal(before, await Snapshot());
    }
    private async Task SetAuthority(ReviewAuthority value)
    {
        await using var db = Owner(); var row = await db.Set<ReviewAuthorityRow>().SingleAsync(x => x.Subject == value.Actor.Subject);
        row.GrantPayload = ReviewSnapshotCodec.Authority(value); row.Active = value.Active; row.State = (int)value.State; row.LifecycleRevision = value.LifecycleRevision;
        var enrollment = await db.Set<ReviewEnrollmentRow>().SingleAsync(x => x.Id == row.EnrollmentId); enrollment.State = row.State; enrollment.Revision = row.LifecycleRevision;
        enrollment.Payload = ReviewSnapshotCodec.Write(Enrollment(value)); await db.SaveChangesAsync();
    }
    [ReviewV2ApiDatabaseFact]
    public async Task CurrentGrantExpiryRevocationAndCompleterChangesTakeEffectOnTheNextRead()
    {
        await SetAuthority(decider with { Active = false }); var before = await Snapshot(); await Get(Path(), 403); Assert.Equal(before, await Snapshot());
        await SetAuthority(decider with { CoverageValidUntil = now.AddSeconds(-1) }); await Get(Path(), 403);
        await SetAuthority(decider); await SetAuthority(completer with { GrantRevision = 2 }); before = await Snapshot();
        var view = await Get(Path("/completions/" + completionId + "/context")); Assert.Equal("Stale", view.GetProperty("state").GetString()); Assert.Empty(view.GetProperty("decisionOptions").EnumerateArray()); Assert.Equal(before, await Snapshot());
    }
    [ReviewV2ApiDatabaseFact]
    public async Task StaleExpiredWithdrawnCompletionAndMissingMappingNeverBecomeApproval()
    {
        await Sql("UPDATE \"ReviewInputs\" SET \"Revision\"=\"Revision\"+1"); var before = await Snapshot(); await Get(Path(), 404);
        Assert.Equal("Stale", (await Get(Path("/completions/" + completionId + "/context"))).GetProperty("state").GetString()); Assert.Equal(before, await Snapshot());
        foreach (var (value, state) in new[] { (completed! with { ValidUntil = now.AddSeconds(-1) }, "Expired"), (completed! with { Withdrawn = true }, "Withdrawn") })
        {
            await using (var db = Owner()) await db.Set<ReviewCompletionRow>().ExecuteUpdateAsync(x => x.SetProperty(r => r.Payload, ReviewSnapshotCodec.Write(value)));
            before = await Snapshot(); var view = await Get(Path("/completions/" + completionId + "/context")); Assert.Equal(state, view.GetProperty("state").GetString()); Assert.Empty(view.GetProperty("decisionOptions").EnumerateArray()); Assert.Equal(before, await Snapshot());
        }
    }
    [ReviewV2ApiDatabaseFact]
    public async Task OnlySelectPrivilegesAreUsedAndOvergrantOrDependencyFailureFailsClosed()
    {
        var before = await Snapshot(); await using var db = new NpgsqlConnection(reader); await db.OpenAsync(); await ReviewPersistencePrivileges.ValidateAsync(db, Schema, ReviewStorageRole.Reader);
        foreach (var sql in new[] { "SELECT * FROM \"ReviewAudit\"", "SELECT * FROM \"StoreConfigurations\"", "UPDATE \"ReviewInputs\" SET \"Revision\"=1", "INSERT INTO \"ReviewOperations\" DEFAULT VALUES", "CREATE TABLE forbidden(id int)" })
        { await using var query = new NpgsqlCommand(sql, db); Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await Assert.ThrowsAsync<PostgresException>(async () => await query.ExecuteNonQueryAsync())).SqlState); }
        Assert.Equal(before, await Snapshot()); var role = "review_reader_" + id;
        await using (var missingScope = new ReviewV2ApiFactory { Id = id, Scope = Guid.NewGuid(), Database = reader })
            Assert.Throws<InvalidOperationException>(() => missingScope.CreateClient());
        await Sql($"GRANT SELECT ON \"ReviewAudit\" TO \"{role}\""); await Get(Path(), 503);
        await using (var unsafeFactory = NewFactory()) Assert.Throws<InvalidOperationException>(() => unsafeFactory.CreateClient());
        await Sql($"REVOKE SELECT ON \"ReviewAudit\" FROM \"{role}\"; REVOKE SELECT ON \"ReviewInputs\" FROM \"{role}\""); await Get(Path(), 503);
        await Sql($"GRANT SELECT ON \"ReviewInputs\" TO \"{role}\""); await Get(Path()); Assert.Equal(before, await Snapshot());
    }
    [ReviewV2ApiDatabaseFact]
    public async Task LegacySecurityCandidateAndSignedRoleOnlyIdentitiesCannotReadBusinessData()
    {
        var before = await Snapshot(); foreach (var changes in new[] { new Dictionary<string, object?> { ["azp"] = "fixture-admin-web", ["aud"] = "merchora-admin-api" },
            new() { ["azp"] = "fixture-review-security-web-v2", ["aud"] = "merchora-review-security-api-v2" }, new() { ["azp"] = "fixture-review-enrollment-v2", ["aud"] = "merchora-review-enrollment-proof-v2" } })
        { client.DefaultRequestHeaders.Authorization = new("Bearer", factory.Token(changes)); await Get(Path(), 401); }
        Authenticate("not-enrolled", "review.read"); await Get(Path(), 403); Authenticate("fixture-decider", "review.complete"); await Get(Path(), 403); Assert.Equal(before, await Snapshot());
    }
    [ReviewV2ApiDatabaseFact]
    public async Task ActualReadLockTimeoutIsUnavailableAndNeverMissingOrAWrite()
    {
        var before = await Snapshot(); await using (var connection = new NpgsqlConnection(owner))
        {
            await connection.OpenAsync(); await using var tx = await connection.BeginTransactionAsync();
            await using (var hold = new NpgsqlCommand("LOCK TABLE \"ReviewInputs\" IN ACCESS EXCLUSIVE MODE", connection, tx)) await hold.ExecuteNonQueryAsync();
            await Get(Path(), 503); await tx.RollbackAsync();
        }
        await Get(Path()); Assert.Equal(before, await Snapshot());
    }
}
