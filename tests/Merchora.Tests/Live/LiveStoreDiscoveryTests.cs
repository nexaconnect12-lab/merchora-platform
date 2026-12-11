using System.Net;
using System.Net.Http.Json;
using Merchora.Application;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Xunit;

namespace Merchora.Tests.Live;

internal static class LiveStoreDiscoveryTests
{
    public static async Task DiscoveryIsScopedAndPaginated(LiveStack stack)
    {
        var token = await stack.Token(username: "discovery-owner");
        var customer = await stack.Token("customer-pkce", "discovery-owner");
        var otherToken = await stack.Token(username: "discovery-other");
        var identity = new IdentityKey(stack.Issuer, new JsonWebToken(token).Subject);
        await using var db = stack.NewDb();
        foreach (var address in stack.Bases)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await Send(stack, address, "", "/api/seller/stores")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await Send(stack, address, "", "/api/seller/dashboard")).StatusCode);
            using var empty = await Send(stack, address, token, "/api/seller/stores");
            Assert.Equal(HttpStatusCode.OK, empty.StatusCode); Assert.Empty((await empty.Content.ReadFromJsonAsync<StorePage>())!.Items);
        }
        Assert.False(await db.UserProfiles.AnyAsync(x => x.Issuer == identity.Issuer && x.Subject == identity.Subject));
        var grants = new List<StoreMember>();
        for (var i = 0; i < 5; i++) grants.Add(await StoreTestData.Seed(db, identity));
        var foreign = await StoreTestData.Seed(db, new(stack.Issuer, new JsonWebToken(otherToken).Subject));
        var profiles = new UserProfiles(db, TimeProvider.System);
        Assert.True(StoreConfigurationInput.TryCreate("hidden-description-marker", "SG", "SGD", "en", "hidden-policy-marker", null, null, out var input));
        var configs = new StoreConfigurations(db, profiles, TimeProvider.System);
        Assert.Null((await configs.ReplaceAsync(identity, grants[0].TenantId, grants[0].StoreId, 0, input, default)).Error);
        foreach (var address in stack.Bases)
        {
            var rows = new List<StoreSummary>(); string? cursor = null;
            do
            {
                using var response = await Send(stack, address, customer, "/api/seller/stores?pageSize=2" + (cursor == null ? "" : "&afterSlug=" + cursor));
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                var json = await response.Content.ReadAsStringAsync();
                Assert.DoesNotContain("hidden-description-marker", json); Assert.DoesNotContain("hidden-policy-marker", json);
                var page = (await response.Content.ReadFromJsonAsync<StorePage>())!;
                Assert.InRange(page.Items.Count, 1, 2); rows.AddRange(page.Items); cursor = page.NextAfterSlug;
                Assert.True(rows.Count <= 5, "Pagination must terminate without duplicates.");
            } while (cursor != null);
            Assert.Equal(grants.Select(x => x.StoreId).Order(), rows.Select(x => x.Id).Order());
            Assert.Equal(rows.Select(x => x.Slug).Order(StringComparer.Ordinal), rows.Select(x => x.Slug));
            Assert.Single(rows, x => x.IsConfigured && x.ConfigurationRevision == 1);
            Assert.All(rows, x => Assert.Equal("Unpublished", x.PublicationStatus));
            using var summary = await Send(stack, address, token, "/api/seller/dashboard");
            Assert.Equal(new StoreDashboardSummary(5, 1, 4), await summary.Content.ReadFromJsonAsync<StoreDashboardSummary>());
            using var otherList = await Send(stack, address, otherToken, "/api/seller/stores?tenantId=" + grants[0].TenantId);
            Assert.Equal(foreign.StoreId, Assert.Single((await otherList.Content.ReadFromJsonAsync<StorePage>())!.Items).Id);
            Assert.Equal(HttpStatusCode.BadRequest, (await Send(stack, address, token, "/api/seller/stores?pageSize=101")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Send(stack, address, token, "/api/seller/stores?afterSlug=UPPER")).StatusCode);
        }
        Assert.Empty((await new StoreDiscovery(db).ListAsync(new(stack.Issuer + "-other", identity.Subject), 20, null, default)).Items);
        // Product flags are independent of owner discovery; removing store/tenant membership takes effect immediately.
        grants[0].CanEditProducts = false; grants[0].CanApproveProducts = false; await db.SaveChangesAsync();
        using (var stillVisible = await Send(stack, stack.Bases[0], token, "/api/seller/dashboard"))
            Assert.Equal(new StoreDashboardSummary(5, 1, 4), await stillVisible.Content.ReadFromJsonAsync<StoreDashboardSummary>());
        var firstPage = await new StoreDiscovery(db).ListAsync(identity, 1, null, default);
        var deletedCursor = firstPage.NextAfterSlug!;
        var cursorGrant = grants.Single(x => x.StoreId == firstPage.Items[0].Id);
        db.Remove(cursorGrant); await db.SaveChangesAsync();
        var continuation = await new StoreDiscovery(db).ListAsync(identity, 100, deletedCursor, default);
        Assert.Equal(4, continuation.Items.Count); Assert.DoesNotContain(continuation.Items, x => x.Id == cursorGrant.StoreId);
        var owner = await db.TenantMembers.SingleAsync(x => x.TenantId == grants[0].TenantId); db.Remove(owner); await db.SaveChangesAsync();
        foreach (var address in stack.Bases)
        {
            using var list = await Send(stack, address, token, "/api/seller/stores?afterSlug=" + deletedCursor);
            Assert.Empty((await list.Content.ReadFromJsonAsync<StorePage>())!.Items);
            using var summary = await Send(stack, address, token, "/api/seller/dashboard");
            Assert.Equal(new StoreDashboardSummary(0, 0, 0), await summary.Content.ReadFromJsonAsync<StoreDashboardSummary>());
        }
    }
    private static async Task<HttpResponseMessage> Send(LiveStack stack, string address, string token, string path)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, address + path);
        if (token.Length > 0) request.Headers.Authorization = new("Bearer", token);
        return await stack.Http.SendAsync(request);
    }
}
