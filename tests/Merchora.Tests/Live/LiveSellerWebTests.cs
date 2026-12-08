using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Merchora.Application;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Xunit;

namespace Merchora.Tests.Live;

internal static class LiveSellerWebTests
{
    public static async Task BrowserSecurityAndDashboard(LiveStack stack)
    {
        var root = Environment.GetEnvironmentVariable("MERCHORA_LIVE_REPO_ROOT")!;
        var web = Path.Combine(root, "apps", "seller-web");
        Assert.True(File.Exists(Path.Combine(web, ".next", "BUILD_ID")), "Build seller-web before running live tests.");
        using var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port; listener.Stop();
        var origin = $"http://127.0.0.1:{port}";
        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var clients = (await stack.AdminGet(stack.Realm + "/clients")).AsArray();
        var template = clients.Single(c => c!["clientId"]!.GetValue<string>() == "merchora-seller-web")!.DeepClone();
        template.AsObject().Remove("id"); template["clientId"] = "seller-web-integration";
        template["enabled"] = true; template["secret"] = secret; template["publicClient"] = false;
        template["clientAuthenticatorType"] = "client-secret";
        template["redirectUris"] = new JsonArray(origin + "/auth/callback");
        template["attributes"]!["post.logout.redirect.uris"] = origin + "/?signedout=1";
        await stack.AdminMutate(HttpMethod.Post, stack.Realm + "/clients", template);
        await using var db = stack.NewDb();
        var token = await stack.Token(username: "web-owner");
        var otherToken = await stack.Token(username: "web-other");
        var identity = new IdentityKey(stack.Issuer, new JsonWebToken(token).Subject);
        var grants = new List<StoreMember>();
        for (var i = 0; i < 21; i++) grants.Add(await StoreTestData.Seed(db, identity));
        var foreign = await StoreTestData.Seed(db, new(stack.Issuer, new JsonWebToken(otherToken).Subject));
        var first = grants[0];
        Assert.True(StoreConfigurationInput.TryCreate("private-description-web-marker", "SG", "SGD", "en", "private-policy-web-marker", null, null, out var input));
        Assert.Null((await new StoreConfigurations(db, new UserProfiles(db, TimeProvider.System), TimeProvider.System).ReplaceAsync(identity, first.TenantId, first.StoreId, 0, input, default)).Error);
        var directory = Path.Combine(root, ".artifacts", "seller-web-live", Guid.NewGuid().ToString("N"));
        var start = new ProcessStartInfo("node") { WorkingDirectory = web, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true };
        start.ArgumentList.Add("tests/live-browser.mjs");
        foreach (var key in start.Environment.Keys.Where(k => k.StartsWith("MERCHORA_LIVE_", StringComparison.Ordinal)).ToArray()) start.Environment.Remove(key);
        foreach (var pair in new Dictionary<string,string> {
            ["WEB_TEST_ORIGIN"] = origin, ["WEB_TEST_API"] = stack.Bases[1], ["WEB_TEST_ISSUER"] = stack.Issuer,
            ["WEB_TEST_CLIENT"] = "seller-web-integration", ["WEB_TEST_SECRET"] = secret, ["WEB_TEST_PASSWORD"] = stack.FixturePassword,
            ["WEB_TEST_DIRECTORY"] = directory, ["WEB_TEST_STORE"] = JsonSerializer.Serialize(new { tenantId = first.TenantId, storeId = first.StoreId, foreignTenantId = foreign.TenantId, foreignStoreId = foreign.StoreId }) }) start.Environment[pair.Key] = pair.Value;
        using var process = Process.Start(start)!;
        var errors = process.StandardError.ReadToEndAsync();
        var passed = false;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(80));
        try
        {
            while (await process.StandardOutput.ReadLineAsync(timeout.Token) is { } line)
            {
                switch (line)
                {
                    case "WEB_OUTAGE": stack.SetDatabaseAvailable(false); await process.StandardInput.WriteLineAsync("continue"); break;
                    case "WEB_RECOVER": stack.SetDatabaseAvailable(true); await process.StandardInput.WriteLineAsync("continue"); break;
                    case "WEB_REVOKE": db.Remove(first); await db.SaveChangesAsync(); await process.StandardInput.WriteLineAsync("continue"); break;
                    default: passed |= line.StartsWith("Seller web Chromium checks passed", StringComparison.Ordinal); break;
                }
            }
            await process.WaitForExitAsync(timeout.Token);
            // Driver emits only a fixed phase label on failure; never print raw browser/network diagnostics.
            var safeError = (await errors).Split('\n').FirstOrDefault(line => line.StartsWith("Seller web Chromium check failed at:", StringComparison.Ordinal));
            Assert.True(process.ExitCode == 0 && passed, safeError ?? "Seller web Chromium test did not finish successfully.");
        }
        finally { stack.SetDatabaseAvailable(true); if (!process.HasExited) { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(); } }
    }
}
