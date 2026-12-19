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
    public static async Task<SourceServiceCredential?> Authenticate(string token, SourceServiceSettings settings, string certificate, DateTimeOffset now)
    {
        try
        {
            if (token.Length is < 20 or > 16384) return null;
            var handler = new JsonWebTokenHandler { MaximumTokenSizeInBytes = 16384, MapInboundClaims = false };
            var parsed = handler.ReadJsonWebToken(token);
            var header = Base64UrlEncoder.DecodeBytes(parsed.EncodedHeader); var body = Base64UrlEncoder.DecodeBytes(parsed.EncodedPayload);
            if (!ReviewV2Authentication.Unambiguous(header) || !ReviewV2Authentication.Unambiguous(body)) return null;
            using var h = JsonDocument.Parse(header); using var b = JsonDocument.Parse(body);
            var v = b.RootElement;
            if (h.RootElement.EnumerateObject().Any(p => p.Name is not ("alg" or "typ" or "kid")) ||
                v.EnumerateObject().Any(p => p.Name is not ("iss" or "sub" or "aud" or "azp" or "typ" or "purpose" or "role" or "sid" or "jti" or "iat" or "exp" or "auth_time" or "acr" or "gty" or "cnf"))) return null;
            string Text(string name) => v.GetProperty(name).GetString() ?? throw new JsonException();
            var profile = settings.Profiles.SingleOrDefault(p => p.Issuer == Text("iss") && p.Purpose.ToString() == Text("purpose"));
            if (profile is null || Text("aud") != profile.Audience || Text("azp") != profile.Client || Text("role") != "source." + profile.Purpose.ToString().ToLowerInvariant() ||
                Text("typ") != "Bearer" || h.RootElement.GetProperty("alg").GetString() != "RS256" || h.RootElement.GetProperty("typ").GetString() != "JWT" ||
                h.RootElement.GetProperty("kid").GetString() != profile.KeyId || certificate != profile.CertificateSha256 ||
                v.GetProperty("cnf").EnumerateObject().Count() != 1 || v.GetProperty("cnf").GetProperty("x5t#S256").GetString() != Base64UrlEncoder.Encode(Convert.FromHexString(certificate))) return null;
            using var rsa = RSA.Create(); rsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(profile.PublicKey), out _);
            var result = await handler.ValidateTokenAsync(token, new TokenValidationParameters
            {
                ValidIssuer = profile.Issuer, ValidAudience = profile.Audience, IssuerSigningKey = new RsaSecurityKey(rsa) { KeyId = profile.KeyId, CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = false } },
                ValidateIssuerSigningKey = true, ValidateIssuer = true, ValidateAudience = true, RequireSignedTokens = true,
                ValidAlgorithms = [SecurityAlgorithms.RsaSha256], RequireExpirationTime = true, ValidateLifetime = true, ClockSkew = TimeSpan.Zero,
                IncludeTokenOnFailedValidation = false, LogTokenId = false, LogValidationExceptions = false,
                LifetimeValidator = (_, expires, _, _) => expires is not null && now.UtcDateTime < expires.Value
            });
            if (!result.IsValid) return null;
            var sessionText = Text("sid"); var tokenId = Text("jti");
            if (!Guid.TryParseExact(sessionText, "D", out var session) || session == Guid.Empty || session.ToString("D") != sessionText ||
                !Guid.TryParseExact(tokenId, "D", out var jti) || jti == Guid.Empty || jti.ToString("D") != tokenId) return null;
            long Seconds(string name) { var field = v.GetProperty(name); if (field.ValueKind != JsonValueKind.Number || !field.TryGetInt64(out var n) || field.GetRawText() != n.ToString(System.Globalization.CultureInfo.InvariantCulture)) throw new JsonException(); return n; }
            var issued = DateTimeOffset.FromUnixTimeSeconds(Seconds("iat")); var expires = DateTimeOffset.FromUnixTimeSeconds(Seconds("exp"));
            var authenticated = DateTimeOffset.FromUnixTimeSeconds(Seconds("auth_time"));
            if (issued > now || now >= expires || expires <= issued || expires - issued > TimeSpan.FromSeconds(120) || authenticated > issued || now - authenticated > TimeSpan.FromMinutes(5)) return null;
            if (profile.Purpose == SourceServicePurpose.Source)
            { if (Text("gty") != "client_credentials" || v.TryGetProperty("acr", out _)) return null; }
            else if (Text("gty") != "authorization_code" || Text("acr") != VerificationDecisionPolicy.RequiredAssurance) return null;
            var actor = new IdentityKey(profile.Issuer, Text("sub"));
            if (!Merchora.Domain.UserProfile.IsValidIdentity(actor.Issuer, actor.Subject) || profile.Purpose != SourceServicePurpose.Source && actor.Subject.StartsWith("service-account-", StringComparison.Ordinal)) return null;
            return new(session, actor, profile.Purpose, SourceStorageCodec.Hash(tokenId), certificate, authenticated, issued, expires);
        }
        catch { return null; }
    }
}
