using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Merchora.Api;

public sealed class ReviewV2CandidateOidc : IDisposable
{
    private readonly ReviewV2CandidateSettings settings;
    private readonly HttpClient client;
    public ReviewV2CandidateOidc(ReviewV2CandidateSettings settings)
    {
        this.settings=settings;client=new HttpClient(ScopedHandler(settings.Private.Issuer,settings.Ca)){Timeout=TimeSpan.FromSeconds(5),MaxResponseContentBufferSize=65536};
    }
    public static HttpMessageHandler ScopedHandler(string issuer,byte[] root,bool documentsOnly=false)
    {
        var origin=new Uri(issuer).GetLeftPart(UriPartial.Authority);
        var handler=new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,ServerCertificateCustomValidationCallback=(request,certificate,_,errors)=>{
            if(request.RequestUri?.GetLeftPart(UriPartial.Authority)!=origin||certificate is null||(errors&SslPolicyErrors.RemoteCertificateNameMismatch)!=0)return false;
            using var chain=new X509Chain();using var ca=X509CertificateLoader.LoadCertificate(root);chain.ChainPolicy.TrustMode=X509ChainTrustMode.CustomRootTrust;
            chain.ChainPolicy.CustomTrustStore.Add(ca);chain.ChainPolicy.RevocationMode=X509RevocationMode.NoCheck;return chain.Build(certificate);
        }};
        return documentsOnly?new VerificationAdminDocuments(issuer,handler):handler;
    }
    private async Task<JsonDocument> Json(HttpRequestMessage request,CancellationToken ct)
    {
        using(request){using var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct);response.EnsureSuccessStatusCode();
            await using var stream=await response.Content.ReadAsStreamAsync(ct);using var body=new MemoryStream();var buffer=new byte[2048];
            for(;;){var count=await stream.ReadAsync(buffer,ct);if(count==0)break;if(body.Length+count>65536)throw new InvalidOperationException();await body.WriteAsync(buffer.AsMemory(0,count),ct);}
            return JsonDocument.Parse(body.ToArray(),new(){MaxDepth=16});}
    }
    public async Task<ReviewV2CandidateAuthentication> ExchangeAsync(string code,string verifier,string nonce,CancellationToken ct)
    {
        var issuer=settings.Private.Issuer;var profile=ReviewV2Profile.For(ReviewV2Purpose.CandidateAttestation);
        using var discovery=await Json(new(HttpMethod.Get,issuer+"/.well-known/openid-configuration"),ct);
        var d=discovery.RootElement;
        if(d.GetProperty("issuer").GetString()!=issuer||d.GetProperty("token_endpoint").GetString()!=issuer+"/protocol/openid-connect/token"||
            d.GetProperty("jwks_uri").GetString()!=issuer+"/protocol/openid-connect/certs")throw new InvalidOperationException();
        using var jwks=await Json(new(HttpMethod.Get,issuer+"/protocol/openid-connect/certs"),ct);
        using var tokens=await Json(new(HttpMethod.Post,issuer+"/protocol/openid-connect/token"){Content=new FormUrlEncodedContent(new Dictionary<string,string>{
            ["grant_type"]="authorization_code",["client_id"]=profile.Client,["client_secret"]=settings.ClientSecret,["redirect_uri"]=settings.Origin+"/candidate/callback",["code_verifier"]=verifier,["code"]=code})},ct);
        if(tokens.RootElement.TryGetProperty("refresh_token",out _))throw new InvalidOperationException();
        return await VerifyAsync(tokens.RootElement.GetProperty("access_token").GetString()!,tokens.RootElement.GetProperty("id_token").GetString()!,nonce,issuer,
            new JsonWebKeySet(jwks.RootElement.GetRawText()).GetSigningKeys(),DateTimeOffset.UtcNow);
    }
    public static async Task<ReviewV2CandidateAuthentication> VerifyAsync(string access,string identity,string nonce,string issuer,IEnumerable<SecurityKey> keys,DateTimeOffset now)
    {
        var p=ReviewV2Profile.For(ReviewV2Purpose.CandidateAttestation);var handler=new JsonWebTokenHandler{MapInboundClaims=false,MaximumTokenSizeInBytes=32768};
        async Task<JsonWebToken> Verify(string token,string audience){
            if(token.Length>32768)throw new InvalidOperationException();var result=await handler.ValidateTokenAsync(token,new TokenValidationParameters{
                ValidIssuer=issuer,ValidAudience=audience,IssuerSigningKeys=keys,ValidAlgorithms=[SecurityAlgorithms.RsaSha256],ValidateIssuer=true,ValidateAudience=true,
                RequireSignedTokens=true,RequireExpirationTime=true,ValidateIssuerSigningKey=true,ValidateLifetime=true,ClockSkew=TimeSpan.Zero,
                IncludeTokenOnFailedValidation=false,LogValidationExceptions=false,LogTokenId=false});
            if(!result.IsValid||result.SecurityToken is not JsonWebToken jwt||!ReviewV2Authentication.Unambiguous(Base64UrlEncoder.DecodeBytes(jwt.EncodedHeader))||
                !ReviewV2Authentication.Unambiguous(Base64UrlEncoder.DecodeBytes(jwt.EncodedPayload)))throw new InvalidOperationException();return jwt;
        }
        var a=await Verify(access,p.Audience);var i=await Verify(identity,p.Client);
        using var ad=JsonDocument.Parse(Base64UrlEncoder.DecodeBytes(a.EncodedPayload));using var id=JsonDocument.Parse(Base64UrlEncoder.DecodeBytes(i.EncodedPayload));
        using var ah=JsonDocument.Parse(Base64UrlEncoder.DecodeBytes(a.EncodedHeader));using var ih=JsonDocument.Parse(Base64UrlEncoder.DecodeBytes(i.EncodedHeader));
        var av=ad.RootElement;var iv=id.RootElement;
        static string? Text(JsonElement v,string name)=>v.TryGetProperty(name,out var item)&&item.ValueKind==JsonValueKind.String?item.GetString():null;
        static bool Audience(JsonElement v,string expected)=>v.TryGetProperty("aud",out var a)&&(a.ValueKind==JsonValueKind.String&&a.GetString()==expected||a.ValueKind==JsonValueKind.Array&&a.GetArrayLength()==1&&a[0].GetString()==expected);
        static long Time(JsonElement v,string name)=>v.GetProperty(name).GetInt64();
        var sid=Text(av,"sid");var sub=Text(av,"sub");
        if(Text(ah.RootElement,"typ")!="JWT"||Text(ih.RootElement,"typ")!="JWT"||Text(av,"typ")!="Bearer"||Text(iv,"typ")!="ID"||
            Text(av,"iss")!=issuer||Text(iv,"iss")!=issuer||Text(av,"azp")!=p.Client||Text(iv,"azp")!=p.Client||!Audience(av,p.Audience)||!Audience(iv,p.Client)||
            string.IsNullOrWhiteSpace(sub)||sub.StartsWith("service-account-",StringComparison.Ordinal)||sub!=Text(iv,"sub")||sid is null||string.IsNullOrWhiteSpace(sid)||sid.Length is <1 or >200||sid.Any(char.IsControl)||sid!=Text(iv,"sid")||
            Text(iv,"nonce")!=nonce||!ReviewV2AttestationReference.TryParse(nonce,out _)||Text(av,"acr")!=VerificationDecisionPolicy.RequiredAssurance||Text(iv,"acr")!=VerificationDecisionPolicy.RequiredAssurance||
            Text(av,"scope") is not {} scope||!scope.Split(' ').Contains("openid",StringComparer.Ordinal)||Text(av,"gty") is "password" or "client_credentials"||
            Time(av,"auth_time")!=Time(iv,"auth_time")||Time(iv,"auth_time")>Time(iv,"iat")||Time(iv,"iat")>now.ToUnixTimeSeconds()||Time(iv,"exp")<=Time(iv,"iat")||Time(iv,"exp")-Time(iv,"iat")>300||
            av.TryGetProperty("resource_access",out var resources)&&resources.EnumerateObject().Any(x=>x.Value.TryGetProperty("roles",out var roles)&&roles.GetArrayLength()!=0))throw new InvalidOperationException();
        var fact=new ReviewV2CandidateAuthentication(new(issuer,sub),Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sid))),p.Client,p.Audience,
            VerificationDecisionPolicy.RequiredAssurance,DateTimeOffset.FromUnixTimeSeconds(Time(av,"auth_time")),DateTimeOffset.FromUnixTimeSeconds(Time(av,"iat")),DateTimeOffset.FromUnixTimeSeconds(Time(av,"exp")));
        if(!ReviewV2CandidateChecks.Authentication(fact,now))throw new InvalidOperationException();return fact;
    }
    public void Dispose()=>client.Dispose();
}
