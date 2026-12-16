using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Merchora.Api;
using Merchora.Application;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace Merchora.Tests.Live;

public sealed class AdminCommandDatabaseFactAttribute : FactAttribute
{
    public AdminCommandDatabaseFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("MERCHORA_ADMIN_COMMAND_DATABASE") is null) Skip = "Run the owned Admin command database runner.";
    }
}

[Trait("Category", "Live")]
public sealed class AdminCommandDatabaseTests : IAsyncLifetime
{
    private readonly string id = Guid.NewGuid().ToString("N");
    private string schema = "", owner = "", reader = "", receiptReader = "", writer = "", baseline = "";
    private readonly List<string> roles = [];
    private AdminReadFactory factory = null!;
    private HttpClient client = null!;
    private PlatformDbContext Owner() => new(new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql(owner).Options);
    private string Path(Guid? seller = null) => "/api/admin/seller-verifications/" + (seller ?? factory.Visible[0]).ToString("D");
    private object Body(Guid operation, string revision = "0", string command = "Approve", Guid? seller = null, Guid? caseId = null) =>
        new { operationId = operation, caseId = caseId ?? Case(seller ?? factory.Visible[0]), expectedRevision = revision, command, reasonCode = "fixture_" + command.ToLowerInvariant() };
    private Guid Case(Guid seller) { using var db = Owner(); return db.Set<SellerVerificationCase>().Single(x => x.SellerId == seller).Id; }
    private string Token(bool readOnly = false, string? subject = null) => factory.Token(new() {
        ["sub"] = subject ?? factory.Subject,
        ["resource_access"] = new Dictionary<string, object> { [VerificationAdminSettings.Audience] = new { roles = readOnly ? new[] { "verification.read" } : new[] { "verification.read", "verification.decide", "verification.suspend", "verification.reopen" } } }
    });
    private void Authenticate(bool readOnly = false, string? subject = null) => client.DefaultRequestHeaders.Authorization = new("Bearer", Token(readOnly, subject));
    private async Task Sql(string sql) { await using var db = Owner(); await db.Database.ExecuteSqlRawAsync(sql); }
    public async Task InitializeAsync()
    {
        var source = Environment.GetEnvironmentVariable("MERCHORA_ADMIN_COMMAND_DATABASE"); if (source is null) return;
        var settings = new NpgsqlConnectionStringBuilder(source);
        if (settings.Host != "127.0.0.1" || settings.Database != "admin_disposable" || settings.Username != "postgres" || settings.IncludeErrorDetail || settings.LogParameters ||
            Environment.GetEnvironmentVariable("MERCHORA_ADMIN_COMMAND_OWNED") != "1") throw new InvalidOperationException("Owned disposable database required.");
        schema = "admin_stack_" + id;
        settings.SearchPath = schema; settings.Pooling = false; owner = settings.ConnectionString;
        try
        {
            await Sql($"CREATE SCHEMA \"{schema}\"");
            await using (var db = Owner()) await db.Database.MigrateAsync();
            var connections = new List<string>();
            foreach (var kind in new[] { "reader", "receipt", "writer" })
            {
                var role = "admin_" + kind + "_" + id; var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
                await Sql($"CREATE ROLE \"{role}\" LOGIN NOINHERIT PASSWORD '{password}'"); roles.Add(role);
                await using var connection = new NpgsqlConnection(owner); await connection.OpenAsync();
                if (kind == "reader") await VerificationRuntimePrivileges.GrantReadOnlyAsync(connection, schema, role);
                else if (kind == "receipt") await VerificationRuntimePrivileges.GrantReceiptReadOnlyAsync(connection, schema, role);
                else await VerificationRuntimePrivileges.GrantAsync(connection, schema, role);
                var runtime = new NpgsqlConnectionStringBuilder(owner) { Username = role, Password = password, Timeout = 2, CommandTimeout = 5 };
                connections.Add(runtime.ConnectionString);
            }
            reader = connections[0]; receiptReader = connections[1]; writer = connections[2];
            factory = NewFactory(); client = factory.CreateClient(); Authenticate();
            await using (var db = Owner())
            {
                await db.Set<VerificationReviewerGrant>().ExecuteUpdateAsync(x => x.SetProperty(g => g.Permissions, 15));
                await db.Set<SellerVerificationCase>().ExecuteUpdateAsync(x => x.SetProperty(g => g.ReviewCompleted, true));
            }
            baseline = await Snapshot();
        }
        catch { await DisposeAsync(); throw; }
    }
    private AdminReadFactory NewFactory() => new() {
        AdminIssuer = "https://localhost:12345/realms/merchora-mfa-admin-" + id,
        PublicIssuer = "https://localhost:12345/realms/merchora-mfa-public-" + id,
        OwnerDatabase = owner, RuntimeDatabase = reader,
        ExtraSettings = new Dictionary<string, string> { ["VerificationCommands:Enabled"] = "true", ["VerificationCommands:FixtureId"] = id,
            ["ConnectionStrings:VerificationReceipts"] = receiptReader, ["ConnectionStrings:VerificationCommands"] = writer }
    };
    public async Task DisposeAsync()
    {
        client?.Dispose(); if (factory is not null) await factory.DisposeAsync();
        if (owner.Length == 0) return;
        if (schema != "admin_stack_" + id || roles.Any(x => !new[] { "admin_reader_" + id, "admin_receipt_" + id, "admin_writer_" + id }.Contains(x))) throw new InvalidOperationException("Ownership mismatch.");
        await Sql($"DROP SCHEMA IF EXISTS \"{schema}\" CASCADE");
        foreach (var role in roles) await Sql($"DROP ROLE \"{role}\""); roles.Clear(); owner = "";
    }
    private async Task<string> Snapshot()
    {
        await using var connection = new NpgsqlConnection(owner); await connection.OpenAsync(); var values = new List<string>();
        foreach (var table in new[] { "UserProfiles", "SellerProfiles", "Tenants", "TenantMembers", "Stores", "StoreMembers", "StoreMemberships", "StoreConfigurations", "SellerVerificationCases" })
        {
            var projection = table == "SellerProfiles" ? "to_jsonb(t)-'VerificationStatus'-'VerificationRevision'" : "to_jsonb(t)";
            await using var query = new NpgsqlCommand($"SELECT COALESCE(jsonb_agg({projection} ORDER BY to_jsonb(t)::text),'[]'::jsonb)::text FROM \"{table}\" t", connection);
            values.Add((string)(await query.ExecuteScalarAsync())!);
        }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', values))));
    }
    private async Task Effects(int events)
    {
        Assert.Equal(baseline, await Snapshot()); await using var db = Owner();
        Assert.Equal(events, await db.Set<SellerVerificationEvent>().CountAsync());
        Assert.All(await db.Stores.ToListAsync(), store => Assert.Equal(StorePublicationStatus.Unpublished, store.PublicationStatus));
        Assert.All(await db.SellerProfiles.Where(x => !factory.Visible.Contains(x.Id)).ToListAsync(), seller => {
            Assert.Equal(0, seller.VerificationRevision); Assert.Equal(SellerVerificationStatus.PendingVerification, seller.VerificationStatus);
        });
    }
    private static async Task<JsonElement> Json(HttpResponseMessage response, int status = 200)
    {
        Assert.Equal(status, (int)response.StatusCode); Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("private-admin", text); Assert.DoesNotContain("eyJ", text); Assert.DoesNotContain("reviewer", text);
        var json = JsonDocument.Parse(text).RootElement.Clone();
        if (status >= 400) Assert.Equal(new[] { "error" }, json.EnumerateObject().Select(p => p.Name));
        else if (json.TryGetProperty("receipt", out var receipt))
        {
            Assert.Equal(json.TryGetProperty("replayed", out _) ? new[] { "receipt", "replayed" } : new[] { "receipt" }, json.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
            Assert.Equal(new[] { "caseId", "decidedAt", "eventId", "operationId", "revision", "sellerId" }, receipt.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
            Assert.Equal(JsonValueKind.String, receipt.GetProperty("revision").ValueKind);
        }
        else
        {
            Assert.Equal(new[] { "actions", "caseId", "revision", "sellerId", "status" }, json.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
            foreach (var action in json.GetProperty("actions").EnumerateArray()) Assert.Equal(new[] { "command", "reasonCodes" }, action.EnumerateObject().Select(p => p.Name));
        }
        return json;
    }
    private sealed class ChunkedFixtureStream(byte[] value) : MemoryStream(value) { public override bool CanSeek => false; }

    [AdminCommandDatabaseFact]
    public async Task ContextAndFiveEdgesPreserveBusinessAndReviewReadiness()
    {
        var context = await Json(await client.GetAsync(Path() + "/decision-context"));
        Assert.Equal("0", context.GetProperty("revision").GetString()); Assert.Equal(2, context.GetProperty("actions").GetArrayLength());
        var commands = new[] { "Approve", "Suspend", "Reopen", "Reject", "Reopen" };
        for (var i = 0; i < commands.Length; i++)
        {
            var result = await Json(await client.PostAsJsonAsync(Path() + "/decisions", Body(Guid.NewGuid(), i.ToString(), commands[i])));
            Assert.False(result.GetProperty("replayed").GetBoolean()); Assert.Equal((i + 1).ToString(), result.GetProperty("receipt").GetProperty("revision").GetString());
            await Effects(i + 1);
            if (i == 2)
            {
                context = await Json(await client.GetAsync(Path() + "/decision-context"));
                Assert.DoesNotContain(context.GetProperty("actions").EnumerateArray(), x => x.GetProperty("command").GetString() == "Approve");
                await Json(await client.PostAsJsonAsync(Path() + "/decisions", Body(Guid.NewGuid(), "3")), 409); await Effects(3);
            }
        }
        foreach (var hidden in factory.Hidden.Append(Guid.NewGuid()))
        {
            await Json(await client.GetAsync(Path(hidden) + "/decision-context"), 404);
            await Json(await client.PostAsJsonAsync(Path(hidden) + "/decisions", Body(Guid.NewGuid(), seller: hidden,
                caseId: factory.Hidden.Contains(hidden) ? Case(hidden) : Guid.NewGuid())), 404);
        }
        await Effects(5);
    }

    [AdminCommandDatabaseFact]
    public async Task ReplayReceiptAndReasonRetirementRequireCurrentOriginalReadAccess()
    {
        var operation = Guid.NewGuid(); var body = Body(operation);
        var first = await Json(await client.PostAsJsonAsync(Path() + "/decisions", body)); var original = first.GetProperty("receipt").GetRawText();
        await using (var db = Owner()) await db.Set<VerificationReviewerGrant>().ExecuteUpdateAsync(x => x.SetProperty(g => g.Permissions, 1));
        Authenticate(true);
        var replay = await Json(await client.PostAsJsonAsync(Path() + "/decisions", body)); Assert.True(replay.GetProperty("replayed").GetBoolean()); Assert.Equal(original, replay.GetProperty("receipt").GetRawText());
        var receipt = await Json(await client.GetAsync(Path() + "/decisions/" + operation)); Assert.Equal(original, receipt.GetProperty("receipt").GetRawText());
        await Json(await client.PostAsJsonAsync(Path(factory.Visible[1]) + "/decisions", Body(Guid.NewGuid(), seller: factory.Visible[1])), 403);
        var empty = new VerificationDecisionPolicy(factory.AdminIssuer, factory.PublicIssuer, VerificationAdminSettings.Audience, factory.ClientId, VerificationReasonCatalog.Empty);
        var typed = VerificationCommandWire.Parse(factory.Visible[0], JsonSerializer.SerializeToUtf8Bytes(body))!;
        var authentication = new VerificationAuthentication(new(factory.AdminIssuer, factory.Subject), VerificationAdminSettings.Audience, factory.ClientId,
            VerificationDecisionPolicy.RequiredAssurance, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(3), true, true, VerificationPermission.Read);
        var retired = await new PostgresVerificationDecisions(new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql(writer).Options, empty, TimeProvider.System).DecideAsync(typed, authentication);
        Assert.True(retired.Replayed);
        await using (var db = Owner())
        {
            db.AddRange(new VerificationReviewerGrant { Issuer = factory.AdminIssuer, Subject = "other", Active = true, Permissions = 15 },
                new VerificationReviewerConflict { Issuer = factory.AdminIssuer, Subject = "other", Active = true, CoverageReviewed = true, ReviewedByIssuer = factory.AdminIssuer, ReviewedBySubject = "peer" }); await db.SaveChangesAsync();
        }
        Authenticate(subject: "other"); await Json(await client.GetAsync(Path() + "/decisions/" + operation), 404);
        await Json(await client.PostAsJsonAsync(Path() + "/decisions", body), 409);
        Authenticate(true);
        await using (var db = Owner()) await db.Set<VerificationReviewerConflict>().Where(x => x.Subject == factory.Subject).ExecuteUpdateAsync(x => x.SetProperty(c => c.RelatedSellerIds, new[] { factory.Visible[0] }));
        await Json(await client.GetAsync(Path() + "/decisions/" + operation), 404); await Json(await client.PostAsJsonAsync(Path() + "/decisions", body), 404);
        await using (var db = Owner()) await db.Set<VerificationReviewerConflict>().Where(x => x.Subject == factory.Subject).ExecuteUpdateAsync(x => x.SetProperty(c => c.RelatedSellerIds, Array.Empty<Guid>()));
        Authenticate(true); await using (var db = Owner()) await db.Set<VerificationReviewerGrant>().ExecuteUpdateAsync(x => x.SetProperty(g => g.Active, false));
        await Json(await client.GetAsync(Path() + "/decisions/" + operation), 403); await Json(await client.PostAsJsonAsync(Path() + "/decisions", body), 403); await Effects(1);
    }

    [AdminCommandDatabaseFact]
    public async Task ConcurrentRequestsAndChangedBindingsHaveExactEffects()
    {
        var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => client.PostAsJsonAsync(Path() + "/decisions", Body(Guid.NewGuid()))));
        Assert.Single(results, x => x.StatusCode == HttpStatusCode.OK); Assert.Single(results, x => x.StatusCode == HttpStatusCode.Conflict);
        var operation = Guid.NewGuid(); var seller = factory.Visible[1]; var body = Body(operation, seller: seller);
        var duplicates = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => client.PostAsJsonAsync(Path(seller) + "/decisions", body)));
        var one = await Json(duplicates[0]); var two = await Json(duplicates[1]); Assert.Equal(one.GetProperty("receipt").GetRawText(), two.GetProperty("receipt").GetRawText());
        await Json(await client.PostAsJsonAsync(Path(seller) + "/decisions", Body(operation, "1", seller: seller)), 409);
        await Json(await client.PostAsJsonAsync(Path(seller) + "/decisions", Body(operation, command: "Reject", seller: seller)), 409);
        await Json(await client.PostAsJsonAsync(Path(factory.Visible[2]) + "/decisions", Body(operation, seller: factory.Visible[2])), 409);
        await Json(await client.PostAsJsonAsync(Path(seller) + "/decisions", Body(operation, seller: seller, caseId: Guid.NewGuid())), 404); await Effects(2);
    }

    [AdminCommandDatabaseFact]
    public async Task WireSchemePrivacyAndRateLimitFailuresWriteNothing()
    {
        client.DefaultRequestHeaders.Authorization = null; await Json(await client.GetAsync(Path() + "/decision-context"), 401);
        foreach (var change in new[] { new Dictionary<string, object?> { ["iss"] = factory.PublicIssuer }, new() { ["acr"] = "password" }, new() { ["typ"] = "ID" }, new() { ["aud"] = "merchora-api" } })
        {
            client.DefaultRequestHeaders.Authorization = new("Bearer", factory.Token(change));
            await Json(await client.PostAsJsonAsync(Path() + "/decisions", Body(Guid.NewGuid())), 401);
        }
        Authenticate(); await Json(await client.GetAsync(Path() + "/decision-context?actor=forged"), 400);
        var text = JsonSerializer.Serialize(Body(Guid.NewGuid()));
        foreach (var invalid in new[] { text.Replace("{", "{\"actor\":\"private-admin-marker\","), text.Replace("{", "{\"comm\\u0061nd\":\"Reject\","), text.Replace("\"0\"", "0") })
            await Json(await client.PostAsync(Path() + "/decisions", new StringContent(invalid, Encoding.UTF8, "application/json")), 400);
        await Json(await client.PostAsync(Path() + "/decisions", new StringContent(text, Encoding.UTF8, "text/plain")), 415);
        await Json(await client.PostAsync(Path() + "/decisions", new StringContent(new string('x', 2049), Encoding.UTF8, "application/json")), 413);
        using (var request = new HttpRequestMessage(HttpMethod.Post, Path() + "/decisions") { Content = new StreamContent(new ChunkedFixtureStream(new byte[3000])) })
        { request.Content.Headers.ContentType = new("application/json"); request.Headers.TransferEncodingChunked = true; Assert.Null(request.Content.Headers.ContentLength); await Json(await client.SendAsync(request), 413); }
        await Json(await client.PostAsJsonAsync(Path() + "/decisions", new { operationId = Guid.NewGuid(), caseId = Case(factory.Visible[0]), expectedRevision = "0", command = "Approve", reasonCode = "unknown" }), 400);
        Authenticate(subject: "rate-only"); var limited = 0;
        for (var i = 0; i < 65; i++) { var response = await client.GetAsync(Path() + "/decision-context?invalid=1"); var status = (int)response.StatusCode; Assert.True(status is 400 or 429); await Json(response, status); if (status == 429) limited++; }
        Assert.True(limited > 0); await Effects(0);
    }

    [AdminCommandDatabaseFact]
    public async Task AuditStateFailureAndActualLockTimeoutRollBackGenerically()
    {
        var operation = Guid.NewGuid();
        foreach (var table in new[] { "SellerVerificationEvents", "SellerProfiles" })
        {
            await Sql("CREATE FUNCTION reject_command_fixture() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'private-admin-marker'; END $$");
            await Sql($"CREATE TRIGGER reject_fixture BEFORE {(table == "SellerProfiles" ? "UPDATE" : "INSERT")} ON \"{table}\" FOR EACH ROW EXECUTE FUNCTION reject_command_fixture()");
            await Json(await client.PostAsJsonAsync(Path() + "/decisions", Body(operation)), 503); await Effects(0);
            await Sql($"DROP TRIGGER reject_fixture ON \"{table}\"; DROP FUNCTION reject_command_fixture()");
        }
        await using (var db = Owner())
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"SellerProfiles\" WHERE \"Id\"={factory.Visible[0]} FOR UPDATE");
            var watch = System.Diagnostics.Stopwatch.StartNew(); await Json(await client.PostAsJsonAsync(Path() + "/decisions", Body(operation)), 503);
            Assert.InRange(watch.Elapsed.TotalSeconds, 1, 8); await tx.RollbackAsync();
        }
        await Effects(0); await Json(await client.PostAsJsonAsync(Path() + "/decisions", Body(operation))); await Effects(1);
    }

    [AdminCommandDatabaseFact]
    public async Task RuntimeRoleIsolationAndStartupRejectBroadenedAuthority()
    {
        foreach (var (source, kind) in new[] { (reader, "reader"), (receiptReader, "receipt"), (writer, "writer") })
        {
            await VerificationCommandRoleBoundary.ValidateAsync(source, schema, kind, default);
            await using var connection = new NpgsqlConnection(source); await connection.OpenAsync();
            var forbidden = new List<string> { "SELECT * FROM \"UserProfiles\"", "SELECT * FROM \"StoreConfigurations\"", "UPDATE \"VerificationReviewerGrants\" SET \"Active\"=true", "DELETE FROM \"SellerVerificationEvents\"", "CREATE TABLE forbidden(id int)" };
            if (kind == "reader") forbidden.Add("SELECT * FROM \"SellerVerificationEvents\"");
            if (kind != "writer") forbidden.Add("UPDATE \"SellerProfiles\" SET \"VerificationStatus\"=1");
            foreach (var sql in forbidden) { await using var command = new NpgsqlCommand(sql, connection); Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync())).SqlState); }
        }
        await Sql($"GRANT SELECT ON \"UserProfiles\" TO \"{roles[0]}\"");
        await Assert.ThrowsAsync<InvalidOperationException>(() => VerificationCommandRoleBoundary.ValidateAsync(reader, schema, "reader", default));
        await using (var unsafeHost = NewFactory()) Assert.Throws<InvalidOperationException>(() => unsafeHost.CreateClient());
        await Sql($"REVOKE SELECT ON \"UserProfiles\" FROM \"{roles[0]}\"");
        await Sql($"ALTER ROLE \"{roles[2]}\" CREATEROLE");
        await Assert.ThrowsAsync<InvalidOperationException>(() => VerificationCommandRoleBoundary.ValidateAsync(writer, schema, "writer", default));
        await Sql($"ALTER ROLE \"{roles[2]}\" NOCREATEROLE"); await Effects(0);
    }

    [AdminCommandDatabaseFact]
    public async Task RevisionsAboveJavascriptRangeAndMaxValueAreLossless()
    {
        foreach (var revision in new[] { 9007199254740993L, long.MaxValue - 1 })
        {
            await using (var db = Owner()) await db.SellerProfiles.Where(x => x.Id == factory.Visible[0]).ExecuteUpdateAsync(x => x.SetProperty(s => s.VerificationRevision, revision).SetProperty(s => s.VerificationStatus, SellerVerificationStatus.PendingVerification));
            var context = await Json(await client.GetAsync(Path() + "/decision-context")); Assert.Equal(revision.ToString(), context.GetProperty("revision").GetString());
            var operation = Guid.NewGuid(); var result = await Json(await client.PostAsJsonAsync(Path() + "/decisions", Body(operation, revision.ToString(), "Reject")));
            Assert.Equal((revision + 1).ToString(), result.GetProperty("receipt").GetProperty("revision").GetString());
            var receipt = await Json(await client.GetAsync(Path() + "/decisions/" + operation)); Assert.Equal(result.GetProperty("receipt").GetRawText(), receipt.GetProperty("receipt").GetRawText());
        }
        await Json(await client.PostAsJsonAsync(Path() + "/decisions", Body(Guid.NewGuid(), long.MaxValue.ToString(), "Reopen")), 400); await Effects(2);
    }

    [AdminCommandDatabaseFact]
    public async Task CommittedGrantRevocationDuringLockWaitDeniesNewDecision()
    {
        await using var db = Owner(); await using var tx = await db.Database.BeginTransactionAsync();
        await db.Set<VerificationReviewerGrant>().ExecuteUpdateAsync(x => x.SetProperty(g => g.Active, false));
        var pending = client.PostAsJsonAsync(Path() + "/decisions", Body(Guid.NewGuid()));
        await Task.Delay(150); Assert.False(pending.IsCompleted); await tx.CommitAsync();
        await Json(await pending, 403); await Effects(0);
    }
}
