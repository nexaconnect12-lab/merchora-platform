using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Merchora.Api;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Merchora.Tests;

public sealed class ReviewV2ApiFactory : WebApplicationFactory<Program>
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public Guid Scope { get; init; } = Guid.NewGuid();
    public string? Database { get; init; }
    public string? IssuerOverride { get; init; }
    public string? PublicIssuerOverride { get; init; }
    public byte[]? FixtureCa { get; init; }
    public IReviewV2Reads? ReadOverride { get; init; }
    public IReadOnlyDictionary<string, string> Extra { get; init; } = new Dictionary<string, string>();
    public string EnvironmentName { get; init; } = "VerificationTesting";
    public string Issuer => IssuerOverride ?? "https://localhost:12345/realms/merchora-review-admin-" + Id;
    public string PublicIssuer => PublicIssuerOverride ?? "https://localhost:12345/realms/merchora-review-public-" + Id;
    private readonly RSA rsa = RSA.Create(2048);
    private RsaSecurityKey Key => new(rsa) { KeyId = "generated-v2-test-key" };
    public string Token(Dictionary<string, object?>? changes = null)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var payload = new Dictionary<string, object?> { ["iss"] = Issuer, ["sub"] = "fixture-decider", ["aud"] = ReviewV2Settings.Profile.Audience,
            ["azp"] = ReviewV2Settings.Profile.Client, ["typ"] = "Bearer", ["acr"] = VerificationDecisionPolicy.RequiredAssurance, ["sid"] = "generated-private-session",
            ["auth_time"] = now - 1, ["iat"] = now, ["exp"] = now + 120, ["scope"] = "openid", ["resource_access"] = Roles("review.read", "review.decide") };
        if (changes is not null) foreach (var pair in changes) payload[pair.Key] = pair.Value;
        return Sign(JsonSerializer.Serialize(payload));
    }
    public static object Roles(params string[] roles) => new Dictionary<string, object> { [ReviewV2Settings.Profile.Audience] = new { roles } };
    public string Sign(string body) => new JsonWebTokenHandler().CreateToken(body, new SigningCredentials(Key, SecurityAlgorithms.RsaSha256));
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentName); builder.UseContentRoot(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../services/platform/Merchora.Api")));
        foreach (var (key, value) in new Dictionary<string, string> { ["ReviewV2:ReadEnabled"] = "true", ["ReviewV2:FixtureId"] = Id, ["ReviewV2:ScopeId"] = Scope.ToString(),
            ["ReviewV2:Authority"] = Issuer, ["Identity:Authority"] = PublicIssuer, ["ReviewV2:Client"] = ReviewV2Settings.Profile.Client,
            ["ConnectionStrings:ReviewV2Reads"] = Database ?? $"Host=127.0.0.1;Port=12346;Database=admin_disposable;Username=review_reader_{Id};Password={new string('a', 64)};Search Path=review_it_{Id}" }) builder.UseSetting(key, value);
        foreach (var (key, value) in Extra) builder.UseSetting(key, value);
        builder.ConfigureLogging(log => log.ClearProviders());
        builder.ConfigureServices(services =>
        {
            services.Configure<JwtBearerOptions>(ReviewV2Settings.Profile.Scheme, options =>
            {
                if (FixtureCa is null) { options.Authority = null; options.Configuration = new OpenIdConnectConfiguration { Issuer = Issuer }; options.Configuration.SigningKeys.Add(Key); }
                else options.BackchannelHttpHandler = new VerificationAdminDocuments(Issuer, new HttpClientHandler {
                    AllowAutoRedirect = false, ServerCertificateCustomValidationCallback = (request, certificate, _, errors) => {
                        if (request.RequestUri?.GetLeftPart(UriPartial.Authority) != new Uri(Issuer).GetLeftPart(UriPartial.Authority) || certificate is null ||
                            (errors & System.Net.Security.SslPolicyErrors.RemoteCertificateNameMismatch) != 0) return false;
                        using var chain = new X509Chain(); using var ca = X509CertificateLoader.LoadCertificate(FixtureCa);
                        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust; chain.ChainPolicy.CustomTrustStore.Add(ca);
                        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck; return chain.Build(certificate);
                    } });
            });
            if (Database is not null) return;
            foreach (var descriptor in services.Where(x => x.ServiceType == typeof(IHostedService) && x.ImplementationType == typeof(ReviewV2ReadBoundary)).ToArray()) services.Remove(descriptor);
            services.RemoveAll<IReviewV2Reads>();
            if (ReadOverride is null) services.AddSingleton<IReviewV2Reads, MissingReads>(); else services.AddSingleton(ReadOverride);
        });
    }
    private sealed class MissingReads : IReviewV2Reads
    {
        public Task<ReviewV2ReadResult> ReadAsync(ReviewV2Route route, ReviewV2CallerFacts caller, CancellationToken ct) =>
            Task.FromResult(new ReviewV2ReadResult(caller.Roles.Capabilities.HasFlag(ReviewCapability.Read) ? ReviewV2ReadError.Missing : ReviewV2ReadError.Denied));
    }
    protected override void Dispose(bool disposing) { base.Dispose(disposing); if (disposing) rsa.Dispose(); }
}

public sealed class ReviewV2ApiTests
{
    [Fact]
    public async Task DecisionOnlyProfileIsClosedBoundedAndDoesNotRegisterOtherWriters()
    {
        var id = Guid.NewGuid().ToString("N");
        await using var factory = new ReviewV2ApiFactory { Id = id, Extra = new Dictionary<string,string> {
            ["ReviewV2:DecisionEnabled"] = "true", ["ConnectionStrings:ReviewV2Decisions"] = $"Host=127.0.0.1;Port=12346;Database=admin_disposable;Username=review_decision_{id};Password={new string('c',64)};Search Path=review_it_{id}" } };
        using var client = factory.CreateClient(); var path = Resource.Replace("review-context", "decisions", StringComparison.Ordinal);
        await AssertError(await client.PostAsync(path, new StringContent("{}")), 401, "invalid_authentication");
        client.DefaultRequestHeaders.Authorization = new("Bearer", factory.Token());
        await AssertError(await client.PostAsync(path, new StringContent("{}")), 415, "unsupported_media");
        await AssertError(await client.PostAsync(path, new StringContent("{}",Encoding.UTF8,"application/json")), 400, "invalid_request");
        await AssertError(await client.PostAsync(path, new StringContent(new string('x',8193),Encoding.UTF8,"application/json")), 413, "request_too_large");
        await AssertError(await client.PostAsync(path+"?tenant=other",new StringContent("{}")), 400, "invalid_request");
        await AssertError(await client.PostAsync(path.Replace("decisions","completions",StringComparison.Ordinal),new StringContent("{}")), 404, "resource_unavailable");
        Assert.NotNull(factory.Services.GetService<ReviewV2DecisionCommands>()); Assert.Null(factory.Services.GetService<ReviewV2Completions>());
    }
    [Fact]
    public async Task CompletionOnlyProfileKeepsClosedBufferedWireAndAllOtherWritesDisabled()
    {
        var id = Guid.NewGuid().ToString("N");
        await using var factory = new ReviewV2ApiFactory { Id = id, Extra = new Dictionary<string, string> {
            ["ReviewV2:CompletionEnabled"] = "true", ["ConnectionStrings:ReviewV2Completion"] = $"Host=127.0.0.1;Port=12346;Database=admin_disposable;Username=review_completion_{id};Password={new string('b', 64)};Search Path=review_it_{id}" } };
        using var client = factory.CreateClient(); var path = Resource.Replace("review-context", "completions", StringComparison.Ordinal);
        await AssertError(await client.PostAsync(path, new StringContent("{}")), 401, "invalid_authentication");
        client.DefaultRequestHeaders.Authorization = new("Bearer", factory.Token());
        await AssertError(await client.PostAsync(path, new StringContent("{}")), 415, "unsupported_media");
        await AssertError(await client.PostAsync(path, new StringContent("{}", Encoding.UTF8, "application/json")), 400, "invalid_request");
        await AssertError(await client.PostAsync(path, new StringContent(new string('x', 8193), Encoding.UTF8, "application/json")), 413, "request_too_large");
        await AssertError(await client.PostAsync(path + "?scope=other", new StringContent("{}")), 400, "invalid_request");
        await AssertError(await client.PostAsync(path.Replace("completions", "decisions", StringComparison.Ordinal), new StringContent("{}")), 404, "resource_unavailable");
        Assert.NotNull(factory.Services.GetService<ReviewV2Completions>()); Assert.Null(factory.Services.GetService<PostgresReviewStore>());
    }
    private static string Resource => $"/api/admin/v2/seller-verifications/{Guid.NewGuid():D}/cases/{Guid.NewGuid():D}/review-context";
    private static async Task AssertError(HttpResponseMessage response, int status, string code)
    {
        Assert.Equal(status, (int)response.StatusCode); Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal("{\"error\":\"" + code + "\"}", await response.Content.ReadAsStringAsync());
    }
    [Fact]
    public async Task OnlyTheSeparateReadHostAndThreeRoutesAreRegistered()
    {
        await using var factory = new ReviewV2ApiFactory(); using var client = factory.CreateClient(); client.DefaultRequestHeaders.Authorization = new("Bearer", factory.Token());
        await AssertError(await client.GetAsync(Resource), 404, "resource_unavailable");
        foreach (var type in new[] { typeof(PostgresReviewStore), typeof(IVerificationCommands), typeof(IVerificationReads), typeof(IStores), typeof(ISellerOnboarding), typeof(IReviewAttestationResolver), typeof(IReviewInputSupplier) })
            Assert.Null(factory.Services.GetService(type));
        foreach (var path in new[] { "/api/account/profile", "/api/admin/seller-verifications", "/api/admin/v2/reviewer-enrollments/" + Guid.NewGuid() + "/transition-context" })
            await AssertError(await client.GetAsync(path), 404, "resource_unavailable");
        await AssertError(await client.PostAsync(Resource.Replace("review-context", "completions", StringComparison.Ordinal), new StringContent("{}")), 404, "resource_unavailable");
    }
    [Theory]
    [InlineData("azp", "fixture-admin-web")] [InlineData("azp", "fixture-review-security-web-v2")] [InlineData("azp", "fixture-review-enrollment-v2")]
    [InlineData("aud", "merchora-admin-api")] [InlineData("aud", "merchora-api")] [InlineData("iss", "https://identity.test/realms/public")]
    [InlineData("acr", "urn:merchora:admin:password")] [InlineData("typ", "ID")] [InlineData("sid", "")] [InlineData("scope", "profile")]
    [InlineData("gty", "password")] [InlineData("gty", "client_credentials")] [InlineData("sub", "service-account-fixture")]
    public async Task WrongPurposeIssuerAssuranceAndTokenKindsDeny(string claim, string value)
    {
        await using var factory = new ReviewV2ApiFactory(); using var client = factory.CreateClient(); client.DefaultRequestHeaders.Authorization = new("Bearer", factory.Token(new() { [claim] = value }));
        await AssertError(await client.GetAsync(Resource), 401, "invalid_authentication");
    }
    [Fact]
    public async Task AmbiguousUnknownRolesAudiencesTimesAndSignaturesDeny()
    {
        await using var factory = new ReviewV2ApiFactory(); using var client = factory.CreateClient(); var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var tokens = new[] { factory.Token(new() { ["resource_access"] = ReviewV2ApiFactory.Roles("review.read", "unknown") }),
            factory.Token(new() { ["resource_access"] = ReviewV2ApiFactory.Roles("review.read", "review.read") }), factory.Token(new() { ["resource_access"] = ReviewV2ApiFactory.Roles("review.enrollment.manage") }),
            factory.Token(new() { ["resource_access"] = new { wrong = new { roles = new[] { "review.read" } } } }),
            factory.Token(new() { ["aud"] = new[] { ReviewV2Settings.Profile.Audience, "other" } }), factory.Token(new() { ["auth_time"] = now - 400 }),
            factory.Token(new() { ["auth_time"] = now + 60 }), factory.Token(new() { ["exp"] = now + 400 }), factory.Token(new() { ["iat"] = now - 400, ["exp"] = now - 60 }) };
        foreach (var token in tokens) { client.DefaultRequestHeaders.Authorization = new("Bearer", token); await AssertError(await client.GetAsync(Resource), 401, "invalid_authentication"); }
        var raw = Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(factory.Token().Split('.')[1]));
        foreach (var body in new[] { raw.Replace("\"scope\":", "\"scope\":\"openid\",\"scope\":", StringComparison.Ordinal), raw.Replace("\"scope\"", "\"\\u0073cope\"", StringComparison.Ordinal) })
        { client.DefaultRequestHeaders.Authorization = new("Bearer", factory.Sign(body)); await AssertError(await client.GetAsync(Resource), 401, "invalid_authentication"); }
        using var other = new ReviewV2ApiFactory { Id = factory.Id }; client.DefaultRequestHeaders.Authorization = new("Bearer", other.Token());
        await AssertError(await client.GetAsync(Resource), 401, "invalid_authentication");
        client.DefaultRequestHeaders.Authorization = null; await AssertError(await client.GetAsync(Resource), 401, "invalid_authentication");
        client.DefaultRequestHeaders.Authorization = new("Bearer", factory.Token(new() { ["resource_access"] = ReviewV2ApiFactory.Roles("review.complete") }));
        await AssertError(await client.GetAsync(Resource), 403, "access_denied");
    }
    [Theory]
    [InlineData("ReviewV2:CompletionEnabled", "true")] [InlineData("ReviewV2:SecurityEnabled", "true")] [InlineData("ReviewV2:DecisionEnabled", "true")]
    [InlineData("VerificationAdministration:Enabled", "true")] [InlineData("VerificationCommands:Enabled", "true")] [InlineData("ReviewV2:Client", "fixture-admin-web")]
    [InlineData("ReviewV2:FixtureId", "invalid")] [InlineData("ReviewV2:ScopeId", "00000000-0000-0000-0000-000000000000")]
    [InlineData("ConnectionStrings:Platform", "forbidden-fallback")]
    public async Task UnsafeOrMixedProfilesFailStartup(string key, string value)
    {
        await using var factory = new ReviewV2ApiFactory { Extra = new Dictionary<string, string> { [key] = value } };
        Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
    }
    [Fact]
    public async Task NonisolatedEnvironmentFailsAndDefaultHostDoesNotExposeV2()
    {
        await using var forbidden = new ReviewV2ApiFactory { EnvironmentName = "Development" }; Assert.Throws<InvalidOperationException>(() => forbidden.CreateClient());
        await using var off = new AdminReadFactory { Enabled = false }; using var client = off.CreateClient(); Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Resource)).StatusCode);
    }
    [Fact]
    public async Task RawAliasesQueriesGetBodiesAndCrossRouteRateLimitsAreBounded()
    {
        await using var factory = new ReviewV2ApiFactory(); using var client = factory.CreateClient(); client.DefaultRequestHeaders.Authorization = new("Bearer", factory.Token()); var path = Resource;
        foreach (var target in new[] { path + "?limit=1", path + "/", path.Replace("/cases/", "//cases/", StringComparison.Ordinal) }) await AssertError(await client.GetAsync(target), 400, "invalid_request");
        using var body = new HttpRequestMessage(HttpMethod.Get, path) { Content = new StringContent("private-marker") }; await AssertError(await client.SendAsync(body), 400, "invalid_request");
        for (var index = 0; index < 60; index++) await AssertError(await client.GetAsync(index % 2 == 0 ? path : path.Replace("review-context", "operations/" + Guid.NewGuid(), StringComparison.Ordinal)), 404, "resource_unavailable");
        await AssertError(await client.GetAsync(path), 429, "rate_limited");
    }
    [Fact]
    public async Task SuppliedRawTargetCannotHideEscapingOrAnAlternateRequestTarget()
    {
        await using var factory = new ReviewV2ApiFactory(); using var client = factory.CreateClient(); var path = Resource;
        foreach (var raw in new[] { path.Replace("review-context", "%72eview-context", StringComparison.Ordinal), "https://localhost" + path, path + "?" })
        {
            var response = await factory.Server.SendAsync(http => {
                http.Request.Method = "GET"; http.Request.Path = path; http.Features.Get<IHttpRequestFeature>()!.RawTarget = raw;
                http.Request.Headers.Authorization = "Bearer " + factory.Token();
            });
            Assert.Equal(400, response.Response.StatusCode); Assert.Equal("no-store", response.Response.Headers.CacheControl);
        }
    }
    private sealed class CorruptReads : IReviewV2Reads
    {
        public Task<ReviewV2ReadResult> ReadAsync(ReviewV2Route route, ReviewV2CallerFacts caller, CancellationToken ct) => Task.FromResult(new ReviewV2ReadResult(null,
            new(route.SellerId, route.CaseId, null, SellerVerificationStatus.PendingVerification, null,
                new(route.SellerId, route.CaseId, Guid.NewGuid(), 0, 0, Guid.NewGuid(), 1, 1, new('a', 64), new('b', 64)),
                [new("private-marker" + new string('x', 20000), Guid.NewGuid())], [])));
    }
    [Fact]
    public async Task MalformedOversizedProjectionNeverReachesTheResponse()
    {
        await using var factory = new ReviewV2ApiFactory { ReadOverride = new CorruptReads() }; using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", factory.Token()); await AssertError(await client.GetAsync(Resource), 503, "operation_unavailable");
    }
}
