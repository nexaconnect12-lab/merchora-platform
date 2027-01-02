using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Merchora.Application;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Hosting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Merchora.Api;
using Xunit;

namespace Merchora.Tests;

public sealed class FoundationTests
{
    [Fact]
    public void SuggestionsCannotOverwriteConfirmedFactsAndEditsInvalidateApproval()
    {
        var draft = new ProductDraft(Guid.NewGuid(), Guid.NewGuid());
        draft.SetFact("name", new("Confirmed name", Provenance.UserConfirmed));
        draft.Approve();
        Assert.Equal(DraftStatus.Approved, draft.Status);
        Assert.Throws<InvalidOperationException>(() => draft.SetFact("NAME", new("Guess", Provenance.AiSuggested)));
        draft.SetFact("name", new("New confirmed name", Provenance.UserConfirmed), explicitUserEdit: true);
        Assert.Equal(DraftStatus.Draft, draft.Status);
        Assert.Equal("New confirmed name", draft.Facts["name"].Value);
    }

    [Fact]
    public void ApprovalRequiresConfirmedNameAndScopeCannotBeEmpty()
    {
        Assert.Throws<ArgumentException>(() => new ProductDraft(Guid.Empty, Guid.NewGuid()));
        var draft = new ProductDraft(Guid.NewGuid(), Guid.NewGuid());
        draft.SetFact("name", new("Guess", Provenance.AiSuggested));
        Assert.Throws<InvalidOperationException>(draft.Approve);
    }

    [Fact]
    public async Task MockNeverClaimsIdentityAndIsDeterministic()
    {
        var asset = new MediaAsset(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "private/original", "image/jpeg", 100,
            new string('a', 64), null, 1, DateTimeOffset.UnixEpoch);
        var provider = new MockRecognitionProvider();
        var first = await provider.RecognizeAsync(asset, default);
        var second = await provider.RecognizeAsync(asset, default);
        Assert.Equal(first.Facts["name"], second.Facts["name"]);
        Assert.True(first.NeedsMoreEvidence);
        Assert.False(first.Facts.ContainsKey("brand"));
        Assert.Equal(0m, first.Usage.EstimatedCost);
        await Assert.ThrowsAsync<OperationCanceledException>(() => provider.RecognizeAsync(asset, new(true)));
    }

    [Fact]
    public async Task DatabaseAuthorizationRequiresExactIdentityTenantStoreAndPermission()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new PlatformDbContext(new DbContextOptionsBuilder<PlatformDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var grant = await StoreTestData.Seed(db, new("issuer", "subject"));
        var tenant = grant.TenantId; var store = grant.StoreId;
        grant.CanApproveProducts = false;
        await db.SaveChangesAsync();
        var auth = new StoreAuthorization(db);
        Assert.True(await auth.AllowsAsync(new("issuer", "subject"), tenant, store, StorePermission.EditProducts, default));
        Assert.False(await auth.AllowsAsync(new("other", "subject"), tenant, store, StorePermission.EditProducts, default));
        Assert.False(await auth.AllowsAsync(new("issuer", "other"), tenant, store, StorePermission.EditProducts, default));
        Assert.False(await auth.AllowsAsync(new("issuer", "subject"), Guid.NewGuid(), store, StorePermission.EditProducts, default));
        Assert.False(await auth.AllowsAsync(new("issuer", "subject"), tenant, Guid.NewGuid(), StorePermission.EditProducts, default));
        Assert.False(await auth.AllowsAsync(new("issuer", "subject"), tenant, store, StorePermission.ApproveProducts, default));
        Assert.False(await auth.AllowsAsync(new("issuer", "subject"), tenant, store, (StorePermission)999, default));
    }

    [Fact]
    public async Task ApiRejectsAnonymousAndNonMembersAndExposesHealthAndOpenApi()
    {
        await using var factory = new ApiFactory { SeedStore = true };
        using var client = factory.CreateClient();
        var path = $"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/access";
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(path)).StatusCode);
        client.DefaultRequestHeaders.Add("X-Test-Identity", "member");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/tenants/{Guid.NewGuid()}/stores/{ApiFactory.Store}/studio/access")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/tenants/{ApiFactory.Tenant}/stores/{Guid.NewGuid()}/studio/access")).StatusCode);
        client.DefaultRequestHeaders.Remove("X-Test-Identity");
        client.DefaultRequestHeaders.Add("X-Test-Identity", "stranger");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready")).StatusCode);
        Assert.Contains("studio/access", await client.GetStringAsync("/openapi/v1.json"));
    }

    [Fact]
    public async Task JwtValidationRejectsWrongIssuerAudienceExpiredAndTamperedTokens()
    {
        await using var factory = new ApiFactory { ValidateJwt = true, SeedStore = true };
        using var client = factory.CreateClient();
        var path = $"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/access";
        foreach (var token in new[] {
            CreateToken(issuer: "admin-issuer"), CreateToken(audience: "other-api"),
            CreateToken(expired: true), CreateToken(wrongKey: true) })
        {
            client.DefaultRequestHeaders.Authorization = new("Bearer", token);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(path)).StatusCode);
        }
        client.DefaultRequestHeaders.Authorization = new("Bearer", CreateToken());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(path)).StatusCode);
    }

    private static string CreateToken(string issuer = "test-issuer", string audience = "merchora-api", bool expired = false, bool wrongKey = false)
        => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer, Audience = audience,
            Subject = new ClaimsIdentity(new[] { new Claim("sub", "member") }),
            IssuedAt = DateTime.UtcNow.AddHours(-2), NotBefore = DateTime.UtcNow.AddHours(-2),
            Expires = expired ? DateTime.UtcNow.AddHours(-1) : DateTime.UtcNow.AddMinutes(5),
            SigningCredentials = new(new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(
                new string(wrongKey ? 'b' : 'a', 64))), SecurityAlgorithms.HmacSha256)
        });
}

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    internal SecurityKey? ShoppingSigner {get;init;}
    public bool ValidateJwt { get; init; }
    public bool SeedStore { get; init; }
    internal Live.LiveStack? ShoppingStack {get;set;}
    internal string? ShoppingDatabase {get;set;}
    internal Action<IWebHostBuilder>? Shopping {get;set;}
    public bool RecordMigrations { get; init; } = true;
    public HttpMessageHandler? IdentityHandler { get; init; }
    public static readonly Guid Tenant = Guid.NewGuid();
    public static readonly Guid Store = Guid.NewGuid();
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        if(ShoppingDatabase!=null)connection.ConnectionString=new SqliteConnectionStringBuilder{
            DataSource=ShoppingDatabase,Pooling=false}.ToString();
        if(ShoppingStack==null)connection.Open();
        Shopping?.Invoke(builder);
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Platform", "unused-in-tests");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<PlatformDbContext>>();
            services.RemoveAll<Microsoft.EntityFrameworkCore.Infrastructure.IDbContextOptionsConfiguration<PlatformDbContext>>();
            if(ShoppingStack is {} live)
            {
                services.RemoveAll<PlatformDbContext>();
                services.AddScoped(_=>live.NewDb());
            }
            else services.AddDbContext<PlatformDbContext>(options => options.UseSqlite(connection));
            services.AddHttpClient(IdentityReadinessCheck.ClientName)
                .ConfigurePrimaryHttpMessageHandler(() => IdentityHandler ?? new HealthyIdentityHandler());
            if (ValidateJwt)
            {
                services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
                {
                    options.Authority = null;
                    options.Configuration = new OpenIdConnectConfiguration { Issuer = "test-issuer" };
                    options.TokenValidationParameters = new()
                    {
                        ValidIssuer = "test-issuer", ValidAudience = "merchora-api",
                        IssuerSigningKey = ShoppingSigner ?? new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(new string('a', 64))),
                        ValidateIssuer = true, ValidateAudience = true, ValidateLifetime = true,
                        ValidateIssuerSigningKey = true, ClockSkew = TimeSpan.Zero
                    };
                });
            }
            else services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>("Test", _ => { });
        });
    }
    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        if(ShoppingStack!=null)
        {
            if(!db.StoreMembers.Any())StoreTestData.Seed(db,new("test-issuer","member"),tenantId:Tenant,storeId:Store).GetAwaiter().GetResult();
            return host;
        }
        if(!db.Database.EnsureCreated()&&ShoppingDatabase!=null)return host;
        if (RecordMigrations)
        {
            // SQLite fixtures model the migrated metadata; PostgreSQL migration execution is covered by live tests.
            db.Database.ExecuteSqlRaw("CREATE TABLE \"__EFMigrationsHistory\" (\"MigrationId\" TEXT PRIMARY KEY, \"ProductVersion\" TEXT NOT NULL)");
            foreach (var migration in db.Database.GetMigrations())
                db.Database.ExecuteSqlInterpolated($"INSERT INTO \"__EFMigrationsHistory\" VALUES ({migration}, {"10.0.15"})");
        }
        if (SeedStore) StoreTestData.Seed(db, new("test-issuer", "member"), tenantId: Tenant, storeId: Store).GetAwaiter().GetResult();
        return host;
    }
    public override async ValueTask DisposeAsync() { await base.DisposeAsync(); await connection.DisposeAsync(); }
}

// This handler exists only in the test assembly; the production API always validates JWTs.
public sealed class TestAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("X-Test-Identity", out var subject)) return Task.FromResult(AuthenticateResult.NoResult());
        var identity = new ClaimsIdentity(new[] { new Claim("iss", "test-issuer"), new Claim("sub", subject.ToString()) }, "Test");
        return Task.FromResult(AuthenticateResult.Success(new(new ClaimsPrincipal(identity), "Test")));
    }
}
