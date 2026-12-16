using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Merchora.Api;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Merchora.Tests;

public sealed class AdminReadFactory : WebApplicationFactory<Program>
{
    public string AdminIssuer { get; init; } = "https://identity.test/realms/admin";
    public string PublicIssuer { get; init; } = "https://identity.test/realms/public";
    public string ClientId { get; init; } = "fixture-admin-web";
    public string Subject { get; init; } = "reviewer";
    public byte[]? FixtureCa { get; init; }
    public bool Enabled { get; init; } = true;
    public Action<string>? Trace { get; init; }
    // Supplied only by the disposable full-stack runner. Runtime and fixture owner are distinct.
    public string? RuntimeDatabase { get; init; }
    public string? OwnerDatabase { get; init; }
    public IReadOnlyDictionary<string, string> ExtraSettings { get; init; } = new Dictionary<string, string>();
    public List<Guid> Visible { get; } = [];
    public List<Guid> Hidden { get; } = [];
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly RSA rsa = RSA.Create(2048);
    public RsaSecurityKey Key => new(rsa) { KeyId = "synthetic-unit-key" };
    public string Token(Dictionary<string, object?>? changes = null)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var payload = new Dictionary<string, object?> { ["iss"] = AdminIssuer, ["sub"] = Subject, ["aud"] = VerificationAdminSettings.Audience,
            ["azp"] = ClientId, ["typ"] = "Bearer", ["acr"] = "urn:merchora:admin:mfa", ["auth_time"] = now - 1,
            ["iat"] = now, ["exp"] = now + 120, ["sid"] = "synthetic-session", ["scope"] = "openid",
            ["resource_access"] = new { merchora = new { roles = new[] { "ignored" } } } };
        payload["resource_access"] = new Dictionary<string, object> { [VerificationAdminSettings.Audience] = new { roles = new[] { "verification.read" } } };
        if (changes is not null) foreach (var pair in changes) payload[pair.Key] = pair.Value;
        return Sign(JsonSerializer.Serialize(payload));
    }
    public string Sign(string raw) => new JsonWebTokenHandler().CreateToken(raw, new SigningCredentials(Key, SecurityAlgorithms.RsaSha256));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        if (RuntimeDatabase is null) connection.Open(); builder.UseEnvironment("VerificationTesting");
        builder.UseContentRoot(System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../../services/platform/Merchora.Api")));
        builder.UseSetting("Identity:Authority", PublicIssuer); builder.UseSetting("ConnectionStrings:Platform", RuntimeDatabase ?? "unused-in-tests");
        builder.UseSetting("VerificationAdministration:Enabled", Enabled.ToString());
        builder.UseSetting("VerificationAdministration:Authority", AdminIssuer); builder.UseSetting("VerificationAdministration:Client", ClientId);
        foreach (var pair in ExtraSettings) builder.UseSetting(pair.Key, pair.Value);
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<PlatformDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<PlatformDbContext>>();
            services.AddDbContext<PlatformDbContext>(options =>
            {
                if (RuntimeDatabase is null) options.UseSqlite(connection);
                else options.UseNpgsql(RuntimeDatabase);
            });
            foreach (var scheme in new[] { JwtBearerDefaults.AuthenticationScheme, VerificationAdminSettings.Scheme })
                services.Configure<JwtBearerOptions>(scheme, options =>
                {
                    if (FixtureCa is null)
                    {
                        options.Authority = null; options.Configuration = new OpenIdConnectConfiguration { Issuer = scheme == VerificationAdminSettings.Scheme ? AdminIssuer : PublicIssuer };
                        options.Configuration.SigningKeys.Add(Key);
                    }
                    else options.BackchannelHttpHandler = new HttpClientHandler
                    {
                        AllowAutoRedirect = false,
                        ServerCertificateCustomValidationCallback = (request, certificate, _, errors) =>
                        {
                            if (request.RequestUri?.Host != "localhost" || certificate is null || (errors & System.Net.Security.SslPolicyErrors.RemoteCertificateNameMismatch) != 0) return false;
                            using var chain = new X509Chain(); using var ca = X509CertificateLoader.LoadCertificate(FixtureCa);
                            chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust; chain.ChainPolicy.CustomTrustStore.Add(ca);
                            chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
                            var valid = chain.Build(certificate); if (!valid) Trace?.Invoke("certificate-denied"); return valid;
                        }
                    };
                    if (FixtureCa is not null && scheme == VerificationAdminSettings.Scheme)
                        options.BackchannelHttpHandler = new VerificationAdminDocuments(AdminIssuer, options.BackchannelHttpHandler!);
                    if (scheme == VerificationAdminSettings.Scheme && Trace is not null)
                    {
                        var validated = options.Events.OnTokenValidated;
                        options.Events.OnTokenValidated = async context => { await validated(context); Trace(context.Result?.Failure is null ? "claims-accepted" : "claims-denied"); };
                        options.Events.OnAuthenticationFailed = context => { Trace(context.Exception is SecurityTokenExpiredException ? "token-expired" : "token-validation"); return Task.CompletedTask; };
                    }
                });
        });
    }
    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);
        using var scope = host.Services.CreateScope();
        using var db = OwnerDatabase is null ? scope.ServiceProvider.GetRequiredService<PlatformDbContext>() :
            new PlatformDbContext(new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql(OwnerDatabase).Options);
        if (OwnerDatabase is null) db.Database.EnsureCreated(); else db.Database.Migrate();
        var linked = new List<Guid>(); Guid related = default;
        for (var i = 0; i < 7; i++)
        {
            var owner = new UserProfile(PublicIssuer, "fixture-owner-" + i, DateTimeOffset.UtcNow);
            var seller = new SellerProfile(owner.Id, DateTimeOffset.UtcNow); var tenant = new Tenant(seller.Id, "Fixture business " + i, DateTimeOffset.UtcNow);
            var submitter = i == 4 ? new UserProfile(PublicIssuer, "fixture-submitter", DateTimeOffset.UtcNow) : owner;
            db.Add(owner); if (submitter != owner) db.Add(submitter);
            db.AddRange(seller, tenant, new TenantMember(tenant.Id, owner.Id, DateTimeOffset.UtcNow),
                new SellerVerificationCase { Id = Guid.NewGuid(), SellerId = seller.Id, SubmitterProfileId = submitter.Id, Eligible = i != 6 });
            if (i < 3) Visible.Add(seller.Id); else Hidden.Add(seller.Id);
            if (i == 3) linked.Add(owner.Id); if (i == 4) linked.Add(submitter.Id); if (i == 5) related = seller.Id;
            if (i == 0)
            {
                var store = new Store(tenant.Id, "Private fixture", "private-fixture", DateTimeOffset.UtcNow);
                db.Add(store); db.Add(new StoreConfiguration { TenantId = tenant.Id, StoreId = store.Id, Description = "private-admin-marker", BusinessCountry = "SG",
                    DefaultCurrency = "SGD", PreferredLanguage = "en", DeliveryPolicy = "private-admin-policy", Revision = 1, UpdatedAt = DateTimeOffset.UtcNow });
            }
        }
        db.AddRange(new VerificationReviewerGrant { Issuer = AdminIssuer, Subject = Subject, Active = true, Revision = 1, Permissions = 1 },
            new VerificationReviewerConflict { Issuer = AdminIssuer, Subject = Subject, ReviewedByIssuer = AdminIssuer, ReviewedBySubject = "independent-peer",
                Active = true, CoverageReviewed = true, Revision = 1, ReviewedAt = DateTimeOffset.UtcNow, PublicProfileIds = linked.ToArray(), RelatedSellerIds = [related] });
        db.SaveChanges(); return host;
    }
    public async Task Change(Func<PlatformDbContext, Task> change)
    {
        using var scope = Services.CreateScope();
        await using var db = OwnerDatabase is null ? scope.ServiceProvider.GetRequiredService<PlatformDbContext>() :
            new PlatformDbContext(new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql(OwnerDatabase).Options);
        await change(db);
    }
    public override async ValueTask DisposeAsync() { await base.DisposeAsync(); await connection.DisposeAsync(); rsa.Dispose(); }
}

public sealed class AdminReadTests
{
    public const string Path = "/api/admin/seller-verifications";
    [Fact]
    public async Task IdentityBackchannelRejectsForeignDocumentsBeforeNetworkIo()
    {
        using var http = new HttpClient(new VerificationAdminDocuments("https://identity.test/realms/admin", new RejectNetwork()));
        foreach (var url in new[] { "https://identity.test/realms/public/protocol/openid-connect/certs", "http://identity.test/realms/admin/.well-known/openid-configuration",
            "https://unrelated.test/keys", "https://identity.test/realms/admin/protocol/openid-connect/certs?extra=1" })
            await Assert.ThrowsAsync<HttpRequestException>(() => http.GetAsync(url));
    }
    private sealed class RejectNetwork : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new InvalidOperationException("Unexpected network I/O.");
    }
    [Fact]
    public void IsolatedActivationRequiresDistinctExactHttpsIssuersAndReviewedEnvironment()
    {
        var environment = new Microsoft.Extensions.Hosting.Internal.HostingEnvironment { EnvironmentName = "Development" };
        var values = new Dictionary<string, string?> { ["VerificationAdministration:Enabled"] = "true", ["VerificationAdministration:Authority"] = "https://identity.test/realms/admin",
            ["Identity:Authority"] = "https://identity.test/realms/public", ["VerificationAdministration:Client"] = "fixture-admin-web" };
        var configuration = new Microsoft.Extensions.Configuration.ConfigurationBuilder().AddInMemoryCollection(values).Build();
        Assert.Throws<InvalidOperationException>(() => VerificationAdminSettings.Read(configuration, environment));
        environment.EnvironmentName = "VerificationTesting";
        Assert.NotNull(VerificationAdminSettings.Read(configuration, environment));
        configuration["VerificationAdministration:Authority"] = "https://IDENTITY.test:443/realms/public";
        Assert.Throws<ArgumentException>(() => VerificationAdminSettings.Read(configuration, environment));
    }

    [Theory]
    [InlineData("missing-grant")]
    [InlineData("wrong-grant-issuer")]
    [InlineData("self-reviewed")]
    [InlineData("withdrawn")]
    public async Task MissingOrUntrustedDatabaseCoverageCannotRead(string mode)
    {
        await using var factory = new AdminReadFactory(); using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Path)).StatusCode);
        client.DefaultRequestHeaders.Authorization = new("Bearer", factory.Token());
        await factory.Change(async db =>
        {
            if (mode == "missing-grant") await db.Set<VerificationReviewerGrant>().ExecuteDeleteAsync();
            else if (mode == "wrong-grant-issuer") await db.Set<VerificationReviewerGrant>().ExecuteUpdateAsync(x => x.SetProperty(g => g.Issuer, factory.PublicIssuer));
            else if (mode == "self-reviewed") await db.Set<VerificationReviewerConflict>().ExecuteUpdateAsync(x => x.SetProperty(g => g.ReviewedBySubject, factory.Subject));
            else await db.Set<VerificationReviewerConflict>().ExecuteUpdateAsync(x => x.SetProperty(g => g.Active, false));
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Path)).StatusCode);
    }
    [Fact]
    public async Task DisabledByDefaultAndCommandsAreAbsent()
    {
        await using var off = new AdminReadFactory { Enabled = false }; using var client = off.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Path)).StatusCode);
        await using var on = new AdminReadFactory(); using var enabled = on.CreateClient(); enabled.DefaultRequestHeaders.Authorization = new("Bearer", on.Token());
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await enabled.PostAsync(Path, null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await enabled.PostAsync(Path + "/" + on.Visible[0] + "/decisions", null)).StatusCode);
    }

    [Fact]
    public async Task ReadOnlyPrivacyPaginationConflictsAndCursorBinding()
    {
        await using var factory = new AdminReadFactory(); await AdminReadScenarios.Reads(factory, factory.Token(), null, null);
    }

    [Theory]
    [InlineData("iss", "https://identity.test/realms/public")]
    [InlineData("aud", "merchora-api")]
    [InlineData("azp", "other-client")]
    [InlineData("acr", "1")]
    [InlineData("typ", "ID")]
    [InlineData("sid", "")]
    [InlineData("scope", "profile")]
    [InlineData("auth_time", "string-time")]
    public async Task SignedInvalidAuthenticationIsDenied(string claim, string value)
    {
        await using var factory = new AdminReadFactory(); using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", factory.Token(new() { [claim] = value }));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Path)).StatusCode);
    }

    [Fact]
    public async Task SignatureTimeDuplicateAndRoleBoundariesFailClosed()
    {
        await using var factory = new AdminReadFactory(); using var client = factory.CreateClient();
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var tokens = new List<string> { factory.Token(new() { ["auth_time"] = now - 400 }), factory.Token(new() { ["auth_time"] = now + 60 }),
            factory.Token(new() { ["iat"] = now - 500, ["exp"] = now - 60 }), factory.Token(new() { ["exp"] = now + 400 }),
            factory.Token(new() { ["resource_access"] = new { other = new { roles = new[] { "verification.read" } } } }),
            factory.Token(new() { ["resource_access"] = new Dictionary<string, object> { [VerificationAdminSettings.Audience] = new { roles = new[] { "verification.decide" } } } }) };
        var raw = System.Text.Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(factory.Token().Split('.')[1]));
        tokens.Add(factory.Sign(raw[..^1] + ",\"a\\u0063r\":\"urn:merchora:admin:mfa\"}"));
        tokens.Add(factory.Token()[..^4] + "aaaa");
        foreach (var token in tokens) { client.DefaultRequestHeaders.Authorization = new("Bearer", token); Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Path)).StatusCode); }
    }

    [Fact]
    public async Task CurrentGrantsDeclarationsAndRevisionsAreCheckedEveryRequest()
    {
        await using var factory = new AdminReadFactory(); using var client = factory.CreateClient(); client.DefaultRequestHeaders.Authorization = new("Bearer", factory.Token());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Path)).StatusCode);
        await factory.Change(db => db.Set<VerificationReviewerGrant>().ExecuteUpdateAsync(x => x.SetProperty(g => g.Active, false)));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Path)).StatusCode);
        await factory.Change(db => db.Set<VerificationReviewerGrant>().ExecuteUpdateAsync(x => x.SetProperty(g => g.Active, true)));
        await factory.Change(db => db.Set<VerificationReviewerConflict>().ExecuteUpdateAsync(x => x.SetProperty(g => g.CoverageReviewed, false)));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Path)).StatusCode);
        await factory.Change(db => db.Set<VerificationReviewerConflict>().ExecuteDeleteAsync());
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Path)).StatusCode);
    }
}

public static class AdminReadScenarios
{
    public static async Task Reads(AdminReadFactory factory, string token, string? idToken, string? publicToken, Action<string>? progress = null)
    {
        progress?.Invoke("queue");
        using var client = factory.CreateClient(); client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var seen = new HashSet<Guid>(); string? cursor = null, originalCursor = null;
        do
        {
            var response = await client.GetAsync(AdminReadTests.Path + "?pageSize=1" + (cursor is null ? "" : "&after=" + cursor));
            if (response.StatusCode != HttpStatusCode.OK) progress?.Invoke("status-" + (int)response.StatusCode);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.True(response.Headers.CacheControl?.NoStore);
            var text = await response.Content.ReadAsStringAsync(); Assert.DoesNotContain("private-admin", text); Assert.DoesNotContain(factory.Subject, text);
            using var body = JsonDocument.Parse(text); var item = Assert.Single(body.RootElement.GetProperty("items").EnumerateArray());
            Assert.Equal(new[] { "businessName", "caseId", "createdAt", "revision", "sellerId", "status" }, item.EnumerateObject().Select(x => x.Name).Order().ToArray());
            Assert.True(seen.Add(item.GetProperty("sellerId").GetGuid()));
            cursor = body.RootElement.GetProperty("nextCursor").GetString(); originalCursor ??= cursor;
        } while (cursor is not null && seen.Count < 10);
        Assert.Equal(factory.Visible.Order(), seen.Order());
        progress?.Invoke("details-and-validation");
        foreach (var hidden in factory.Hidden.Append(Guid.NewGuid())) Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(AdminReadTests.Path + "/" + hidden)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(AdminReadTests.Path + "/" + factory.Visible[0])).StatusCode);
        foreach (var query in new[] { "?pageSize=0", "?pageSize=51", "?pageSize=1&pageSize=2", "?issuer=spoof", "?after=invalid" })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(AdminReadTests.Path + query)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(AdminReadTests.Path + "?after=" + originalCursor + "bad")).StatusCode);
        using (var forged = new HttpRequestMessage(HttpMethod.Get, AdminReadTests.Path) { Content = new StringContent("{\"subject\":\"spoof\"}") })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(forged)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/account/profile")).StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await client.PostAsync(AdminReadTests.Path, null)).StatusCode);
        if (idToken is not null) { client.DefaultRequestHeaders.Authorization = new("Bearer", idToken); Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(AdminReadTests.Path)).StatusCode); }
        if (publicToken is not null)
        {
            progress?.Invoke("public-scheme");
            client.DefaultRequestHeaders.Authorization = new("Bearer", publicToken);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(AdminReadTests.Path)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/account/profile")).StatusCode);
        }
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        progress?.Invoke("revocation");
        await factory.Change(db => db.Set<VerificationReviewerGrant>().ExecuteUpdateAsync(x => x.SetProperty(g => g.Revision, 2)));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(AdminReadTests.Path + "?after=" + originalCursor)).StatusCode);
        await factory.Change(db => db.Set<VerificationReviewerGrant>().ExecuteUpdateAsync(x => x.SetProperty(g => g.Active, false)));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(AdminReadTests.Path)).StatusCode);
        await factory.Change(async db =>
        {
            progress?.Invoke("no-writes");
            Assert.Equal(8, await db.UserProfiles.CountAsync()); Assert.Equal(7, await db.SellerProfiles.CountAsync());
            Assert.Equal(7, await db.Tenants.CountAsync()); Assert.Equal(7, await db.TenantMembers.CountAsync()); Assert.Equal(7, await db.Set<SellerVerificationCase>().CountAsync());
            Assert.Empty(await db.StoreMembers.ToListAsync()); Assert.Empty(await db.StoreMemberships.ToListAsync());
            Assert.All(await db.SellerProfiles.ToListAsync(), s => { Assert.Equal(0, s.VerificationRevision); Assert.Equal(SellerVerificationStatus.PendingVerification, s.VerificationStatus); });
            Assert.Equal(StorePublicationStatus.Unpublished, (await db.Stores.SingleAsync()).PublicationStatus);
            Assert.Equal("private-admin-policy", (await db.StoreConfigurations.SingleAsync()).DeliveryPolicy);
            Assert.Empty(await db.Set<SellerVerificationEvent>().ToListAsync());
        });
    }
}
