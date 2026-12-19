using System.Security.Cryptography;
using System.Text.Json;
using Merchora.Application;
using Merchora.Application.Sources;
using Merchora.Infrastructure;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Merchora.Api;

public static class SourceServiceAuthentication
{
    public static async Task<SourceServiceCredential?> Authenticate(string token, SourceServiceSettings settings, string certificate, DateTimeOffset now, Action<string>? diagnostic = null)
    {
        var stage="buffer"; SourceServiceCredential? Deny(){diagnostic?.Invoke(stage);return null;}
        try
        {
            if (token.Length is < 20 or > 16384) return Deny();
            var handler = new JsonWebTokenHandler { MaximumTokenSizeInBytes = 16384, MapInboundClaims = false };
            var parsed = handler.ReadJsonWebToken(token);
            var header = Base64UrlEncoder.DecodeBytes(parsed.EncodedHeader); var body = Base64UrlEncoder.DecodeBytes(parsed.EncodedPayload);
            if (!ReviewV2Authentication.Unambiguous(header) || !ReviewV2Authentication.Unambiguous(body)) return Deny();
            using var h = JsonDocument.Parse(header); using var b = JsonDocument.Parse(body);
            var v = b.RootElement;
            stage="metadata";
            string Text(string name) => v.GetProperty(name).GetString() ?? throw new JsonException();
            var profile = settings.Profiles.SingleOrDefault(p => p.Issuer == Text("iss") && p.Purpose.ToString() == Text("purpose"));
            if (profile is null || h.RootElement.EnumerateObject().Any(p => p.Name is not ("alg" or "typ" or "kid")) ||
                v.EnumerateObject().Any(p => p.Name is not ("iss" or "sub" or "aud" or "azp" or "typ" or "purpose" or "role" or "sid" or "jti" or "iat" or "exp" or "auth_time" or "acr" or "gty" or "cnf") &&
                    !(profile.ProviderIssued && p.Name is "scope" or "resource_access"))) return Deny();
            var audience=v.GetProperty("aud");var exactAudience=audience.ValueKind==JsonValueKind.String?audience.GetString():profile.ProviderIssued&&audience.ValueKind==JsonValueKind.Array&&audience.GetArrayLength()==1&&audience[0].ValueKind==JsonValueKind.String?audience[0].GetString():null;
            if (exactAudience != profile.Audience || Text("azp") != profile.Client || Text("role") != "source." + profile.Purpose.ToString().ToLowerInvariant() ||
                Text("typ") != "Bearer" || h.RootElement.GetProperty("alg").GetString() != "RS256" || h.RootElement.GetProperty("typ").GetString() != "JWT" ||
                h.RootElement.GetProperty("kid").GetString() != profile.KeyId || certificate != profile.CertificateSha256 ||
                v.GetProperty("cnf").EnumerateObject().Count() != 1 || v.GetProperty("cnf").GetProperty("x5t#S256").GetString() != Base64UrlEncoder.Encode(Convert.FromHexString(certificate))) return Deny();
            stage="signature";
            using var rsa = RSA.Create(); rsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(profile.PublicKey), out _);
            var result = await handler.ValidateTokenAsync(token, new TokenValidationParameters
            {
                ValidIssuer = profile.Issuer, ValidAudience = profile.Audience, IssuerSigningKey = new RsaSecurityKey(rsa) { KeyId = profile.KeyId, CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = false } },
                ValidateIssuerSigningKey = true, ValidateIssuer = true, ValidateAudience = true, RequireSignedTokens = true,
                ValidAlgorithms = [SecurityAlgorithms.RsaSha256], RequireExpirationTime = true, ValidateLifetime = true, ClockSkew = TimeSpan.Zero,
                IncludeTokenOnFailedValidation = false, LogTokenId = false, LogValidationExceptions = false,
                LifetimeValidator = (_, expires, _, _) => expires is not null && now.UtcDateTime < expires.Value
            });
            if (!result.IsValid) return Deny();
            stage="identifiers";
            var tokenId = Text("jti");
            bool ProviderReference(string value)=>value.Length is >=1 and <=200&&value.All(c=>char.IsAsciiLetterOrDigit(c)||c is '-' or '_' or ':');
            if(profile.ProviderIssued ? !ProviderReference(tokenId) : !Guid.TryParseExact(tokenId,"D",out var jti)||jti==Guid.Empty||jti.ToString("D")!=tokenId)return Deny();
            Guid session;
            if(profile.ProviderIssued){
                var reference=profile.Purpose==SourceServicePurpose.Source?tokenId:Text("sid");
                if(!ProviderReference(reference)||profile.Purpose==SourceServicePurpose.Source&&v.TryGetProperty("sid",out _))return Deny();
                session=new Guid(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{format="merchora-source-service/provider-session/1",profile.Issuer,purpose=profile.Purpose.ToString(),kind=profile.Purpose==SourceServicePurpose.Source?"credential":"browser",reference})).AsSpan(0,16));
            }else{var sessionText=Text("sid");if(!Guid.TryParseExact(sessionText,"D",out session)||session==Guid.Empty||session.ToString("D")!=sessionText)return Deny();}
            stage="times";
            long Seconds(string name) { var field = v.GetProperty(name); if (field.ValueKind != JsonValueKind.Number || !field.TryGetInt64(out var n) || field.GetRawText() != n.ToString(System.Globalization.CultureInfo.InvariantCulture)) throw new JsonException(); return n; }
            var issued = DateTimeOffset.FromUnixTimeSeconds(Seconds("iat")); var expires = DateTimeOffset.FromUnixTimeSeconds(Seconds("exp"));
            var authenticated = profile.ProviderIssued&&profile.Purpose==SourceServicePurpose.Source ? issued : DateTimeOffset.FromUnixTimeSeconds(Seconds("auth_time"));
            stage="provider-role-scope";
            if(profile.ProviderIssued){
                var expectedScope=profile.Purpose==SourceServicePurpose.Source?"":"openid";
                if(Text("scope")!=expectedScope||!v.TryGetProperty("resource_access",out var resources)||resources.ValueKind!=JsonValueKind.Object||resources.EnumerateObject().Count()!=1||
                    !resources.TryGetProperty(profile.Audience,out var resource)||resource.ValueKind!=JsonValueKind.Object||resource.EnumerateObject().Count()!=1||
                    !resource.TryGetProperty("roles",out var roles)||roles.ValueKind!=JsonValueKind.Array||roles.GetArrayLength()!=1||roles[0].GetString()!=Text("role"))return Deny();
                if(profile.Purpose==SourceServicePurpose.Source&&v.TryGetProperty("auth_time",out _))return Deny();
            }
            if (issued > now || now >= expires || expires <= issued || expires - issued > TimeSpan.FromSeconds(120) || authenticated > issued || now - authenticated > TimeSpan.FromMinutes(5)) return Deny();
            stage="grant";
            if (profile.Purpose == SourceServicePurpose.Source)
            { if (Text("gty") != "client_credentials" || v.TryGetProperty("acr", out _)) return Deny(); }
            else if (Text("gty") != "authorization_code" || Text("acr") != VerificationDecisionPolicy.RequiredAssurance) return Deny();
            var actor = new IdentityKey(profile.Issuer, Text("sub"));
            if (!Merchora.Domain.UserProfile.IsValidIdentity(actor.Issuer, actor.Subject) || profile.Purpose != SourceServicePurpose.Source && actor.Subject.StartsWith("service-account-", StringComparison.Ordinal)) return Deny();
            return new(session, actor, profile.Purpose, SourceStorageCodec.Hash(tokenId), certificate, authenticated, issued, expires);
        }
        catch { return Deny(); }
    }
}
