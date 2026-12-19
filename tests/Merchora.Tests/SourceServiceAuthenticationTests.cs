using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Merchora.Api;
using Merchora.Application;
using Merchora.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Merchora.Tests;

public sealed class SourceServiceAuthenticationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 0, 0, 0, TimeSpan.Zero);
    [Theory]
    [InlineData("audience")] [InlineData("client")] [InlineData("role")] [InlineData("purpose")]
    [InlineData("mfa")] [InlineData("grant")] [InlineData("certificate")] [InlineData("session")]
    [InlineData("jti")] [InlineData("expiry")] [InlineData("future")] [InlineData("old-auth")]
    [InlineData("issuer")] [InlineData("metadata")] [InlineData("duplicate")] [InlineData("escaped")]
    [InlineData("algorithm")] [InlineData("signature")]
    public async Task ClosedPurposeAuthenticationRejectsAmbiguousUnboundOrStaleTokens(string fault)
    {
        using var key = RSA.Create(2048); var p = new SourceServiceJwtProfile(SourceServicePurpose.Operator,
            "https://localhost:12345/realms/merchora-source-operator-" + new string('a', 32), SourceServiceSettings.Audience(SourceServicePurpose.Operator),
            SourceServiceSettings.Client(SourceServicePurpose.Operator), "generated-source-service-operator", Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()), new('a', 64));
        var settings = new SourceServiceSettings(new('a', 32), [OfflineReviewEligibilityTests.G(1)], [p], [], "", "", "", "", 0, new Dictionary<SourceStorageRole, string>());
        var claims = new Dictionary<string, object?> { ["iss"] = p.Issuer, ["sub"] = "generated-operator", ["aud"] = p.Audience, ["azp"] = p.Client, ["typ"] = "Bearer",
            ["purpose"] = "Operator", ["role"] = "source.operator", ["sid"] = Guid.NewGuid().ToString("D"), ["jti"] = Guid.NewGuid().ToString("D"),
            ["iat"] = Now.ToUnixTimeSeconds(), ["exp"] = Now.AddSeconds(120).ToUnixTimeSeconds(), ["auth_time"] = Now.AddSeconds(-1).ToUnixTimeSeconds(),
            ["acr"] = VerificationDecisionPolicy.RequiredAssurance, ["gty"] = "authorization_code", ["cnf"] = new Dictionary<string, string> { ["x5t#S256"] = Base64UrlEncoder.Encode(Convert.FromHexString(p.CertificateSha256)) } };
        string Sign(string body, string? algorithm = null, bool tamper = false)
        {
            var header = JsonSerializer.Serialize(new { alg = algorithm ?? "RS256", typ = "JWT", kid = p.KeyId });
            var input = SourceAcquisitionWire.Base64(Encoding.UTF8.GetBytes(header)) + "." + SourceAcquisitionWire.Base64(Encoding.UTF8.GetBytes(body));
            var signature = key.SignData(Encoding.ASCII.GetBytes(input), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1); if (tamper) signature[0] ^= 1;
            return input + "." + SourceAcquisitionWire.Base64(signature);
        }
        Assert.NotNull(await SourceServiceAuthentication.Authenticate(Sign(JsonSerializer.Serialize(claims)), settings, p.CertificateSha256, Now));
        Assert.NotNull(await SourceServiceAuthentication.Authenticate(Sign(JsonSerializer.Serialize(claims)), settings, p.CertificateSha256, Now));
        switch (fault)
        {
            case "audience": claims["aud"] = "merchora-api"; break;
            case "client": claims["azp"] = "merchora-seller"; break;
            case "role": claims["role"] = "source.incident"; break;
            case "purpose": claims["purpose"] = "Incident"; break;
            case "mfa": claims.Remove("acr"); break;
            case "grant": claims["gty"] = "client_credentials"; break;
            case "certificate": claims["cnf"] = new { other = "pin" }; break;
            case "session": claims["sid"] = Guid.NewGuid().ToString("N"); break;
            case "jti": claims["jti"] = "email@example.test"; break;
            case "expiry": claims["exp"] = Now.ToUnixTimeSeconds(); break;
            case "future": claims["iat"] = Now.AddSeconds(1).ToUnixTimeSeconds(); break;
            case "old-auth": claims["auth_time"] = Now.AddSeconds(-301).ToUnixTimeSeconds(); break;
            case "issuer": claims["iss"] = p.Issuer + "/"; break;
            case "metadata": claims["jku"] = "https://unapproved.invalid/keys"; break;
        }
        var text = JsonSerializer.Serialize(claims);
        if (fault == "duplicate") text = text.Replace("\"role\":", "\"role\":\"source.operator\",\"role\":", StringComparison.Ordinal);
        if (fault == "escaped") text = text.Replace("\"role\"", "\"ro\\u006ce\"", StringComparison.Ordinal);
        Assert.Null(await SourceServiceAuthentication.Authenticate(Sign(text, fault == "algorithm" ? "HS256" : null, fault == "signature"), settings, p.CertificateSha256, Now));
    }
    private sealed class Environment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "Merchora.Tests";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
    [Fact] public void SourceServiceIsAbsentByDefaultAndRejectsDanglingOrNonOwnedConfiguration()
    {
        Assert.Null(SourceServiceSettings.Read(new ConfigurationBuilder().Build(), new Environment()));
        foreach (var values in new Dictionary<string, string?>[] { new() { ["SourceService:Key"] = new('a', 64) }, new() { ["ConnectionStrings:SourceServiceAdmission"] = "owner" }, new() { ["SourceService:Enabled"] = "true" } })
            Assert.Throws<InvalidOperationException>(() => SourceServiceSettings.Read(new ConfigurationBuilder().AddInMemoryCollection(values).Build(), new Environment()));
    }
}
