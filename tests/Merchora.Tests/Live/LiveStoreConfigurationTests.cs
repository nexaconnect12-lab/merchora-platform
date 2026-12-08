using System.Net;
using System.Net.Http.Json;
using Merchora.Application;
using Merchora.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Npgsql;
using Xunit;

namespace Merchora.Tests.Live;

internal static class LiveStoreConfigurationTests
{
    public static async Task ConfigurationConcurrencyAndIsolation(LiveStack stack)
    {
        var token = await stack.Token(username: "config-owner"); var other = await stack.Token(username: "config-other");
        var customer = await stack.Token("customer-pkce", "config-owner");
        await using var db = stack.NewDb();
        var member = await StoreTestData.Seed(db, new(stack.Issuer, new JsonWebToken(token).Subject));
        var second = await StoreTestData.Seed(db, new(stack.Issuer, new JsonWebToken(token).Subject));
        var foreign = await StoreTestData.Seed(db, new(stack.Issuer, new JsonWebToken(other).Subject));
        var path = $"/api/tenants/{member.TenantId}/stores/{member.StoreId}/configuration";
        foreach (var address in stack.Bases)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await Send(stack, address, "", path)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Send(stack, address, other, path)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Send(stack, address, other, path, Body(0, "forged"))).StatusCode);
            using var empty = await Send(stack, address, token, path); Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
            Assert.Equal(0, (await empty.Content.ReadFromJsonAsync<StoreConfigurationView>())!.Revision);
        }
        Assert.False(await db.StoreConfigurations.AnyAsync(c => c.StoreId == member.StoreId));
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(stack, stack.Bases[0], token, path, new { expectedRevision = 0, businessCountry = "SG", defaultCurrency = "SGD", preferredLanguage = "en", canEditProducts = true })).StatusCode);
        // Two first writes and then two revision-1 writes each have one winner and one conflict.
        StoreConfigurationView latest = null!;
        foreach (var revision in new[] { 0L, 1L })
        {
            var responses = await Task.WhenAll(Send(stack, stack.Bases[0], token, path, Body(revision, "first")), Send(stack, stack.Bases[1], customer, path, Body(revision, "second")));
            Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }, responses.Select(r => r.StatusCode).OrderBy(x => x).ToArray());
            latest = (await responses.Single(r => r.StatusCode == HttpStatusCode.OK).Content.ReadFromJsonAsync<StoreConfigurationView>())!;
            Assert.Equal(revision + 1, latest.Revision); Assert.Contains(latest.Description, new[] { "first", "second" });
            foreach (var response in responses) response.Dispose();
            foreach (var address in stack.Bases)
            {
                using var read = await Send(stack, address, customer, path); Assert.Equal(latest, await read.Content.ReadFromJsonAsync<StoreConfigurationView>());
            }
        }
        Assert.Single(await db.StoreConfigurations.Where(c => c.StoreId == member.StoreId).ToListAsync());
        Assert.False(await db.StoreConfigurations.AnyAsync(c => c.StoreId == second.StoreId || c.StoreId == foreign.StoreId));
        Assert.Equal(HttpStatusCode.NotFound, (await Send(stack, stack.Bases[1], token, $"/api/tenants/{foreign.TenantId}/stores/{member.StoreId}/configuration", Body(2, "wrong tenant"))).StatusCode);
        var tenantOwner = await db.TenantMembers.SingleAsync(x => x.TenantId == member.TenantId);
        db.Remove(tenantOwner); await db.SaveChangesAsync();
        try
        {
            Assert.Equal(HttpStatusCode.NotFound, (await Send(stack, stack.Bases[0], token, path)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Send(stack, stack.Bases[1], token, path, Body(2, "revoked tenant"))).StatusCode);
        }
        finally { db.Add(new TenantMember(member.TenantId, member.UserProfileId, DateTimeOffset.UtcNow)); await db.SaveChangesAsync(); }
        member.CanEditProducts = false; member.CanApproveProducts = false; await db.SaveChangesAsync();
        using (var clear = await Send(stack, stack.Bases[0], token, path, new { expectedRevision = 2, businessCountry = "SG", defaultCurrency = "USD", preferredLanguage = "ms" }))
        {
            Assert.Equal(HttpStatusCode.OK, clear.StatusCode); latest = (await clear.Content.ReadFromJsonAsync<StoreConfigurationView>())!;
            Assert.Equal(3, latest.Revision); Assert.Equal("", latest.Description); Assert.Equal("", latest.DeliveryPolicy);
        }
        Assert.False((await db.StoreMembers.AsNoTracking().SingleAsync(m => m.StoreId == member.StoreId)).CanEditProducts);
        Assert.Equal(StorePublicationStatus.Unpublished, (await db.Stores.SingleAsync(s => s.Id == member.StoreId)).PublicationStatus);
        db.Remove(member); await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await Send(stack, stack.Bases[0], token, path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(stack, stack.Bases[1], token, path, Body(3, "revoked store"))).StatusCode);
        Assert.Equal(3, (await db.StoreConfigurations.AsNoTracking().SingleAsync(c => c.StoreId == member.StoreId)).Revision);
        var invalidRevision = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE \"StoreConfigurations\" SET \"Revision\" = {0L} WHERE \"StoreId\" = {member.StoreId}"));
        Assert.Equal(PostgresErrorCodes.CheckViolation, invalidRevision.SqlState);
        var invalidCode = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE \"StoreConfigurations\" SET \"BusinessCountry\" = {"ZZ"} WHERE \"StoreId\" = {member.StoreId}"));
        Assert.Equal(PostgresErrorCodes.CheckViolation, invalidCode.SqlState);
        var mismatchedParent = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE \"StoreConfigurations\" SET \"TenantId\" = {foreign.TenantId} WHERE \"StoreId\" = {member.StoreId}"));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, mismatchedParent.SqlState);
    }
    private static object Body(long revision, string description) => new { expectedRevision = revision, description, businessCountry = "sg", defaultCurrency = "sgd", preferredLanguage = "EN", deliveryPolicy = "Delivery\r\nPolicy", returnPolicy = "Returns", cancellationPolicy = "Cancellations" };
    private static async Task<HttpResponseMessage> Send(LiveStack stack, string address, string token, string path, object? body = null)
    {
        using var request = new HttpRequestMessage(body == null ? HttpMethod.Get : HttpMethod.Put, address + path);
        if (token.Length > 0) request.Headers.Authorization = new("Bearer", token);
        if (body != null) request.Content = JsonContent.Create(body);
        return await stack.Http.SendAsync(request);
    }
}
