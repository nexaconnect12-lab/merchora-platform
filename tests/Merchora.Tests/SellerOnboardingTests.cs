using System.Net;
using System.Net.Http.Json;
using System.Text;
using Merchora.Application;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Merchora.Tests;

public sealed class SellerOnboardingTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Shop\nName")]
    public void InvalidBusinessNamesCannotCreateTenants(string name)
        => Assert.Throws<ArgumentException>(() => new Tenant(Guid.NewGuid(), name, DateTimeOffset.UtcNow));

    [Fact]
    public void NewSellerIsPendingAndOwnerAndNameAreServerControlled()
    {
        var seller = new SellerProfile(Guid.NewGuid(), DateTimeOffset.Now);
        Assert.Equal(SellerVerificationStatus.PendingVerification, seller.VerificationStatus);
        var tenant = new Tenant(seller.Id, "  My Shop  ", DateTimeOffset.Now);
        Assert.Equal("My Shop", tenant.BusinessName);
        Assert.Equal(TenantRole.Owner, new TenantMember(tenant.Id, seller.UserProfileId, DateTimeOffset.Now).Role);
        Assert.Throws<ArgumentException>(() => new Tenant(seller.Id, new string('x', 161), DateTimeOffset.UtcNow));
        Assert.Throws<ArgumentException>(() => new SellerProfile(Guid.Empty, DateTimeOffset.UtcNow));
        Assert.Throws<ArgumentException>(() => new TenantMember(Guid.Empty, seller.UserProfileId, DateTimeOffset.UtcNow));
    }

    [Fact]
    public async Task FailedOwnerInsertRollsBackTheEntireOnboardingAndRetryCanSucceed()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new PlatformDbContext(new DbContextOptionsBuilder<PlatformDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var profiles = new UserProfiles(db, TimeProvider.System);
        var identity = new IdentityKey("issuer", "subject");
        await profiles.ProvisionAsync(identity, default);
        var onboarding = new SellerOnboarding(db, profiles, TimeProvider.System);
        await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER FailOwnerForTest BEFORE INSERT ON \"TenantMembers\" BEGIN SELECT RAISE(ABORT, 'fixture owner failure'); END;");
        await Assert.ThrowsAsync<DbUpdateException>(() => onboarding.OnboardAsync(identity, "Shop", default));
        db.ChangeTracker.Clear();
        Assert.Equal(0, await db.SellerProfiles.CountAsync());
        Assert.Equal(0, await db.Tenants.CountAsync());
        Assert.Equal(0, await db.TenantMembers.CountAsync());
        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER FailOwnerForTest");
        var first = await onboarding.OnboardAsync(identity, "Shop", default);
        Assert.Null(first.Error);
        Assert.Equal(first.Value, (await onboarding.OnboardAsync(identity, " Shop ", default)).Value);
        Assert.Equal(OnboardingError.BusinessNameConflict, (await onboarding.OnboardAsync(identity, "Changed", default)).Error);
        Assert.Equal(1, await db.SellerProfiles.CountAsync());
        Assert.Equal(1, await db.Tenants.CountAsync());
        Assert.Equal(1, await db.TenantMembers.CountAsync());
        Assert.Equal(0, await db.StoreMemberships.CountAsync());
    }

    [Fact]
    public async Task OnboardingIsExplicitRequiresProfileAndRefusesOwnerOrStatusInput()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/seller/onboarding", new { businessName = "Shop" })).StatusCode);
        client.DefaultRequestHeaders.Add("X-Test-Identity", "new-seller");
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/seller/profile")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/seller/onboarding", new { businessName = "Shop" })).StatusCode);
        using var profile = await client.PostAsync("/api/account/profile", null);
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/seller/profile")).StatusCode);
        using var spoof = await client.PostAsync("/api/seller/onboarding", new StringContent("{\"businessName\":\"Shop\",\"userProfileId\":\"victim\",\"verificationStatus\":\"Verified\"}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, spoof.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/seller/onboarding", new { businessName = "" })).StatusCode);
        using var first = await client.PostAsJsonAsync("/api/seller/onboarding", new { businessName = "Shop" });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var seller = (await first.Content.ReadFromJsonAsync<SellerOnboardingView>())!;
        Assert.Equal("PendingVerification", seller.VerificationStatus);
        Assert.Equal(seller, await client.GetFromJsonAsync<SellerOnboardingView>("/api/seller/profile"));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/tenants/{seller.TenantId}")).StatusCode);
        client.DefaultRequestHeaders.Remove("X-Test-Identity");
        client.DefaultRequestHeaders.Add("X-Test-Identity", "stranger");
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/tenants/{seller.TenantId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/seller/profile")).StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.Equal(1, await db.UserProfiles.CountAsync());
        Assert.Equal(1, await db.TenantMembers.CountAsync());
    }
}
