using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Merchora.Application;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Merchora.Tests;

public sealed class StoreDiscoveryTests
{
    [Theory]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=-1")]
    [InlineData("pageSize=101")]
    [InlineData("pageSize=invalid")]
    [InlineData("afterSlug=")]
    [InlineData("afterSlug=ab")]
    [InlineData("afterSlug=UPPER")]
    public async Task InvalidPaginationIsRejected(string query)
    {
        await using var factory = new ApiFactory(); using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Identity", "member");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/seller/stores?" + query)).StatusCode);
    }

    [Fact]
    public async Task PagesAndSummaryExposeOnlyCurrentOwnedStoresAndSetupState()
    {
        await using var factory = new ApiFactory { SeedStore = true }; using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/seller/stores")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/seller/dashboard")).StatusCode);
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        for (var i = 0; i < 4; i++) await StoreTestData.Seed(db, new("test-issuer", "member"));
        await StoreTestData.Seed(db, new("test-issuer", "other"));
        var profiles = new UserProfiles(db, TimeProvider.System);
        var config = new StoreConfigurations(db, profiles, TimeProvider.System);
        Assert.True(StoreConfigurationInput.TryCreate("private-description-marker", "SG", "SGD", "en", "private-policy-marker", null, null, out var input));
        Assert.Null((await config.ReplaceAsync(new("test-issuer", "member"), ApiFactory.Tenant, ApiFactory.Store, 0, input, default)).Error);
        client.DefaultRequestHeaders.Add("X-Test-Identity", "member");
        var rows = new List<StoreSummary>(); string? cursor = null;
        do
        {
            var page = (await client.GetFromJsonAsync<StorePage>("/api/seller/stores?pageSize=2" + (cursor == null ? "" : "&afterSlug=" + cursor)))!;
            Assert.InRange(page.Items.Count, 1, 2); rows.AddRange(page.Items); cursor = page.NextAfterSlug;
            Assert.True(rows.Count <= 5, "Pagination must terminate without duplicates.");
        } while (cursor != null);
        Assert.Equal(5, rows.Count); Assert.Equal(5, rows.Select(x => x.Id).Distinct().Count());
        Assert.Equal(rows.Select(x => x.Slug).Order(StringComparer.Ordinal), rows.Select(x => x.Slug));
        Assert.All(rows, x => Assert.Equal(ApiFactory.Tenant, x.TenantId));
        Assert.Single(rows, x => x.IsConfigured && x.ConfigurationRevision == 1);
        Assert.Equal(new StoreDashboardSummary(5, 1, 4), await client.GetFromJsonAsync<StoreDashboardSummary>("/api/seller/dashboard"));
        var json = await client.GetStringAsync("/api/seller/stores?pageSize=100");
        Assert.DoesNotContain("private-description-marker", json); Assert.DoesNotContain("private-policy-marker", json);
        var item = JsonNode.Parse(json)!["items"]![0]!.AsObject();
        Assert.Equal(8, item.Count); Assert.False(item.ContainsKey("userProfileId"));
        var beyond = (await client.GetFromJsonAsync<StorePage>("/api/seller/stores?afterSlug=zzzzzz"))!;
        Assert.Empty(beyond.Items); Assert.Null(beyond.NextAfterSlug);
        var member = await db.StoreMembers.SingleAsync(x => x.StoreId == ApiFactory.Store);
        db.Remove(member); await db.SaveChangesAsync();
        Assert.Equal(new StoreDashboardSummary(4, 0, 4), await client.GetFromJsonAsync<StoreDashboardSummary>("/api/seller/dashboard"));
        var owner = await db.TenantMembers.SingleAsync(x => x.TenantId == ApiFactory.Tenant); db.Remove(owner); await db.SaveChangesAsync();
        Assert.Empty((await client.GetFromJsonAsync<StorePage>("/api/seller/stores"))!.Items);
        Assert.Equal(new StoreDashboardSummary(0, 0, 0), await client.GetFromJsonAsync<StoreDashboardSummary>("/api/seller/dashboard"));
    }

    [Fact]
    public async Task EmptyDiscoveryHasNoProvisioningSideEffectsAndWrongIssuerCannotList()
    {
        await using var factory = new ApiFactory { SeedStore = true }; using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Identity", "fresh-account");
        Assert.Empty((await client.GetFromJsonAsync<StorePage>("/api/seller/stores?tenantId=" + ApiFactory.Tenant))!.Items);
        Assert.Equal(new StoreDashboardSummary(0, 0, 0), await client.GetFromJsonAsync<StoreDashboardSummary>("/api/seller/dashboard"));
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.False(await db.UserProfiles.AnyAsync(x => x.Subject == "fresh-account"));
        Assert.Empty((await new StoreDiscovery(db).ListAsync(new("wrong-issuer", "member"), 20, null, default)).Items);
        Assert.Equal(new StoreDashboardSummary(0, 0, 0), await new StoreDiscovery(db).SummarizeAsync(new("wrong-issuer", "member"), default));
    }
}
