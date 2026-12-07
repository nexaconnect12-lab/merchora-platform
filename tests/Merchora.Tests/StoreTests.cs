using System.Net;
using System.Net.Http.Json;
using Merchora.Application;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Merchora.Tests;

public sealed class StoreTests
{
    [Theory]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData("-shop")]
    [InlineData("shop-")]
    [InlineData("shop--one")]
    [InlineData("shop/name")]
    [InlineData("shöp")]
    [InlineData("shop\nname")]
    public void InvalidSlugsAreRejected(string slug) => Assert.False(Store.TryNormalizeSlug(slug, out _));

    [Fact]
    public async Task CreationRollsBackAndRetriesNeverRestoreMembershipOrPermissions()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
        await using var db = new PlatformDbContext(new DbContextOptionsBuilder<PlatformDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var profiles = new UserProfiles(db, TimeProvider.System);
        var identity = new IdentityKey("issuer", "owner");
        var onboarding = new SellerOnboarding(db, profiles, TimeProvider.System);
        var stores = new Stores(db, profiles, onboarding, TimeProvider.System);
        Assert.Equal(StoreCreationError.AccessDenied, (await stores.CreateAsync(identity, Guid.NewGuid(), "Store", "my-store", default)).Error);
        await profiles.ProvisionAsync(identity, default);
        var tenant = (await onboarding.OnboardAsync(identity, "Business", default)).Value!.TenantId;
        await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER FailStoreMember BEFORE INSERT ON \"StoreMembers\" BEGIN SELECT RAISE(ABORT, 'fixture member failure'); END;");
        await Assert.ThrowsAsync<DbUpdateException>(() => stores.CreateAsync(identity, tenant, "Store", "my-store", default));
        db.ChangeTracker.Clear();
        Assert.Empty(await db.Stores.ToListAsync()); Assert.Empty(await db.StoreMembers.ToListAsync());
        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER FailStoreMember");
        var first = (await stores.CreateAsync(identity, tenant, " Store ", "MY-STORE", default)).Value!;
        Assert.Equal("Unpublished", first.PublicationStatus);
        Assert.Equal("my-store", first.Slug);
        Assert.Equal(first, (await stores.CreateAsync(identity, tenant, "Store", "my-store", default)).Value);
        Assert.Equal(StoreCreationError.Conflict, (await stores.CreateAsync(identity, tenant, "Changed", "my-store", default)).Error);
        var member = await db.StoreMembers.SingleAsync(); member.CanEditProducts = false; await db.SaveChangesAsync();
        Assert.Equal(first, (await stores.CreateAsync(identity, tenant, "Store", "my-store", default)).Value);
        Assert.False(await new StoreAuthorization(db).AllowsAsync(identity, tenant, first.Id, StorePermission.EditProducts, default));
        Assert.True(await new StoreAuthorization(db).AllowsAsync(identity, tenant, first.Id, StorePermission.ApproveProducts, default));
        db.Remove(member); await db.SaveChangesAsync();
        Assert.Equal(StoreCreationError.AccessDenied, (await stores.CreateAsync(identity, tenant, "Store", "my-store", default)).Error);
        Assert.Null(await stores.FindAsync(identity, tenant, first.Id, default));
        db.Add(new StoreMembership { Id = Guid.NewGuid(), Issuer = identity.Issuer, Subject = identity.Subject, TenantId = tenant, StoreId = first.Id, CanEditProducts = true });
        await db.SaveChangesAsync();
        Assert.False(await new StoreAuthorization(db).AllowsAsync(identity, tenant, first.Id, StorePermission.EditProducts, default));
    }

    [Fact]
    public async Task StoreApiRequiresOwnerAndRejectsPermissionOrPublicationInput()
    {
        await using var factory = new ApiFactory { SeedStore = true }; using var client = factory.CreateClient();
        var path = $"/api/tenants/{ApiFactory.Tenant}/stores";
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(path, new { name = "Shop", slug = "test-shop" })).StatusCode);
        client.DefaultRequestHeaders.Add("X-Test-Identity", "member");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, new { name = "Shop", slug = "test-shop", canApproveProducts = true, publicationStatus = "Published" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, new { name = "Shop", slug = new string('a', 64) })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(path, new { name = "Shop", slug = "test-shop" })).StatusCode);
        client.DefaultRequestHeaders.Remove("X-Test-Identity"); client.DefaultRequestHeaders.Add("X-Test-Identity", "stranger");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(path, new { name = "Shop", slug = "another-shop" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path + "/" + ApiFactory.Store)).StatusCode);
    }
}
