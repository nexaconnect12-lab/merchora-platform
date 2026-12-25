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
    [Theory]
    [InlineData("human")] [InlineData("service")] [InlineData("scope")] [InlineData("foreign-role")]
    [InlineData("extra-role")] [InlineData("foreign-resource")] [InlineData("missing-role")] [InlineData("unknown-claim")]
    [InlineData("jti")] [InlineData("service-sid")] [InlineData("service-acr")] [InlineData("service-auth")]
    [InlineData("human-no-sid")] [InlineData("human-no-auth")] [InlineData("wrong-mfa")] [InlineData("not-provider")]
    [InlineData("future")] [InlineData("expiry")] [InlineData("purpose")] [InlineData("certificate")]
    [InlineData("provider-jti")] [InlineData("audience-array")] [InlineData("audience-extra")]
    public async Task ProviderProfileHasClosedRolesScopeAndDistinctHumanOrServiceSessions(string fault)
    {
        var service=fault=="service"||fault.StartsWith("service-",StringComparison.Ordinal);var purpose=service?SourceServicePurpose.Source:SourceServicePurpose.Operator;
        using var rsa=RSA.Create(2048);var issuer="https://localhost:12345/realms/merchora-source-"+purpose.ToString().ToLowerInvariant()+"-"+new string('a',32);
        var profile=new SourceServiceJwtProfile(purpose,issuer,SourceServiceSettings.Audience(purpose),SourceServiceSettings.Client(purpose),"owned-provider-key",Convert.ToBase64String(rsa.ExportSubjectPublicKeyInfo()),new('a',64),true);
        var settings=new SourceServiceSettings(new('a',32),[OfflineReviewEligibilityTests.G(1)],[profile],[],"","","","",0,new Dictionary<SourceStorageRole,string>());
        var role="source."+purpose.ToString().ToLowerInvariant();var claims=new Dictionary<string,object?>{
            ["iss"]=issuer,["sub"]=Guid.NewGuid().ToString("D"),["aud"]=profile.Audience,["azp"]=profile.Client,["typ"]="Bearer",["purpose"]=purpose.ToString(),["role"]=role,
            ["jti"]="trrt:"+Guid.NewGuid().ToString("D"),["iat"]=Now.ToUnixTimeSeconds(),["exp"]=Now.AddSeconds(120).ToUnixTimeSeconds(),["scope"]=service?"":"openid",
            ["gty"]=service?"client_credentials":"authorization_code",["cnf"]=new Dictionary<string,string>{["x5t#S256"]=Base64UrlEncoder.Encode(Convert.FromHexString(profile.CertificateSha256))},
            ["resource_access"]=new Dictionary<string,object>{[profile.Audience]=new{roles=new[]{role}}}};
        if(!service){claims["sid"]=Guid.NewGuid().ToString("D");claims["auth_time"]=Now.AddSeconds(-1).ToUnixTimeSeconds();claims["acr"]=VerificationDecisionPolicy.RequiredAssurance;}
        string Token()=>new JsonWebTokenHandler().CreateToken(JsonSerializer.Serialize(claims),new SigningCredentials(new RsaSecurityKey(rsa){KeyId=profile.KeyId},SecurityAlgorithms.RsaSha256));
        var good=await SourceServiceAuthentication.Authenticate(Token(),settings,profile.CertificateSha256,Now);Assert.NotNull(good);
        Assert.Equal(good.SessionId,(await SourceServiceAuthentication.Authenticate(Token(),settings,profile.CertificateSha256,Now))!.SessionId);
        switch(fault){
            case "scope":claims["scope"]="openid admin";break;
            case "foreign-role":claims["resource_access"]=new Dictionary<string,object>{[profile.Audience]=new{roles=new[]{"source.incident"}}};break;
            case "extra-role":claims["resource_access"]=new Dictionary<string,object>{[profile.Audience]=new{roles=new[]{role,"source.incident"}}};break;
            case "foreign-resource":claims["resource_access"]=new Dictionary<string,object>{[profile.Audience]=new{roles=new[]{role}},["merchora-api"]=new{roles=new[]{role}}};break;
            case "missing-role":claims.Remove("resource_access");break;
            case "unknown-claim":claims["jku"]="https://unapproved.invalid/keys";break;
            case "jti":claims["jti"]=new string('x',201);break;
            case "service-sid":claims["sid"]=Guid.NewGuid().ToString("D");break;
            case "service-acr":claims["acr"]=VerificationDecisionPolicy.RequiredAssurance;break;
            case "service-auth":claims["auth_time"]=Now.ToUnixTimeSeconds();break;
            case "human-no-sid":claims.Remove("sid");break;
            case "human-no-auth":claims.Remove("auth_time");break;
            case "wrong-mfa":claims["acr"]="urn:merchora:password";break;
            case "not-provider":settings=settings with{Profiles=[profile with{ProviderIssued=false}]};break;
            case "future":claims["iat"]=Now.AddSeconds(1).ToUnixTimeSeconds();break;
            case "expiry":claims["exp"]=Now.ToUnixTimeSeconds();break;
            case "purpose":claims["purpose"]="Incident";break;
            case "certificate":claims["cnf"]=new Dictionary<string,string>{["x5t#S256"]=Base64UrlEncoder.Encode(new byte[32])};break;
            case "provider-jti":claims["jti"]="onrt:"+Guid.NewGuid().ToString("D");break;
            case "audience-array":claims["aud"]=new[]{profile.Audience};break;
            case "audience-extra":claims["aud"]=new[]{profile.Audience,"merchora-api"};break;
        }
        var result=await SourceServiceAuthentication.Authenticate(Token(),settings,profile.CertificateSha256,Now);
        if(fault is "human" or "service" or "provider-jti" or "audience-array")Assert.NotNull(result);else Assert.Null(result);
    }
}
