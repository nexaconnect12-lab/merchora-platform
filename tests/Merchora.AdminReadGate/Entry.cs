using System.Text.Json;
using Merchora.Tests;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;
using Npgsql;
using System.Security.Cryptography;

namespace Merchora.AdminReadGate;

internal static class Entry
{
    private sealed record Input(string Issuer, string PublicIssuer, string Client, string Subject, string Ca, string AccessToken, string IdToken, string PublicToken, string? Database);
    public static async Task<int> Main(string[] args)
    {
        try
        {
            if (args is ["--self-test"])
            {
                await using var local = new AdminReadFactory();
                await AdminReadScenarios.Reads(local, local.Token(), null, null, code => Console.WriteLine("ADMIN_READ_API_STAGE: " + code));
                Console.WriteLine("ADMIN_READ_API_SELF_TEST_PASS"); return 0;
            }
            // stdin only: tokens never appear in arguments, files, logs or diagnostics.
            var line = await Console.In.ReadLineAsync();
            if (line is null || line.Length > 131072) return 1;
            if(args is ["--serve-source-provider"]){
                var sourceInput=JsonSerializer.Deserialize<Merchora.Tests.Live.SourceProviderNetworkInput>(line,new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
                var source=await Merchora.Tests.Live.ReviewPersistenceDatabaseTests.CreateSourceProviderNetworkAsync(sourceInput);
                try{Console.WriteLine(JsonSerializer.Serialize(source.SourceProviderReady));
                    while(await Console.In.ReadLineAsync() is {Length:<=4096} sourceLine){using var control=JsonDocument.Parse(sourceLine);var value=control.RootElement;var command=value.GetProperty("command").GetString()!;
                        if(command=="stop")break;
                        Console.WriteLine(JsonSerializer.Serialize(await source.SourceProviderControlAsync(command,value.TryGetProperty("admissions",out var admissions)?admissions.GetInt32():0,value.TryGetProperty("withdrawals",out var withdrawals)?withdrawals.GetInt32():0)));
                    }
                }finally{await source.CloseSourceProviderAsync();}return 0;
            }
            if (args is ["--serve-review-security"])
            {
                var inputSecurity = JsonSerializer.Deserialize<Merchora.Tests.Live.ReviewSecurityNetworkInput>(line, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
                var fixtureSecurity = await Merchora.Tests.Live.ReviewPersistenceDatabaseTests.CreateSecurityNetworkAsync(inputSecurity);
                try
                {
                    Console.WriteLine(JsonSerializer.Serialize(fixtureSecurity.SecurityNetworkReady));
                    while (await Console.In.ReadLineAsync() is { Length: <= 4096 } controlLine)
                    {
                        var control = JsonSerializer.Deserialize<Dictionary<string, string>>(controlLine)!;
                        if (control.GetValueOrDefault("command") == "stop") break;
                        Console.WriteLine(JsonSerializer.Serialize(await fixtureSecurity.SecurityNetworkControlAsync(control["command"], control.GetValueOrDefault("action"))));
                    }
                }
                finally { await fixtureSecurity.DisposeAsync(); }
                return 0;
            }
            if (args is ["--serve-review-v2"]) return await ReviewV2NetworkHost.Run(line);
            if (args is ["--serve-commands"]) return await CommandBrowserHost.Run(line);
            var input = JsonSerializer.Deserialize<Input>(line, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
            if (!input.Issuer.StartsWith("https://localhost:", StringComparison.Ordinal) || !input.Issuer.Contains("/realms/merchora-mfa-admin-", StringComparison.Ordinal) ||
                !input.PublicIssuer.Contains("/realms/merchora-mfa-public-", StringComparison.Ordinal)) return 1;
            string? ownerDatabase = null, runtimeDatabase = null;
            var schema = "admin_stack_" + Guid.NewGuid().ToString("N");
            var role = "admin_reader_" + Guid.NewGuid().ToString("N");
            if (input.Database is not null)
            {
                if (args is not ["--serve"]) return 1;
                var owner = new NpgsqlConnectionStringBuilder(input.Database);
                if (owner.Host != "127.0.0.1" || owner.Port <= 1024 || owner.Database != "admin_disposable" || owner.Username != "postgres" ||
                    owner.IncludeErrorDetail || owner.LogParameters || owner.SearchPath is not null) return 1;
                var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
                await using var connection = new NpgsqlConnection(input.Database); await connection.OpenAsync();
                await using var setup = new NpgsqlCommand($"CREATE SCHEMA \"{schema}\"; CREATE ROLE \"{role}\" LOGIN NOINHERIT PASSWORD '{password}'", connection);
                await setup.ExecuteNonQueryAsync();
                owner.SearchPath = schema; owner.Pooling = false; ownerDatabase = owner.ConnectionString;
                owner.Username = role; owner.Password = password; owner.Timeout = 2; owner.CommandTimeout = 2; runtimeDatabase = owner.ConnectionString;
            }
            await using var factory = new AdminReadFactory { AdminIssuer = input.Issuer, PublicIssuer = input.PublicIssuer,
                ClientId = input.Client, Subject = input.Subject, FixtureCa = Convert.FromBase64String(input.Ca),
                OwnerDatabase = ownerDatabase, RuntimeDatabase = runtimeDatabase,
                Trace = args is ["--serve"] ? null : code => Console.WriteLine("ADMIN_READ_API_DIAGNOSTIC: " + code) };
            if (args is ["--serve"])
            {
                factory.UseKestrel(options => options.Listen(System.Net.IPAddress.Loopback, 0));
                using var client = factory.CreateClient();
                if (client.BaseAddress is null || !client.BaseAddress.IsLoopback || client.BaseAddress.Scheme != "http") return 1;
                await factory.Change(db => db.Tenants.Where(t => t.SellerProfileId == factory.Visible[0])
                    .ExecuteUpdateAsync(set => set.SetProperty(t => t.BusinessName, "<img src=x onerror=alert(1)>")));
                string? snapshot = null;
                if (ownerDatabase is not null)
                {
                    await using var connection = new NpgsqlConnection(ownerDatabase); await connection.OpenAsync();
                    await VerificationRuntimePrivileges.GrantReadOnlyAsync(connection, schema, role);
                    await using var reader = new NpgsqlConnection(runtimeDatabase); await reader.OpenAsync();
                    await using (var identity = new NpgsqlCommand("SELECT current_user", reader)) Assert.Equal(role, await identity.ExecuteScalarAsync());
                    foreach (var sql in new[] { "UPDATE \"SellerProfiles\" SET \"VerificationStatus\"=1", "DELETE FROM \"VerificationReviewerGrants\"",
                        "SELECT * FROM \"UserProfiles\"", "SELECT * FROM \"StoreConfigurations\"", "SELECT * FROM \"SellerVerificationEvents\"", "CREATE TABLE forbidden(id int)" })
                    {
                        await using var denied = new NpgsqlCommand(sql, reader);
                        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await Assert.ThrowsAsync<PostgresException>(() => denied.ExecuteNonQueryAsync())).SqlState);
                    }
                    snapshot = await BusinessSnapshot(ownerDatabase);
                }
                Console.WriteLine(JsonSerializer.Serialize(new { kind = "ready", origin = client.BaseAddress.GetLeftPart(UriPartial.Authority), visible = factory.Visible, hidden = factory.Hidden,
                    database = ownerDatabase is null ? "sqlite" : "postgres-select-only" }));
                while (await Console.In.ReadLineAsync() is { Length: <= 4096 } command)
                {
                    var value = JsonSerializer.Deserialize<Dictionary<string, string>>(command);
                    if (value?.GetValueOrDefault("command") == "stop") break;
                    switch (value?.GetValueOrDefault("command"))
                    {
                        case "revoke": await factory.Change(db => db.Set<VerificationReviewerGrant>().ExecuteUpdateAsync(set => set.SetProperty(g => g.Active, false))); break;
                        case "restore": await factory.Change(db => db.Set<VerificationReviewerGrant>().ExecuteUpdateAsync(set => set.SetProperty(g => g.Active, true).SetProperty(g => g.Revision, g => g.Revision + 1))); break;
                        case "deny-database-read":
                        case "restore-database-read":
                            if (ownerDatabase is null) return 1;
                            await using (var connection = new NpgsqlConnection(ownerDatabase))
                            {
                                await connection.OpenAsync(); var deny = value["command"] == "deny-database-read";
                                await using var permission = new NpgsqlCommand($"{(deny ? "REVOKE" : "GRANT")} SELECT ON \"{schema}\".\"Tenants\" {(deny ? "FROM" : "TO")} \"{role}\"", connection);
                                await permission.ExecuteNonQueryAsync();
                            }
                            break;
                        case "verify":
                            if (snapshot is not null) Assert.Equal(snapshot, await BusinessSnapshot(ownerDatabase!));
                            await factory.Change(async db =>
                            {
                                Assert.Equal(8, await db.UserProfiles.CountAsync()); Assert.Equal(7, await db.SellerProfiles.CountAsync());
                                Assert.Equal(7, await db.Tenants.CountAsync()); Assert.Equal(7, await db.TenantMembers.CountAsync());
                                Assert.Equal(7, await db.Set<SellerVerificationCase>().CountAsync()); Assert.Empty(await db.Set<SellerVerificationEvent>().ToListAsync());
                                Assert.Empty(await db.StoreMembers.ToListAsync()); Assert.Empty(await db.StoreMemberships.ToListAsync());
                                Assert.All(await db.SellerProfiles.ToListAsync(), s => { Assert.Equal(0, s.VerificationRevision); Assert.Equal(SellerVerificationStatus.PendingVerification, s.VerificationStatus); });
                                Assert.Equal(StorePublicationStatus.Unpublished, (await db.Stores.SingleAsync()).PublicationStatus);
                                Assert.Equal("private-admin-policy", (await db.StoreConfigurations.SingleAsync()).DeliveryPolicy);
                            }); break;
                        default: return 1;
                    }
                    Console.WriteLine("{\"kind\":\"ok\"}");
                }
                return 0;
            }
            await AdminReadScenarios.Reads(factory, input.AccessToken, input.IdToken, input.PublicToken, code => Console.WriteLine("ADMIN_READ_API_STAGE: " + code));
            Console.WriteLine("ADMIN_READ_API_PASS"); return 0;
        }
        catch (Exception error)
        {
            if(args is ["--serve-source-provider"]){foreach(var frame in new System.Diagnostics.StackTrace(error,true).GetFrames()){
                var file=Path.GetFileName(frame.GetFileName());if(file is "SourceProviderNetworkFixture.cs" or "SourceServiceFactory.cs" or "SourceServiceDatabaseTests.cs" or "SourcePersistenceDatabaseTests.cs")Console.Error.WriteLine("SOURCE_PROVIDER_HOST_LINE: "+file+":"+frame.GetFileLineNumber());
            }}
            Console.Error.WriteLine("ADMIN_READ_API_DIAGNOSTIC: " + (error is FileNotFoundException ? "missing-host-artifact" :
                error is IOException ? "host-io" : error is ArgumentException ? "argument" : error is InvalidOperationException ? "host-configuration" :
                error is Xunit.Sdk.XunitException ? "assertion" : "fixture-operation"));
            Console.Error.WriteLine("ADMIN_READ_API_FAILED"); return 1;
        }
    }

    private static async Task<string> BusinessSnapshot(string database)
    {
        // Complete business rows, not just counts. Grant revisions are intentional fixture controls.
        var values = new List<string>();
        await using var connection = new NpgsqlConnection(database); await connection.OpenAsync();
        foreach (var table in new[] { "UserProfiles", "SellerProfiles", "Tenants", "TenantMembers", "Stores", "StoreMembers", "StoreMemberships",
            "StoreConfigurations", "SellerVerificationCases", "SellerVerificationEvents" })
        {
            await using var query = new NpgsqlCommand($"SELECT COALESCE(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text),'[]'::jsonb)::text FROM \"{table}\" t", connection);
            values.Add((string)(await query.ExecuteScalarAsync())!);
        }
        return Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(string.Join('\n', values))));
    }
}
