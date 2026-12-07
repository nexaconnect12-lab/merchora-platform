using System.Net;
using System.Net.Http.Json;
using System.Text;
using Merchora.Application;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Merchora.Tests;

public sealed class UserProfileTests
{
    [Theory]
    [InlineData("", "subject")]
    [InlineData("issuer", " ")]
    [InlineData("issuer ", "subject")]
    [InlineData("issuer", "sub\nject")]
    public void InvalidIdentityReferencesAreRejectedWithoutNormalization(string issuer, string subject)
        => Assert.Throws<ArgumentException>(() => new UserProfile(issuer, subject, DateTimeOffset.UtcNow));

    [Fact]
    public void BoundariesAndUtcCreationAreExplicit()
    {
        var now = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.FromHours(8));
        var profile = new UserProfile(new string('a', 500), new string('s', 200), now);
        Assert.Equal(now.ToUniversalTime(), profile.CreatedAt);
        Assert.Equal(TimeSpan.Zero, profile.CreatedAt.Offset);
        Assert.NotEqual(Guid.Empty, profile.Id);
        Assert.Throws<ArgumentException>(() => new UserProfile(new string('a', 501), "subject", now));
        Assert.Throws<ArgumentException>(() => new UserProfile("issuer", new string('s', 201), now));
    }

    [Fact]
    public async Task SequentialProvisioningPreservesIdentityIdAndCreationTime()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new PlatformDbContext(new DbContextOptionsBuilder<PlatformDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var clock = new FixedClock();
        var profiles = new UserProfiles(db, clock);
        var identity = new IdentityKey("issuer", "subject");
        Assert.Null(await profiles.FindAsync(identity, default));
        var first = await profiles.ProvisionAsync(identity, default);
        clock.Now = clock.Now.AddDays(1);
        Assert.Equal(first, await profiles.ProvisionAsync(identity, default));
        Assert.Equal(first, await profiles.FindAsync(identity, default));
        var otherIssuer = await profiles.ProvisionAsync(new("other-issuer", "subject"), default);
        var otherCase = await profiles.ProvisionAsync(new("issuer", "Subject"), default);
        Assert.NotEqual(first.Id, otherIssuer.Id);
        Assert.NotEqual(first.Id, otherCase.Id);
        Assert.Equal(3, await db.UserProfiles.CountAsync());
        Assert.Equal(0, await db.StoreMemberships.CountAsync());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => profiles.ProvisionAsync(identity, new(true)));
    }

    [Fact]
    public async Task AccountEndpointsAreSelfOnlyBodylessAndDoNotProvisionOnReads()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/api/account/profile", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/account/profile")).StatusCode);
        client.DefaultRequestHeaders.Add("X-Test-Identity", "new-account");
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/account/profile")).StatusCode);
        using (var spoof = await client.PostAsync("/api/account/profile", new StringContent("{\"issuer\":\"other\",\"subject\":\"victim\"}", Encoding.UTF8, "application/json")))
            Assert.Equal(HttpStatusCode.BadRequest, spoof.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/account/profile")).StatusCode);
        using var first = await client.PostAsync("/api/account/profile", null);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var profile = await first.Content.ReadFromJsonAsync<UserProfileView>();
        using var repeat = await client.PostAsync("/api/account/profile", null);
        Assert.Equal(profile, await repeat.Content.ReadFromJsonAsync<UserProfileView>());
        Assert.Equal(profile, await client.GetFromJsonAsync<UserProfileView>("/api/account/profile?subject=victim&issuer=other"));
        client.DefaultRequestHeaders.Remove("X-Test-Identity");
        client.DefaultRequestHeaders.Add("X-Test-Identity", "other-account");
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/account/profile")).StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.Equal(1, await db.UserProfiles.CountAsync());
        Assert.Equal("test-issuer", (await db.UserProfiles.SingleAsync()).Issuer);
        Assert.Equal("new-account", (await db.UserProfiles.SingleAsync()).Subject);
    }

    private sealed class FixedClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ValidTokensWithMissingOrAmbiguousSubjectCannotProvision(bool duplicateSubject)
    {
        await using var factory = new ApiFactory { ValidateJwt = true };
        using var client = factory.CreateClient();
        var claims = duplicateSubject ? new[] { new Claim("sub", "member"), new Claim("sub", "other") } : Array.Empty<Claim>();
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "test-issuer", Audience = "merchora-api", Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.AddMinutes(5),
            SigningCredentials = new(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(new string('a', 64))), SecurityAlgorithms.HmacSha256)
        });
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        using var response = await client.PostAsync("/api/account/profile", null);
        Assert.True(response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized, "Ambiguous/missing identity must be denied.");
        using var scope = factory.Services.CreateScope();
        Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<PlatformDbContext>().UserProfiles.CountAsync());
    }
}
