using System.Diagnostics;
using System.Text.Json.Nodes;
using Merchora.Application;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Xunit;

namespace Merchora.Tests.Live;

public sealed class MobileFactAttribute : FactAttribute
{
    public MobileFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("MERCHORA_MOBILE_NATIVE") != "1")
            Skip = "Opt-in owned Android emulator: scripts/test-live.ps1 -NativeMobile.";
    }
}

internal static class LiveSellerMobileTests
{
    public static async Task AndroidSystemBrowserAndSecureStorageUsePrivateDiscovery(LiveStack stack)
    {
        var root = Environment.GetEnvironmentVariable("MERCHORA_LIVE_REPO_ROOT")!;
        var clients = (await stack.AdminGet(stack.Realm + "/clients")).AsArray();
        var client = clients.Single(c => c!["clientId"]!.GetValue<string>() == "merchora-seller-mobile")!;
        client["enabled"] = true;
        client["redirectUris"] = new JsonArray("dev.merchora.seller:/oauthredirect");
        client["attributes"]!["post.logout.redirect.uris"] = "dev.merchora.seller:/logout";
        await stack.AdminMutate(HttpMethod.Put, stack.Realm + "/clients/" + client["id"]!.GetValue<string>(), client);
        var identity = new IdentityKey(stack.Issuer, new JsonWebToken(await stack.Token(username: "mobile-owner")).Subject);
        var other = new IdentityKey(stack.Issuer, new JsonWebToken(await stack.Token(username: "mobile-other")).Subject);
        await using var db = stack.NewDb();
        for (var i = 0; i < 21; i++) await StoreTestData.Seed(db, identity);
        await StoreTestData.Seed(db, other);
        var before = new[] { await db.UserProfiles.CountAsync(), await db.SellerProfiles.CountAsync(), await db.Stores.CountAsync(), await db.StoreMembers.CountAsync() };
        var start = new ProcessStartInfo("pwsh") { WorkingDirectory = root, UseShellExecute = false,
            CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add("-NoProfile"); start.ArgumentList.Add("-File");
        start.ArgumentList.Add(Path.Combine(root, "scripts", "test-mobile-native-driver.ps1"));
        foreach (var key in start.Environment.Keys.Where(k => k.StartsWith("MERCHORA_LIVE_", StringComparison.Ordinal)).ToArray()) start.Environment.Remove(key);
        start.Environment["MERCHORA_MOBILE_ISSUER"] = stack.Issuer;
        start.Environment["MERCHORA_MOBILE_GATEWAY_PORT"] = new Uri(stack.Bases[1]).Port.ToString(System.Globalization.CultureInfo.InvariantCulture);
        start.Environment["MERCHORA_MOBILE_PASSWORD"] = stack.FixturePassword;
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(); var errors = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(20));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
            var lines = (await output).Split('\n'); await errors;
            var stages = lines.Where(l => l.StartsWith("Mobile native phase:", StringComparison.Ordinal)).ToArray();
            var phase = string.Join("; ", new[] {
                stages.LastOrDefault(l => l.Contains("MOBILE_NATIVE_PHASE:", StringComparison.Ordinal)),
                stages.LastOrDefault(l => l.Contains("MOBILE_AUTH_RESULT:", StringComparison.Ordinal)),
                stages.LastOrDefault(l => l.Contains("MOBILE_BUILD_RESULT:", StringComparison.Ordinal)),
                stages.LastOrDefault(l => l.Contains("MOBILE_BROWSER_PHASE:", StringComparison.Ordinal)),
            }.Where(l => l != null));
            if (phase.Length == 0) phase = stages.LastOrDefault() ?? "Native mobile driver did not finish.";
            Assert.True(process.ExitCode == 0 && lines.Any(l => l.Trim() == "Mobile native checks passed"), phase ?? "Native mobile driver did not finish.");
            Assert.Equal(before, new[] { await db.UserProfiles.CountAsync(), await db.SellerProfiles.CountAsync(), await db.Stores.CountAsync(), await db.StoreMembers.CountAsync() });
        }
        finally { if (!process.HasExited) { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(); } }
    }
}
