using System.Net;
using System.Net.Http.Json;
using Merchora.Application;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Merchora.Tests;

public sealed class StoreConfigurationTests
{
    [Theory]
    [InlineData("ZZ", "SGD", "en")]
    [InlineData("SG", "XXX", "en")]
    [InlineData("SG", "SGD", "xx")]
    [InlineData(null, "SGD", "en")]
    [InlineData("SG", null, "en")]
    [InlineData("SG", "SGD", null)]
    public void UnsupportedOrMissingCodesFail(string? country, string? currency, string? language)
        => Assert.False(StoreConfigurationInput.TryCreate(null, country, currency, language, null, null, null, out _));

    [Fact]
    public void TextIsBoundedNormalizedAndRemainsPlainText()
    {
        Assert.True(StoreConfigurationInput.TryCreate("  First\r\nSecond  ", "sg", "sgd", "EN", "<b>plain text</b>", null, null, out var input));
        Assert.Equal("First\nSecond", input.Description); Assert.Equal("SG", input.BusinessCountry);
        Assert.Equal("SGD", input.DefaultCurrency); Assert.Equal("en", input.PreferredLanguage);
        Assert.Equal("<b>plain text</b>", input.DeliveryPolicy); Assert.Equal("", input.ReturnPolicy);
        Assert.False(StoreConfigurationInput.TryCreate(new string('x', 2001), "SG", "SGD", "en", null, null, null, out _));
        Assert.False(StoreConfigurationInput.TryCreate(null, "SG", "SGD", "en", new string('x', 4001), null, null, out _));
        Assert.False(StoreConfigurationInput.TryCreate("private\0text", "SG", "SGD", "en", null, null, null, out _));
        Assert.True(StoreConfigurationInput.TryCreate(new string('x', 2000), "SG", "USD", "ms", new string('x', 4000), null, null, out _));
    }

    [Fact]
    public async Task ConfigurationIsPrivateVersionedAndCannotChangePermissionsOrPublication()
    {
        await using var factory = new ApiFactory { SeedStore = true }; using var client = factory.CreateClient();
        var path = $"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/configuration";
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PutAsJsonAsync(path, Body(0))).StatusCode);
        client.DefaultRequestHeaders.Add("X-Test-Identity", "member");
        var empty = (await client.GetFromJsonAsync<StoreConfigurationView>(path))!;
        Assert.Equal(0, empty.Revision); Assert.Null(empty.UpdatedAt);
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.Empty(await db.StoreConfigurations.ToListAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(path, new { businessCountry = "SG", defaultCurrency = "SGD", preferredLanguage = "en" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(path, new { expectedRevision = 0, businessCountry = "SG", defaultCurrency = "SGD", preferredLanguage = "en", publicationStatus = "Published" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(path, Body(-1))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(path, Body(long.MaxValue))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync(path, Body(1))).StatusCode); // No upsert for a missing version.
        Assert.Empty(await db.StoreConfigurations.ToListAsync());
        using var firstResponse = await client.PutAsJsonAsync(path, Body(0)); Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        var first = (await firstResponse.Content.ReadFromJsonAsync<StoreConfigurationView>())!;
        Assert.Equal(1, first.Revision); Assert.NotNull(first.UpdatedAt);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync(path, Body(0))).StatusCode);
        Assert.Equal(first, await client.GetFromJsonAsync<StoreConfigurationView>(path));
        var grant = await db.StoreMembers.SingleAsync(); grant.CanEditProducts = false; grant.CanApproveProducts = false; await db.SaveChangesAsync();
        using var update = await client.PutAsJsonAsync(path, Body(1)); Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal(2, (await update.Content.ReadFromJsonAsync<StoreConfigurationView>())!.Revision);
        Assert.False((await db.StoreMembers.AsNoTracking().SingleAsync()).CanEditProducts);
        Assert.Equal(StorePublicationStatus.Unpublished, (await db.Stores.SingleAsync()).PublicationStatus);
        client.DefaultRequestHeaders.Remove("X-Test-Identity"); client.DefaultRequestHeaders.Add("X-Test-Identity", "stranger");
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync(path, Body(2))).StatusCode);
        client.DefaultRequestHeaders.Remove("X-Test-Identity"); client.DefaultRequestHeaders.Add("X-Test-Identity", "member");
        db.Remove(grant); await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync(path, Body(2))).StatusCode);
        Assert.Equal(2, (await db.StoreConfigurations.AsNoTracking().SingleAsync()).Revision);
    }
    private static object Body(long revision) => new { expectedRevision = revision, description = "Private description", businessCountry = "SG", defaultCurrency = "SGD", preferredLanguage = "en", deliveryPolicy = "Delivery", returnPolicy = "Returns", cancellationPolicy = "Cancellations" };
}
