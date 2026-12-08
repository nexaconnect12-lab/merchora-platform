using System.Net;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Xunit;

namespace Merchora.Tests.Live;

// Methods are called from the existing live test class, sharing its owned fixture and sequential execution.
internal static class LiveOperationsTests
{
    public static async Task UpgradeIsAdditiveIdempotentAndPreflightsConflicts(LiveStack stack)
    {
        var realm = await stack.CreateLegacyRealm();
        Assert.Empty(new JsonWebToken(await stack.Token(realm: realm)).Subject);
        var originalClients = (await stack.AdminGet(realm + "/clients")).DeepClone();
        await stack.AdminMutate(HttpMethod.Post, realm + "/client-scopes", new JsonObject
        {
            ["name"] = "preserved-custom", ["protocol"] = "openid-connect",
            ["attributes"] = new JsonObject { ["include.in.token.scope"] = "true" }
        });
        var scopes = (await stack.AdminGet(realm + "/client-scopes")).AsArray();
        var customId = Id(scopes.Single(scope => scope!["name"]!.GetValue<string>() == "preserved-custom")!);
        var clients = originalClients.AsArray();
        var sellerId = ClientId(clients, "merchora-seller-mobile");
        var testId = ClientId(clients, "pkce");
        await stack.AdminMutate(HttpMethod.Put, $"{realm}/clients/{sellerId}/default-client-scopes/{customId}");

        var plan = await stack.Upgrade(realm, apply: false);
        Assert.Equal(3, plan.ScopesCreated);
        Assert.True(plan.LinksCreated > 0);
        Assert.DoesNotContain((await stack.AdminGet(realm + "/client-scopes")).AsArray(), scope => scope!["name"]!.GetValue<string>() == "basic");
        Assert.Equal(plan, await stack.Upgrade(realm, apply: true));
        Assert.Equal(0, (await stack.Upgrade(realm, apply: true)).Changes);
        Assert.True(JsonNode.DeepEquals(ClientSettings(originalClients), ClientSettings(await stack.AdminGet(realm + "/clients"))), "Non-scope client settings changed unexpectedly.");

        var defaults = (await stack.AdminGet($"{realm}/clients/{sellerId}/default-client-scopes")).AsArray();
        Assert.Contains(defaults, scope => scope!["name"]!.GetValue<string>() == "preserved-custom");
        foreach (var name in new[] { "basic", "profile", "email", "merchora-api-audience" })
        {
            var id = Id(defaults.Single(scope => scope!["name"]!.GetValue<string>() == name)!);
            // Only the already-enabled fixture client receives copied links, never a public app enablement.
            await stack.AdminMutate(HttpMethod.Put, $"{realm}/clients/{testId}/default-client-scopes/{id}");
        }
        var token = new JsonWebToken(await stack.Token(realm: realm));
        Assert.False(string.IsNullOrWhiteSpace(token.Subject));
        Assert.Equal("member@integration.invalid", token.GetClaim("email").Value);
        Assert.Equal("Integration", token.GetClaim("given_name").Value);

        var basicId = Id(defaults.Single(scope => scope!["name"]!.GetValue<string>() == "basic")!);
        var emailId = Id(defaults.Single(scope => scope!["name"]!.GetValue<string>() == "email")!);
        var emailMappers = (await stack.AdminGet($"{realm}/client-scopes/{emailId}/protocol-mappers/models")).AsArray();
        await stack.AdminMutate(HttpMethod.Delete, $"{realm}/client-scopes/{emailId}/protocol-mappers/models/{Id(emailMappers[0]!)}");
        var repaired = await stack.Upgrade(realm, apply: true);
        Assert.Equal(1, repaired.MappersCreated);
        Assert.Equal(0, repaired.ScopesCreated + repaired.LinksCreated);

        await stack.AdminMutate(HttpMethod.Delete, $"{realm}/clients/{sellerId}/default-client-scopes/{emailId}");
        await stack.AdminMutate(HttpMethod.Put, $"{realm}/clients/{sellerId}/optional-client-scopes/{emailId}");
        await Assert.ThrowsAsync<InvalidOperationException>(() => stack.Upgrade(realm, apply: true));
        Assert.Contains((await stack.AdminGet($"{realm}/clients/{sellerId}/optional-client-scopes")).AsArray(),
            scope => scope!["name"]!.GetValue<string>() == "email");
        await stack.AdminMutate(HttpMethod.Delete, $"{realm}/clients/{sellerId}/optional-client-scopes/{emailId}");
        await stack.AdminMutate(HttpMethod.Put, $"{realm}/clients/{sellerId}/default-client-scopes/{emailId}");

        var basicMappers = (await stack.AdminGet($"{realm}/client-scopes/{basicId}/protocol-mappers/models")).AsArray();
        var sub = basicMappers.Single(mapper => mapper!["name"]!.GetValue<string>() == "sub")!.DeepClone();
        sub["config"]!["access.token.claim"] = "false";
        await stack.AdminMutate(HttpMethod.Put, $"{realm}/client-scopes/{basicId}/protocol-mappers/models/{Id(sub)}", sub);
        await stack.AdminMutate(HttpMethod.Delete, $"{realm}/clients/{sellerId}/default-client-scopes/{emailId}");
        await Assert.ThrowsAsync<InvalidOperationException>(() => stack.Upgrade(realm, apply: true));
        var afterConflict = (await stack.AdminGet($"{realm}/clients/{sellerId}/default-client-scopes")).AsArray();
        Assert.DoesNotContain(afterConflict, scope => scope!["name"]!.GetValue<string>() == "email");
        Assert.True(JsonNode.DeepEquals(ClientSettings(originalClients), ClientSettings(await stack.AdminGet(realm + "/clients"))), "Conflict preflight changed non-scope client settings.");
    }

    public static async Task DatabaseSchemaAndOutageRecovery(LiveStack stack)
    {
        var address = stack.Bases[0];
        await CheckHealth(stack, address, HttpStatusCode.OK);
        await stack.ExecuteSchemaSql("ALTER TABLE \"StoreMemberships\" RENAME TO \"StoreMemberships_probe_backup\"");
        try { await CheckHealth(stack, address, HttpStatusCode.ServiceUnavailable); }
        finally { await stack.ExecuteSchemaSql("ALTER TABLE \"StoreMemberships_probe_backup\" RENAME TO \"StoreMemberships\""); }
        await stack.ExecuteSchemaSql("DROP INDEX \"IX_StoreMemberships_Issuer_Subject_TenantId_StoreId\"");
        try { await CheckHealth(stack, address, HttpStatusCode.ServiceUnavailable); }
        finally { await stack.ExecuteSchemaSql("CREATE UNIQUE INDEX \"IX_StoreMemberships_Issuer_Subject_TenantId_StoreId\" ON \"StoreMemberships\" (\"Issuer\", \"Subject\", \"TenantId\", \"StoreId\")"); }

        await using var db = stack.NewDb();
        var migration = (await db.Database.GetAppliedMigrationsAsync()).First();
        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM \"__EFMigrationsHistory\" WHERE \"MigrationId\" = {migration}");
        try { await CheckHealth(stack, address, HttpStatusCode.ServiceUnavailable); }
        finally { await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO \"__EFMigrationsHistory\" VALUES ({migration}, {"10.0.15"})"); }
        await CheckHealth(stack, address, HttpStatusCode.OK);
        await stack.ExecuteSchemaSql("ALTER TABLE \"UserProfiles\" RENAME TO \"UserProfiles_probe_backup\"");
        try { await CheckHealth(stack, address, HttpStatusCode.ServiceUnavailable); }
        finally { await stack.ExecuteSchemaSql("ALTER TABLE \"UserProfiles_probe_backup\" RENAME TO \"UserProfiles\""); }
        await stack.ExecuteSchemaSql("DROP INDEX \"IX_UserProfiles_Issuer_Subject\"");
        try { await CheckHealth(stack, address, HttpStatusCode.ServiceUnavailable); }
        finally { await stack.ExecuteSchemaSql("CREATE UNIQUE INDEX \"IX_UserProfiles_Issuer_Subject\" ON \"UserProfiles\" (\"Issuer\", \"Subject\")"); }
        await stack.ExecuteSchemaSql("ALTER TABLE \"Tenants\" RENAME TO \"Tenants_probe_backup\"");
        try { await CheckHealth(stack, address, HttpStatusCode.ServiceUnavailable); }
        finally { await stack.ExecuteSchemaSql("ALTER TABLE \"Tenants_probe_backup\" RENAME TO \"Tenants\""); }
        await stack.ExecuteSchemaSql("DROP INDEX \"IX_TenantMembers_OneOwner\"");
        try { await CheckHealth(stack, address, HttpStatusCode.ServiceUnavailable); }
        finally { await stack.ExecuteSchemaSql("CREATE UNIQUE INDEX \"IX_TenantMembers_OneOwner\" ON \"TenantMembers\" (\"TenantId\") WHERE \"Role\" = 0"); }
        await stack.ExecuteSchemaSql("ALTER TABLE \"StoreMembers\" RENAME TO \"StoreMembers_probe_backup\"");
        try { await CheckHealth(stack, address, HttpStatusCode.ServiceUnavailable); }
        finally { await stack.ExecuteSchemaSql("ALTER TABLE \"StoreMembers_probe_backup\" RENAME TO \"StoreMembers\""); }
        await stack.ExecuteSchemaSql("DROP INDEX \"IX_Stores_Slug\"");
        try { await CheckHealth(stack, address, HttpStatusCode.ServiceUnavailable); }
        finally { await stack.ExecuteSchemaSql("CREATE UNIQUE INDEX \"IX_Stores_Slug\" ON \"Stores\" (\"Slug\")"); }
        await stack.ExecuteSchemaSql("ALTER TABLE \"StoreConfigurations\" RENAME TO \"StoreConfigurations_probe_backup\"");
        try { await CheckHealth(stack, address, HttpStatusCode.ServiceUnavailable); }
        finally { await stack.ExecuteSchemaSql("ALTER TABLE \"StoreConfigurations_probe_backup\" RENAME TO \"StoreConfigurations\""); }
        stack.SetDatabaseAvailable(false);
        try { await CheckHealth(stack, address, HttpStatusCode.ServiceUnavailable); }
        finally { stack.SetDatabaseAvailable(true); }
        await CheckHealth(stack, address, HttpStatusCode.OK);
    }

    public static async Task IdentityOutageRecovery(LiveStack stack)
    {
        await using var identity = await MetadataDependency.Start();
        var host = await stack.StartReadinessHost(identity.Address);
        await CheckHealth(stack, host.Address, HttpStatusCode.OK);
        foreach (var failure in new[] { "discovery", "keys" })
        {
            identity.Failure = failure;
            await CheckHealth(stack, host.Address, HttpStatusCode.ServiceUnavailable);
            identity.Failure = "";
            await CheckHealth(stack, host.Address, HttpStatusCode.OK);
        }
    }

    private static async Task CheckHealth(LiveStack stack, string address, HttpStatusCode expected)
    {
        using var ready = await stack.Http.GetAsync(address + "/health/ready");
        Assert.Equal(expected, ready.StatusCode);
        var json = JsonNode.Parse(await ready.Content.ReadAsStringAsync())!.AsObject();
        Assert.Single(json);
        Assert.Equal(expected == HttpStatusCode.OK ? "ready" : "not-ready", json["status"]!.GetValue<string>());
        using var live = await stack.Http.GetAsync(address + "/health/live");
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
    }
    private static string Id(JsonNode node) => node["id"]!.GetValue<string>();
    private static string ClientId(JsonArray clients, string name) => Id(clients.Single(client => client!["clientId"]!.GetValue<string>() == name)!);
    private static JsonObject ClientSettings(JsonNode clients)
    {
        var result = new JsonObject();
        foreach (var client in clients.AsArray())
        {
            var settings = client!.DeepClone().AsObject();
            settings.Remove("defaultClientScopes"); // This is the one intentional change, verified separately.
            result[client["clientId"]!.GetValue<string>()] = settings;
        }
        return result;
    }
}
