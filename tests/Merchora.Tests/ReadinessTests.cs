using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Merchora.Tests;

public sealed class ReadinessTests
{
    [Fact]
    public async Task ReachableDatabaseWithoutMigrationHistoryIsNotReadyButRemainsLive()
    {
        await using var factory = new ApiFactory { RecordMigrations = false };
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/health/ready")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
    }

    [Fact]
    public async Task ReadinessDetectsMissingColumnsAndReturnsOnlyGenericStatus()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"StoreMemberships\" DROP COLUMN \"CanApproveProducts\"");
        using var response = await client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal("not-ready", JsonDocument.Parse(body).RootElement.GetProperty("status").GetString());
        Assert.DoesNotContain("StoreMemberships", body);
        Assert.DoesNotContain("Exception", body);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
    }

    [Theory]
    [InlineData("http-error")]
    [InlineData("wrong-issuer")]
    [InlineData("external-keys")]
    [InlineData("empty-keys")]
    [InlineData("malformed")]
    [InlineData("transport-error")]
    [InlineData("timeout")]
    [InlineData("redirect")]
    [InlineData("null-keys")]
    public async Task IdentityFailuresDoNotLeakDetailsOrAffectLiveness(string failure)
    {
        using var handler = new HealthyIdentityHandler { Failure = failure };
        await using var factory = new ApiFactory { IdentityHandler = handler };
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/health/ready")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
        handler.Failure = "";
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready")).StatusCode);
        Assert.False(handler.ExternalRequestAttempted);
    }
}

public sealed class HealthyIdentityHandler : HttpMessageHandler
{
    public string Failure { get; set; } = "";
    public bool ExternalRequestAttempted { get; private set; }
    public static string PublicKeys { get; } = CreateKeys();
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.RequestUri!.Host != "localhost") { ExternalRequestAttempted = true; throw new HttpRequestException("Unexpected non-local request."); }
        if (Failure == "transport-error") throw new HttpRequestException("Simulated unavailable identity service.");
        if (Failure == "timeout") return Delayed(cancellationToken);
        if (Failure == "redirect") return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Found) { Headers = { Location = new Uri("http://example.invalid/metadata") } });
        if (Failure == "http-error") return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var isKeys = request.RequestUri.AbsolutePath.EndsWith("/certs", StringComparison.Ordinal);
        var body = isKeys ? (Failure == "empty-keys" ? "{\"keys\":[]}" : PublicKeys) : JsonSerializer.Serialize(new
        {
            issuer = Failure == "wrong-issuer" ? "http://localhost:8080/realms/other" : "http://localhost:8080/realms/merchora",
            jwks_uri = Failure == "external-keys" ? "http://example.invalid/private" : "http://localhost:8080/realms/merchora/protocol/openid-connect/certs"
        });
        if (Failure == "malformed") body = "not-json";
        if (isKeys && Failure == "null-keys") body = "{\"keys\":null}";
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
    }
    private static async Task<HttpResponseMessage> Delayed(CancellationToken ct)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, ct);
        throw new InvalidOperationException("An infinite test delay must have been cancelled.");
    }
    private static string CreateKeys()
    {
        using var rsa = RSA.Create(2048);
        var key = rsa.ExportParameters(false);
        return JsonSerializer.Serialize(new { keys = new[] { new { kty = "RSA", kid = "unit-public-key", use = "sig", alg = "RS256",
            n = Base64UrlEncoder.Encode(key.Modulus!), e = Base64UrlEncoder.Encode(key.Exponent!) } } });
    }
}
