using System.Net;
using System.Net.Http.Json;
using Merchora.Application;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Npgsql;
using Xunit;

namespace Merchora.Tests.Live;

internal static class LiveSellerOnboardingTests
{
    public static async Task OnboardingIsAtomicScopedAndDoesNotRegrantRevokedOwnership(LiveStack stack)
    {
        var token = await stack.Token(username: "onboarding-owner");
        var customerToken = await stack.Token("customer-pkce", "onboarding-owner");
        var otherToken = await stack.Token(username: "onboarding-other");
        await using var db = stack.NewDb();
        var sellersBefore = await db.SellerProfiles.CountAsync();
        var tenantsBefore = await db.Tenants.CountAsync();
        var membersBefore = await db.TenantMembers.CountAsync();
        foreach (var address in stack.Bases)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await Send(stack, address, "", "/api/seller/onboarding", new { businessName = "Shop" })).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, (await Send(stack, address, token, "/api/seller/onboarding", new { businessName = "Shop" })).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Send(stack, address, token, "/api/seller/profile")).StatusCode);
        }
        using (var profile = await Send(stack, stack.Bases[0], token, "/api/account/profile", post: true)) Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        using (var profile = await Send(stack, stack.Bases[0], otherToken, "/api/account/profile", post: true)) Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        Assert.Equal(sellersBefore, await db.SellerProfiles.CountAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(stack, stack.Bases[0], token, "/api/seller/onboarding", new { businessName = "Shop", ownerId = Guid.NewGuid(), verificationStatus = "Verified" })).StatusCode);
        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(async i =>
        {
            using var response = await Send(stack, stack.Bases[i % 2], i % 2 == 0 ? token : customerToken, "/api/seller/onboarding", new { businessName = " Owner Shop " });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<SellerOnboardingView>())!;
        }));
        var first = responses[0];
        Assert.All(responses, result => Assert.Equal(first, result));
        Assert.Equal("PendingVerification", first.VerificationStatus);
        Assert.Equal("Owner Shop", first.BusinessName);
        Assert.Equal(sellersBefore + 1, await db.SellerProfiles.CountAsync());
        Assert.Equal(tenantsBefore + 1, await db.Tenants.CountAsync());
        Assert.Equal(membersBefore + 1, await db.TenantMembers.CountAsync());
        SellerOnboardingView otherSeller;
        using (var otherOnboarding = await Send(stack, stack.Bases[1], otherToken, "/api/seller/onboarding", new { businessName = "Other Shop" }))
        {
            Assert.Equal(HttpStatusCode.OK, otherOnboarding.StatusCode);
            otherSeller = (await otherOnboarding.Content.ReadFromJsonAsync<SellerOnboardingView>())!;
            Assert.NotEqual(first.TenantId, otherSeller.TenantId);
        }
        foreach (var address in stack.Bases)
        {
            using var read = await Send(stack, address, customerToken, $"/api/tenants/{first.TenantId}");
            Assert.Equal(HttpStatusCode.OK, read.StatusCode);
            using var wrong = await Send(stack, address, otherToken, $"/api/tenants/{first.TenantId}");
            Assert.Equal(HttpStatusCode.NotFound, wrong.StatusCode);
            using var crossTenant = await Send(stack, address, token, $"/api/tenants/{otherSeller.TenantId}");
            Assert.Equal(HttpStatusCode.NotFound, crossTenant.StatusCode);
            using var otherOwn = await Send(stack, address, otherToken, $"/api/tenants/{otherSeller.TenantId}");
            Assert.Equal(HttpStatusCode.OK, otherOwn.StatusCode);
            using var changed = await Send(stack, address, token, "/api/seller/onboarding", new { businessName = "Changed" });
            Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
        }
        await stack.CheckBoth(first.TenantId, Guid.NewGuid(), token, HttpStatusCode.Forbidden);
        var owner = await db.UserProfiles.SingleAsync(user => user.Issuer == stack.Issuer && user.Subject == new JsonWebToken(token).Subject);
        var other = await db.UserProfiles.SingleAsync(user => user.Issuer == stack.Issuer && user.Subject == new JsonWebToken(otherToken).Subject);
        var membership = await db.TenantMembers.SingleAsync(member => member.TenantId == first.TenantId);
        Assert.Equal(owner.Id, membership.UserProfileId);
        db.Remove(membership); await db.SaveChangesAsync();
        try
        {
            foreach (var address in stack.Bases)
            {
                using var revoked = await Send(stack, address, token, $"/api/tenants/{first.TenantId}");
                Assert.Equal(HttpStatusCode.NotFound, revoked.StatusCode);
                using var repeat = await Send(stack, address, token, "/api/seller/onboarding", new { businessName = "Owner Shop" });
                Assert.Equal(HttpStatusCode.Forbidden, repeat.StatusCode);
            }
            Assert.False(await db.TenantMembers.AnyAsync(member => member.TenantId == first.TenantId));
            // Even a corrupt owner row for a different user cannot override the seller/tenant ownership relationship.
            db.Add(new TenantMember(first.TenantId, other.Id, DateTimeOffset.UtcNow)); await db.SaveChangesAsync();
            using var forged = await Send(stack, stack.Bases[1], otherToken, $"/api/tenants/{first.TenantId}");
            Assert.Equal(HttpStatusCode.NotFound, forged.StatusCode);
            var corrupt = await db.TenantMembers.SingleAsync(member => member.TenantId == first.TenantId);
            db.Remove(corrupt); await db.SaveChangesAsync();
        }
        finally
        {
            db.ChangeTracker.Clear();
            var current = await db.TenantMembers.SingleOrDefaultAsync(member => member.TenantId == first.TenantId);
            if (current != null) db.Remove(current);
            db.Add(new TenantMember(first.TenantId, owner.Id, DateTimeOffset.UtcNow)); await db.SaveChangesAsync();
        }
        using var recovered = await Send(stack, stack.Bases[0], token, "/api/seller/onboarding", new { businessName = "Owner Shop" });
        Assert.Equal(first, await recovered.Content.ReadFromJsonAsync<SellerOnboardingView>());
        db.Add(new TenantMember(first.TenantId, other.Id, DateTimeOffset.UtcNow));
        var duplicateOwner = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(duplicateOwner.InnerException).SqlState);
        db.ChangeTracker.Clear();
        db.Add(new SellerProfile(owner.Id, DateTimeOffset.UtcNow));
        var duplicateSeller = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(duplicateSeller.InnerException).SqlState);
        db.ChangeTracker.Clear();
        db.Add(new Tenant(Guid.NewGuid(), "Orphan", DateTimeOffset.UtcNow));
        var invalidFk = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(invalidFk.InnerException).SqlState);
    }

    private static async Task<HttpResponseMessage> Send(LiveStack stack, string address, string token, string path, object? body = null, bool post = false)
    {
        using var request = new HttpRequestMessage(body != null || post ? HttpMethod.Post : HttpMethod.Get, address + path);
        if (token.Length > 0) request.Headers.Authorization = new("Bearer", token);
        request.Headers.Add("X-Owner-Id", Guid.NewGuid().ToString());
        if (body != null) request.Content = JsonContent.Create(body);
        return await stack.Http.SendAsync(request);
    }
}
