using System.Net;
using System.Net.Http.Json;
using Merchora.Application;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace Merchora.Tests.Live;

internal static class LiveStoreTests
{
    public static async Task CreationAndIsolation(LiveStack stack)
    {
        var token = await stack.Token(username: "store-owner");
        var customer = await stack.Token("customer-pkce", "store-owner");
        var otherToken = await stack.Token(username: "store-other");
        var tenant = await Onboard(stack, token); var otherTenant = await Onboard(stack, otherToken);
        var path = $"/api/tenants/{tenant}/stores"; var otherPath = $"/api/tenants/{otherTenant}/stores";
        await using var db = stack.NewDb(); var before = await db.Stores.CountAsync();
        foreach (var address in stack.Bases)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await Send(stack, address, "", path, new { name = "Shop", slug = "my-shop" })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(stack, address, otherToken, path, new { name = "Shop", slug = "my-shop" })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Send(stack, address, token, path, new { name = "Shop", slug = "my-shop", ownerId = Guid.NewGuid() })).StatusCode);
        }
        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(async i =>
        {
            using var response = await Send(stack, stack.Bases[i % 2], i % 2 == 0 ? token : customer, path, new { name = " Shop ", slug = "MY-SHOP" });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<StoreView>())!;
        }));
        var first = results[0]; Assert.All(results, value => Assert.Equal(first, value));
        Assert.Equal("Unpublished", first.PublicationStatus); Assert.Equal("my-shop", first.Slug);
        Assert.Equal(before + 1, await db.Stores.CountAsync());
        Assert.Single(await db.StoreMembers.Where(x => x.StoreId == first.Id).ToListAsync());
        using var second = await Send(stack, stack.Bases[0], token, path, new { name = "Second", slug = "second-shop" });
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        // Different tenants race for one global slug: exactly one winner, with no partial loser membership.
        var race = await Task.WhenAll(
            Send(stack, stack.Bases[0], token, path, new { name = "Race", slug = "global-race" }),
            Send(stack, stack.Bases[1], otherToken, otherPath, new { name = "Race", slug = "global-race" }));
        Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }, race.Select(r => r.StatusCode).OrderBy(x => x).ToArray());
        foreach (var response in race) response.Dispose();
        var raceStore = await db.Stores.SingleAsync(x => x.Slug == "global-race");
        Assert.Single(await db.StoreMembers.Where(x => x.StoreId == raceStore.Id).ToListAsync());
        foreach (var address in stack.Bases)
        {
            Assert.Equal(HttpStatusCode.OK, (await Send(stack, address, customer, path + "/" + first.Id)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Send(stack, address, otherToken, path + "/" + first.Id)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Send(stack, address, token, otherPath + "/" + first.Id)).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await Send(stack, address, otherToken, otherPath, new { name = "Shop", slug = "my-shop" })).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await Send(stack, address, token, path, new { name = "Changed", slug = "my-shop" })).StatusCode);
        }
        await stack.CheckBoth(tenant, first.Id, token, HttpStatusCode.OK);
        await stack.CheckBoth(tenant, first.Id, otherToken, HttpStatusCode.Forbidden);
        var tenantOwner = await db.TenantMembers.SingleAsync(x => x.TenantId == tenant);
        db.Remove(tenantOwner); await db.SaveChangesAsync();
        try
        {
            await stack.CheckBoth(tenant, first.Id, token, HttpStatusCode.Forbidden);
            Assert.Equal(HttpStatusCode.NotFound, (await Send(stack, stack.Bases[1], token, path + "/" + first.Id)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(stack, stack.Bases[0], token, path, new { name = "Denied", slug = "revoked-tenant" })).StatusCode);
            Assert.False(await db.Stores.AnyAsync(x => x.Slug == "revoked-tenant"));
        }
        finally { db.Add(new TenantMember(tenant, tenantOwner.UserProfileId, DateTimeOffset.UtcNow)); await db.SaveChangesAsync(); }
        var member = await db.StoreMembers.SingleAsync(x => x.StoreId == first.Id);
        member.CanEditProducts = false; await db.SaveChangesAsync();
        using (var repeat = await Send(stack, stack.Bases[1], token, path, new { name = "Shop", slug = "my-shop" })) Assert.Equal(HttpStatusCode.OK, repeat.StatusCode);
        await stack.CheckBoth(tenant, first.Id, token, HttpStatusCode.Forbidden);
        db.Remove(member); await db.SaveChangesAsync();
        using (var revoked = await Send(stack, stack.Bases[0], token, path, new { name = "Shop", slug = "my-shop" })) Assert.Equal(HttpStatusCode.Forbidden, revoked.StatusCode);
        db.Add(new StoreMembership { Id = Guid.NewGuid(), Issuer = stack.Issuer, Subject = (await db.UserProfiles.SingleAsync(p => p.Id == member.UserProfileId)).Subject,
            TenantId = tenant, StoreId = first.Id, CanEditProducts = true }); await db.SaveChangesAsync();
        await stack.CheckBoth(tenant, first.Id, token, HttpStatusCode.Forbidden); // Legacy grants are inert.
        db.Add(new StoreMember { TenantId = otherTenant, StoreId = first.Id, UserProfileId = member.UserProfileId });
        var mismatch = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(mismatch.InnerException).SqlState); db.ChangeTracker.Clear();
        var otherSellerId = await db.Tenants.Where(t => t.Id == otherTenant).Select(t => t.SellerProfileId).SingleAsync();
        var otherProfile = await db.SellerProfiles.Where(s => s.Id == otherSellerId).Select(s => s.UserProfileId).SingleAsync();
        db.Add(new StoreMember { TenantId = tenant, StoreId = first.Id, UserProfileId = otherProfile, CanEditProducts = true }); await db.SaveChangesAsync();
        await stack.CheckBoth(tenant, first.Id, otherToken, HttpStatusCode.Forbidden); // A valid-profile FK cannot bypass tenant ownership.
        db.ChangeTracker.Clear();
        db.Add(new StoreMember { TenantId = tenant, StoreId = first.Id, UserProfileId = otherProfile });
        var duplicate = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(duplicate.InnerException).SqlState); db.ChangeTracker.Clear();
        db.Add(new StoreMember { TenantId = tenant, StoreId = first.Id, UserProfileId = Guid.NewGuid() });
        var orphan = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(orphan.InnerException).SqlState);
        db.ChangeTracker.Clear();
        db.Add(new Store(otherTenant, "Duplicate", "my-shop", DateTimeOffset.UtcNow));
        var duplicateSlug = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(duplicateSlug.InnerException).SqlState);
        db.ChangeTracker.Clear();
        db.Add(new Store(Guid.NewGuid(), "Orphan", "orphan-store", DateTimeOffset.UtcNow));
        var orphanStore = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(orphanStore.InnerException).SqlState);
        db.ChangeTracker.Clear();
        var slugCheck = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE \"Stores\" SET \"Slug\" = {"UPPERCASE"} WHERE \"Id\" = {first.Id}"));
        Assert.Equal(PostgresErrorCodes.CheckViolation, slugCheck.SqlState);
    }
    private static async Task<Guid> Onboard(LiveStack stack, string token)
    {
        using var profile = await Send(stack, stack.Bases[0], token, "/api/account/profile", post: true);
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        using var seller = await Send(stack, stack.Bases[0], token, "/api/seller/onboarding", new { businessName = "Store fixture" });
        Assert.Equal(HttpStatusCode.OK, seller.StatusCode); return (await seller.Content.ReadFromJsonAsync<SellerOnboardingView>())!.TenantId;
    }
    private static async Task<HttpResponseMessage> Send(LiveStack stack, string address, string token, string path, object? body = null, bool post = false)
    {
        using var request = new HttpRequestMessage(body != null || post ? HttpMethod.Post : HttpMethod.Get, address + path);
        if (token.Length > 0) request.Headers.Authorization = new("Bearer", token);
        if (body != null) request.Content = JsonContent.Create(body);
        return await stack.Http.SendAsync(request);
    }
}
