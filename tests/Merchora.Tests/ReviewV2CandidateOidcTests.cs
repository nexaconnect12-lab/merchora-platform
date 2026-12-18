using System.Security.Cryptography;
using System.Text.Json;
using Merchora.Api;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Merchora.Tests;

public sealed class ReviewV2CandidateOidcTests
{
    private const string Issuer="https://localhost:12345/realms/merchora-review-admin-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string Nonce="aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaA";
    private static Dictionary<string,object> Claims(bool identity,DateTimeOffset now)=>new(){
        ["iss"]=Issuer,["sub"]="fixture-candidate",["aud"]=identity?"fixture-review-enrollment-v2":"merchora-review-enrollment-proof-v2",
        ["azp"]="fixture-review-enrollment-v2",["typ"]=identity?"ID":"Bearer",["acr"]=VerificationDecisionPolicy.RequiredAssurance,["sid"]="fixture-provider-session",
        ["auth_time"]=now.AddSeconds(-1).ToUnixTimeSeconds(),["iat"]=now.AddSeconds(-1).ToUnixTimeSeconds(),["exp"]=now.AddMinutes(2).ToUnixTimeSeconds(),["scope"]="openid",["nonce"]=Nonce };
    private static string Sign(RSA rsa,string payload)=>new JsonWebTokenHandler().CreateToken(payload,new SigningCredentials(new RsaSecurityKey(rsa){KeyId="candidate-unit-key"},SecurityAlgorithms.RsaSha256));
    [Fact]
    public async Task CandidateRequiresIndependentAccessAndNonceBoundIdSignatureWithoutApiRoles(){
        using var rsa=RSA.Create(2048);var now=DateTimeOffset.UtcNow;var a=Claims(false,now);var i=Claims(true,now);
        var fact=await ReviewV2CandidateOidc.VerifyAsync(Sign(rsa,JsonSerializer.Serialize(a)),Sign(rsa,JsonSerializer.Serialize(i)),Nonce,Issuer,[new RsaSecurityKey(rsa)],now);
        Assert.Equal("fixture-candidate",fact.Actor.Subject);Assert.Equal(ReviewV2Profile.For(ReviewV2Purpose.CandidateAttestation).Audience,fact.Audience);
        Assert.True(ReviewV2CandidateChecks.Authentication(fact,now));
    }
    [Theory]
    [InlineData("audience")][InlineData("client")][InlineData("kind")][InlineData("assurance")][InlineData("scope")][InlineData("future")][InlineData("stale")]
    [InlineData("service")][InlineData("api-role")][InlineData("id-nonce")][InlineData("id-subject")][InlineData("id-session")][InlineData("id-audiences")]
    [InlineData("duplicate")][InlineData("forgery")][InlineData("lifespan")]
    [InlineData("blank-session")][InlineData("id-issued-before-auth")]
    public async Task SignedCrossPurposeAmbiguousMismatchedAndForgedCandidateFactsDeny(string scenario){
        using var rsa=RSA.Create(2048);using var other=RSA.Create(2048);var now=DateTimeOffset.UtcNow;var a=Claims(false,now);var i=Claims(true,now);
        switch(scenario){
            case "audience":a["aud"]="merchora-review-security-api-v2";break;
            case "client":a["azp"]="fixture-review-security-web-v2";break;
            case "kind":a["typ"]="ID";break;case "assurance":a["acr"]="password";break;case "scope":a["scope"]="profile";break;
            case "future":a["auth_time"]=now.AddSeconds(1).ToUnixTimeSeconds();break;case "stale":a["auth_time"]=now.AddMinutes(-6).ToUnixTimeSeconds();break;
            case "service":a["sub"]=i["sub"]="service-account-fixture";break;
            case "api-role":a["resource_access"]=new Dictionary<string,object>{["merchora-review-security-api-v2"]=new{roles=new[]{"review.enrollment.manage"}}};break;
            case "id-nonce":i["nonce"]=new string('b',43);break;case "id-subject":i["sub"]="foreign-candidate";break;case "id-session":i["sid"]="other-session";break;
            case "id-audiences":i["aud"]=new[]{"fixture-review-enrollment-v2","other"};break;case "lifespan":a["exp"]=now.AddMinutes(6).ToUnixTimeSeconds();break;
            case "blank-session":a["sid"]=i["sid"]=" ";break;case "id-issued-before-auth":i["iat"]=now.AddSeconds(-3).ToUnixTimeSeconds();break;
        }
        var payload=JsonSerializer.Serialize(a);if(scenario=="duplicate")payload=payload.Replace("\"sub\":","\"sub\":\"ambiguous\",\"sub\":",StringComparison.Ordinal);
        await Assert.ThrowsAnyAsync<Exception>(()=>ReviewV2CandidateOidc.VerifyAsync(Sign(scenario=="forgery"?other:rsa,payload),Sign(rsa,JsonSerializer.Serialize(i)),Nonce,Issuer,[new RsaSecurityKey(rsa)],now));
    }
    [Theory]
    [InlineData("ReviewV2:CandidateOrigin")][InlineData("ReviewV2:CandidateSecret")][InlineData("ReviewV2:CandidateProofKey")]
    [InlineData("ReviewV2:CandidateStateKey")][InlineData("ConnectionStrings:ReviewV2CandidateBroker")]
    public void DisabledBrokerRefusesDanglingPrivateConfiguration(string key){
        var configuration=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{[key]="fixture"}).Build();
        Assert.Throws<InvalidOperationException>(()=>ReviewV2CandidateSettings.Read(configuration,new HostingEnvironment{EnvironmentName="VerificationTesting"}));
    }
    [Fact]
    public void BrokerIsAbsentByDefault(){Assert.Null(ReviewV2CandidateSettings.Read(new ConfigurationBuilder().Build(),new HostingEnvironment{EnvironmentName="VerificationTesting"}));}
}
