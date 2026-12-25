using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Merchora.Application;
using Merchora.Domain;
using Merchora.Infrastructure;
using Merchora.Tests;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace Merchora.AdminReadGate;

// Owned test console only. Setup/control credentials never enter HTTP routes or request DI.
internal static class CommandBrowserHost
{
    private sealed record Input(string Issuer, string PublicIssuer, string Client, string Subject, string ReaderSubject, string Ca, string Database);
    public static async Task<int> Run(string line)
    {
        var input = JsonSerializer.Deserialize<Input>(line, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        var match = Regex.Match(input.Issuer, "^https://localhost:[0-9]{4,5}/realms/merchora-mfa-admin-([a-f0-9]{32})$");
        if (!match.Success || input.Client != "fixture-admin-web" || !Guid.TryParse(input.Subject, out _) || !Guid.TryParse(input.ReaderSubject, out _) || input.Subject == input.ReaderSubject) return 1;
        var id = match.Groups[1].Value; var schema = "admin_stack_" + id;
        if (input.PublicIssuer != new Uri(input.Issuer).GetLeftPart(UriPartial.Authority) + "/realms/merchora-mfa-public-" + id) return 1;
        var source = new NpgsqlConnectionStringBuilder(input.Database);
        if (source.Host != "127.0.0.1" || source.Port <= 1024 || source.Database != "admin_disposable" || source.Username != "postgres" ||
            source.IncludeErrorDetail || source.LogParameters || source.SearchPath is not null) return 1;
        source.SearchPath = schema; source.Pooling = false; var owner = source.ConnectionString;
        await using (var connection = new NpgsqlConnection(input.Database))
        {
            await connection.OpenAsync(); await using var create = new NpgsqlCommand($"CREATE SCHEMA \"{schema}\"", connection); await create.ExecuteNonQueryAsync();
        }
        DbContextOptions<PlatformDbContext> OwnerOptions() => new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql(owner).Options;
        await using (var db = new PlatformDbContext(OwnerOptions())) await db.Database.MigrateAsync();
        var connections = new Dictionary<string, string>();
        foreach (var kind in new[] { "reader", "receipt", "writer" })
        {
            var role = "admin_" + kind + "_" + id; var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            await using var connection = new NpgsqlConnection(owner); await connection.OpenAsync();
            await using (var create = new NpgsqlCommand($"CREATE ROLE \"{role}\" LOGIN NOINHERIT PASSWORD '{password}'", connection)) await create.ExecuteNonQueryAsync();
            if (kind == "reader") await VerificationRuntimePrivileges.GrantReadOnlyAsync(connection, schema, role);
            else if (kind == "receipt") await VerificationRuntimePrivileges.GrantReceiptReadOnlyAsync(connection, schema, role);
            else await VerificationRuntimePrivileges.GrantAsync(connection, schema, role);
            var runtime = new NpgsqlConnectionStringBuilder(owner) { Username = role, Password = password, Timeout = 2, CommandTimeout = 5 };
            connections.Add(kind, runtime.ConnectionString);
        }
        await using var factory = new AdminReadFactory { AdminIssuer = input.Issuer, PublicIssuer = input.PublicIssuer, ClientId = input.Client, Subject = input.Subject,
            FixtureCa = Convert.FromBase64String(input.Ca), OwnerDatabase = owner, RuntimeDatabase = connections["reader"], ExtraSettings = new Dictionary<string, string> {
                ["VerificationCommands:Enabled"] = "true", ["VerificationCommands:FixtureId"] = id,
                ["ConnectionStrings:VerificationReceipts"] = connections["receipt"], ["ConnectionStrings:VerificationCommands"] = connections["writer"] } };
        factory.UseKestrel(options => options.Listen(System.Net.IPAddress.Loopback, 0));
        using var client = factory.CreateClient();
        await factory.Change(async db =>
        {
            await db.Set<VerificationReviewerGrant>().ExecuteUpdateAsync(x => x.SetProperty(g => g.Permissions, 15));
            await db.Set<SellerVerificationCase>().ExecuteUpdateAsync(x => x.SetProperty(c => c.ReviewCompleted, true));
            var declaration = await db.Set<VerificationReviewerConflict>().AsNoTracking().SingleAsync();
            db.AddRange(new VerificationReviewerGrant { Issuer = input.Issuer, Subject = input.ReaderSubject, Active = true, Permissions = 1, Revision = 1 },
                new VerificationReviewerConflict { Issuer = input.Issuer, Subject = input.ReaderSubject, Active = true, CoverageReviewed = true, Revision = 1,
                    ReviewedByIssuer = input.Issuer, ReviewedBySubject = "fixture-independent-peer", ReviewedAt = DateTimeOffset.UtcNow,
                    PublicProfileIds = declaration.PublicProfileIds, RelatedSellerIds = declaration.RelatedSellerIds });
            await db.SaveChangesAsync();
        });
        var baseline = await Snapshot(owner);
        Console.WriteLine(JsonSerializer.Serialize(new { kind = "ready", origin = client.BaseAddress!.GetLeftPart(UriPartial.Authority), visible = factory.Visible, hidden = factory.Hidden,
            database = "postgres-three-role-commands" }));
        while (await Console.In.ReadLineAsync() is { Length: <= 16384 } command)
        {
            using var json = JsonDocument.Parse(command); var root = json.RootElement; var action = root.GetProperty("command").GetString();
            if (action == "stop") return 0;
            if (action == "verify")
            {
                Assert.Equal(baseline, await Snapshot(owner));
                await using var db = new PlatformDbContext(OwnerOptions());
                var events = await db.Set<SellerVerificationEvent>().AsNoTracking().ToListAsync();
                var expected = root.GetProperty("operations").EnumerateArray().Select(x => x.GetGuid()).ToHashSet();
                Assert.Equal(expected.Count, events.Count); Assert.True(expected.SetEquals(events.Select(e => e.OperationId)));
                var cases = await db.Set<SellerVerificationCase>().AsNoTracking().ToListAsync(); var tenants = await db.Tenants.AsNoTracking().ToListAsync();
                foreach (var seller in await db.SellerProfiles.AsNoTracking().ToListAsync())
                {
                    var status = SellerVerificationStatus.PendingVerification; long revision = 0;
                    foreach (var entry in events.Where(e => e.SellerId == seller.Id).OrderBy(e => e.NextRevision))
                    {
                        Assert.Contains(seller.Id, factory.Visible); Assert.Equal(status, entry.PreviousStatus); Assert.Equal(revision, entry.ExpectedRevision);
                        Assert.Equal(revision + 1, entry.NextRevision); Assert.Equal(SellerVerificationTransitions.Target(status, (VerificationCommand)entry.Command), entry.NextStatus);
                        Assert.Equal("fixture_" + ((VerificationCommand)entry.Command).ToString().ToLowerInvariant(), entry.ReasonCode);
                        Assert.Equal(input.Issuer, entry.ActorIssuer); Assert.Equal(input.Subject, entry.ActorSubject);
                        Assert.Equal(VerificationDecisionPolicy.RequiredAssurance, entry.Assurance);
                        Assert.InRange((entry.DecidedAt - entry.AuthenticatedAt).TotalSeconds, -30, 330);
                        Assert.Equal(cases.Single(c => c.SellerId == seller.Id).Id, entry.CaseId); Assert.Equal(tenants.Single(t => t.SellerProfileId == seller.Id).Id, entry.TenantId);
                        Assert.True(entry.GrantRevision > 0 && entry.ConflictDeclarationRevision > 0); status = entry.NextStatus; revision++;
                    }
                    Assert.Equal(status, seller.VerificationStatus); Assert.Equal(revision, seller.VerificationRevision);
                }
                Assert.All(await db.Stores.ToListAsync(), store => Assert.Equal(StorePublicationStatus.Unpublished, store.PublicationStatus));
                foreach (var (kind, connection) in connections) await VerificationCommandRoleBoundary.ValidateAsync(connection, schema, kind, default);
            }
            else if (action is "revoke" or "restore" or "read-only")
            {
                await factory.Change(db => db.Set<VerificationReviewerGrant>().Where(g => g.Subject == input.Subject && g.Issuer == input.Issuer)
                    .ExecuteUpdateAsync(x => x.SetProperty(g => g.Active, action != "revoke").SetProperty(g => g.Permissions, action == "read-only" ? 1 : 15)
                        .SetProperty(g => g.Revision, g => g.Revision + 1)));
            }
            else return 1;
            Console.WriteLine("{\"kind\":\"ok\"}");
        }
        return 0;
    }
    private static async Task<string> Snapshot(string owner)
    {
        await using var connection = new NpgsqlConnection(owner); await connection.OpenAsync(); var values = new List<string>();
        foreach (var table in new[] { "UserProfiles", "SellerProfiles", "Tenants", "TenantMembers", "Stores", "StoreMembers", "StoreMemberships", "StoreConfigurations", "SellerVerificationCases" })
        {
            var projection = table == "SellerProfiles" ? "to_jsonb(t)-'VerificationStatus'-'VerificationRevision'" : "to_jsonb(t)";
            await using var query = new NpgsqlCommand($"SELECT COALESCE(jsonb_agg(v ORDER BY v::text),'[]'::jsonb)::text FROM (SELECT {projection} AS v FROM \"{table}\" t) rows", connection);
            values.Add((string)(await query.ExecuteScalarAsync())!);
        }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', values))));
    }
}
