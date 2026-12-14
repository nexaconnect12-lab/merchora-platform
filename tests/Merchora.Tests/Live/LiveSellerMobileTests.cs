using System.Diagnostics;
using System.Text.Json.Nodes;
using Merchora.Application;
using Merchora.Infrastructure;
using Merchora.Domain;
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
        await RunDriver(stack, "discovery");
        Assert.Equal(before, new[] { await db.UserProfiles.CountAsync(), await db.SellerProfiles.CountAsync(), await db.Stores.CountAsync(), await db.StoreMembers.CountAsync() });
    }

    public static async Task AndroidCompleteSetupUsesRealOwnedCommands(LiveStack stack)
    {
        var clients = (await stack.AdminGet(stack.Realm + "/clients")).AsArray();
        var client = clients.Single(c => c!["clientId"]!.GetValue<string>() == "merchora-seller-mobile")!;
        client["enabled"] = true;
        client["redirectUris"] = new JsonArray("dev.merchora.seller:/oauthredirect");
        client["attributes"]!["post.logout.redirect.uris"] = "dev.merchora.seller:/logout";
        await stack.AdminMutate(HttpMethod.Put, stack.Realm + "/clients/" + client["id"]!.GetValue<string>(), client);
        var subject = new JsonWebToken(await stack.Token(username: "mobile-setup")).Subject;
        var other = new IdentityKey(stack.Issuer, new JsonWebToken(await stack.Token(username: "mobile-other")).Subject);
        await using var db = stack.NewDb();
        Assert.False(await db.UserProfiles.AnyAsync(p => p.Issuer == stack.Issuer && p.Subject == subject));
        var foreign = await StoreTestData.Seed(db, other);
        var foreignStore = await db.Stores.SingleAsync(s => s.Id == foreign.StoreId);
        db.Entry(foreignStore).Property(s => s.Slug).CurrentValue = "native-taken";
        await db.SaveChangesAsync();
        var before = await Counts(db);
        await RunDriver(stack, "setup", foreign.TenantId, foreign.StoreId);
        db.ChangeTracker.Clear();
        Assert.Equal(before.Select(n => n + 1).ToArray(), await Counts(db));
        var profile = await db.UserProfiles.SingleAsync(p => p.Issuer == stack.Issuer && p.Subject == subject);
        var seller = await db.SellerProfiles.SingleAsync(s => s.UserProfileId == profile.Id);
        Assert.Equal(SellerVerificationStatus.PendingVerification, seller.VerificationStatus);
        var tenant = await db.Tenants.SingleAsync(t => t.SellerProfileId == seller.Id);
        Assert.Equal("Native setup business", tenant.BusinessName);
        Assert.Equal(profile.Id, (await db.TenantMembers.SingleAsync(m => m.TenantId == tenant.Id)).UserProfileId);
        var store = await db.Stores.SingleAsync(s => s.TenantId == tenant.Id);
        Assert.Equal("native-setup-store", store.Slug); Assert.Equal("Native setup store", store.Name);
        Assert.Equal(StorePublicationStatus.Unpublished, store.PublicationStatus);
        Assert.Equal(profile.Id, (await db.StoreMembers.SingleAsync(m => m.StoreId == store.Id)).UserProfileId);
        var config = await db.StoreConfigurations.SingleAsync(c => c.StoreId == store.Id);
        Assert.Equal(3, config.Revision); Assert.Equal("SG", config.BusinessCountry);
        Assert.Equal("SGD", config.DefaultCurrency); Assert.Equal("en", config.PreferredLanguage);
        Assert.Equal("Native initial description", config.Description);
        Assert.Equal("Native draft policy", config.DeliveryPolicy);
        Assert.Equal("", config.ReturnPolicy); Assert.Equal("", config.CancellationPolicy);
        Assert.False(await db.StoreMembers.AnyAsync(m => m.StoreId == foreign.StoreId && m.UserProfileId == profile.Id));
        Assert.Equal("native-taken", (await db.Stores.SingleAsync(s => s.Id == foreign.StoreId)).Slug);
        Assert.False(await db.StoreConfigurations.AnyAsync(c => c.StoreId == foreign.StoreId));
    }

    private static async Task<int[]> Counts(PlatformDbContext db) => [
        await db.UserProfiles.CountAsync(), await db.SellerProfiles.CountAsync(), await db.Tenants.CountAsync(),
        await db.TenantMembers.CountAsync(), await db.Stores.CountAsync(), await db.StoreMembers.CountAsync(),
        await db.StoreConfigurations.CountAsync()];

    private static async Task RunDriver(LiveStack stack, string scenario, Guid? foreignTenant = null, Guid? foreignStore = null)
    {
        var root = Environment.GetEnvironmentVariable("MERCHORA_LIVE_REPO_ROOT")!;
        var start = new ProcessStartInfo("pwsh") { WorkingDirectory = root, UseShellExecute = false,
            CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add("-NoProfile"); start.ArgumentList.Add("-File");
        start.ArgumentList.Add(Path.Combine(root, "scripts", "test-mobile-native-driver.ps1"));
        start.ArgumentList.Add("-Scenario"); start.ArgumentList.Add(scenario);
        foreach (var key in start.Environment.Keys.Where(k => k.StartsWith("MERCHORA_LIVE_", StringComparison.Ordinal)).ToArray()) start.Environment.Remove(key);
        start.Environment["MERCHORA_MOBILE_ISSUER"] = stack.Issuer;
        start.Environment["MERCHORA_MOBILE_GATEWAY_PORT"] = new Uri(stack.Bases[1]).Port.ToString(System.Globalization.CultureInfo.InvariantCulture);
        start.Environment["MERCHORA_MOBILE_PASSWORD"] = stack.FixturePassword;
        if (scenario == "setup")
        {
            start.Environment["MERCHORA_SETUP_FOREIGN_TENANT"] = foreignTenant!.Value.ToString();
            start.Environment["MERCHORA_SETUP_FOREIGN_STORE"] = foreignStore!.Value.ToString();
        }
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
                stages.LastOrDefault(l => l.Contains("MOBILE_SETUP_PHASE:", StringComparison.Ordinal)),
                stages.LastOrDefault(l => l.Contains("MOBILE_SETUP_LOCATION:", StringComparison.Ordinal)),
                stages.LastOrDefault(l => l.Contains("MOBILE_SETUP_STORE_RESULT:", StringComparison.Ordinal)),
                stages.LastOrDefault(l => l.Contains("MOBILE_AUTH_RESULT:", StringComparison.Ordinal)),
                stages.LastOrDefault(l => l.Contains("MOBILE_BUILD_RESULT:", StringComparison.Ordinal)),
                stages.LastOrDefault(l => l.Contains("MOBILE_BROWSER_PHASE:", StringComparison.Ordinal)),
            }.Where(l => l != null));
            if (phase.Length == 0) phase = stages.LastOrDefault() ?? "Native mobile driver did not finish.";
            Assert.True(process.ExitCode == 0 && lines.Any(l => l.Trim() == "Mobile native checks passed"), phase ?? "Native mobile driver did not finish.");
        }
        finally { if (!process.HasExited) { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(); } }
    }
}
