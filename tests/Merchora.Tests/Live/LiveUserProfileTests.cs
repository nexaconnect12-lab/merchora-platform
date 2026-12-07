using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Merchora.Application;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Npgsql;
using Xunit;

namespace Merchora.Tests.Live;

internal static class LiveUserProfileTests
{
    public static async Task SharedAccountIsConcurrentSelfOnlyAndDoesNotGrantAccess(LiveStack stack)
    {
        var sellerToken = await stack.Token(username: "stranger");
        var customerToken = await stack.Token("customer-pkce", "stranger");
        var subject = new JsonWebToken(sellerToken).Subject;
        Assert.Equal(subject, new JsonWebToken(customerToken).Subject);
        await using var db = stack.NewDb();
        var membershipsBefore = await db.StoreMemberships.CountAsync();
        var profilesBefore = await db.UserProfiles.CountAsync();
        foreach (var address in stack.Bases)
        {
            using var anonymous = await Send(stack, address, HttpMethod.Post, null);
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
            using var absent = await Send(stack, address, HttpMethod.Get, sellerToken);
            Assert.Equal(HttpStatusCode.NotFound, absent.StatusCode);
            using var spoof = await Send(stack, address, HttpMethod.Post, sellerToken, body: "{\"subject\":\"victim\",\"issuer\":\"untrusted\",\"seller\":true}");
            Assert.Equal(HttpStatusCode.BadRequest, spoof.StatusCode);
        }
        Assert.Equal(profilesBefore, await db.UserProfiles.CountAsync());

        // Separate HTTP requests/scoped DbContexts race through direct API and YARP with two real app clients.
        var profiles = await Task.WhenAll(Enumerable.Range(0, 12).Select(async index =>
        {
            using var response = await Send(stack, stack.Bases[index % 2], HttpMethod.Post, index % 2 == 0 ? sellerToken : customerToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var json = JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();
            Assert.Equal(2, json.Count);
            Assert.True(json.ContainsKey("id") && json.ContainsKey("createdAt"));
            return (await response.Content.ReadFromJsonAsync<UserProfileView>())!;
        }));
        var profile = profiles[0];
        Assert.All(profiles, current => Assert.Equal(profile, current));
        Assert.Equal(profilesBefore + 1, await db.UserProfiles.CountAsync());
        Assert.Equal(profile.Id, (await db.UserProfiles.SingleAsync(item => item.Issuer == stack.Issuer && item.Subject == subject)).Id);

        foreach (var address in stack.Bases)
        {
            using var read = await Send(stack, address, HttpMethod.Get, customerToken, suffix: "?subject=member&issuer=other");
            Assert.Equal(HttpStatusCode.OK, read.StatusCode);
            Assert.Equal(profile, await read.Content.ReadFromJsonAsync<UserProfileView>());
        }
        var otherToken = await stack.Token(username: "member");
        using (var otherRead = await Send(stack, stack.Bases[0], HttpMethod.Get, otherToken))
            Assert.Equal(HttpStatusCode.NotFound, otherRead.StatusCode);
        using (var other = await Send(stack, stack.Bases[1], HttpMethod.Post, otherToken))
        {
            Assert.Equal(HttpStatusCode.OK, other.StatusCode);
            Assert.NotEqual(profile.Id, (await other.Content.ReadFromJsonAsync<UserProfileView>())!.Id);
        }

        try
        {
            await stack.AdminMutate(HttpMethod.Put, $"{stack.Realm}/users/{subject}", User("changed@integration.invalid"));
            var changedEmailToken = await stack.Token("customer-pkce", "stranger");
            Assert.Equal("changed@integration.invalid", new JsonWebToken(changedEmailToken).GetClaim("email").Value);
            using var repeat = await Send(stack, stack.Bases[1], HttpMethod.Post, changedEmailToken);
            Assert.Equal(HttpStatusCode.OK, repeat.StatusCode);
            Assert.Equal(profile, await repeat.Content.ReadFromJsonAsync<UserProfileView>());
        }
        finally { await stack.AdminMutate(HttpMethod.Put, $"{stack.Realm}/users/{subject}", User("stranger@integration.invalid")); }

        Assert.Equal(membershipsBefore, await db.StoreMemberships.CountAsync());
        await stack.CheckBoth(Guid.NewGuid(), Guid.NewGuid(), sellerToken, HttpStatusCode.Forbidden);
    }

    public static async Task DatabaseIdentityReferencesAreExactAndUnique(LiveStack stack)
    {
        await using var db = stack.NewDb();
        var profiles = new UserProfiles(db, TimeProvider.System);
        var first = await profiles.ProvisionAsync(new(stack.Issuer, "CaseSensitive"), default);
        var otherCase = await profiles.ProvisionAsync(new(stack.Issuer, "casesensitive"), default);
        var otherIssuer = await profiles.ProvisionAsync(new(stack.Issuer + "-other", "CaseSensitive"), default);
        Assert.NotEqual(first.Id, otherCase.Id);
        Assert.NotEqual(first.Id, otherIssuer.Id);
        Assert.Equal(first, await profiles.ProvisionAsync(new(stack.Issuer, "CaseSensitive"), default));
        db.Add(new Merchora.Domain.UserProfile(stack.Issuer, "CaseSensitive", DateTimeOffset.UtcNow));
        var duplicate = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(duplicate.InnerException).SqlState);
    }

    private static JsonObject User(string email) => new()
    {
        ["username"] = "stranger", ["email"] = email, ["emailVerified"] = true, ["firstName"] = "Integration", ["lastName"] = "Test"
    };
    private static async Task<HttpResponseMessage> Send(LiveStack stack, string address, HttpMethod method, string? token, string? body = null, string suffix = "")
    {
        using var request = new HttpRequestMessage(method, address + "/api/account/profile" + suffix);
        if (token != null) request.Headers.Authorization = new("Bearer", token);
        request.Headers.Add("X-Test-Identity", "member"); // The production API must ignore test/client identity headers.
        if (body != null) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        return await stack.Http.SendAsync(request);
    }
}
