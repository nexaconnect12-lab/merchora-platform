using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Merchora.Api;

public static class ReviewV2Authentication
{
    public static void Configure(JwtBearerOptions options, ReviewV2Settings settings)
        => ConfigureProfile(options, settings.Issuer, ReviewV2Settings.Profile, ReviewV2Purpose.BusinessReview);
    public static void ConfigureSecurity(JwtBearerOptions options, ReviewV2SecuritySettings settings)
        => ConfigureProfile(options, settings.Issuer, ReviewV2SecuritySettings.Profile, ReviewV2Purpose.SecurityManagement);
    private static void ConfigureProfile(JwtBearerOptions options, string issuer, ReviewV2Profile profile, ReviewV2Purpose purpose)
    {
        options.Authority = issuer; options.Audience = profile.Audience; options.RequireHttpsMetadata = true;
        options.MapInboundClaims = false; options.SaveToken = false; options.IncludeErrorDetails = false;
        options.BackchannelHttpHandler = new VerificationAdminDocuments(issuer, new HttpClientHandler { AllowAutoRedirect = false }); options.BackchannelTimeout = TimeSpan.FromSeconds(5);
        options.TokenHandlers.Clear(); options.TokenHandlers.Add(new JsonWebTokenHandler { MaximumTokenSizeInBytes = 32768, MapInboundClaims = false });
        options.TokenValidationParameters = new() { ValidIssuer = issuer, ValidAudience = profile.Audience, ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            RequireSignedTokens = true, ValidateIssuerSigningKey = true, ValidateIssuer = true, ValidateAudience = true, ValidateLifetime = true, RequireExpirationTime = true,
            IncludeTokenOnFailedValidation = false, LogTokenId = false, LogValidationExceptions = false, ClockSkew = VerificationDecisionPolicy.ClockTolerance, AuthenticationType = profile.Scheme,
            IssuerValidator = (value, _, _) => value == issuer ? value : throw new SecurityTokenInvalidIssuerException("Invalid review issuer.") };
        options.Events = new()
        {
            OnMessageReceived = context =>
            {
                if (context.Request.Headers.Authorization.Count > 1 || context.Request.Headers.Authorization.ToString().Length > 32775) context.Fail("Invalid review token.");
                return Task.CompletedTask;
            },
            OnTokenValidated = context =>
            {
                if (context.SecurityToken is not JsonWebToken token || !TryRead(token, issuer, profile, purpose, context.HttpContext.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow(), out var caller))
                    context.Fail("Invalid review authentication.");
                else context.HttpContext.Items[typeof(ReviewV2CallerFacts)] = caller;
                return Task.CompletedTask;
            }
        };
    }
    // Signature/issuer/audience/lifetime validation MUST precede this stricter purpose and role parser.
    private static bool TryRead(JsonWebToken token, string issuer, ReviewV2Profile profile, ReviewV2Purpose purpose, DateTimeOffset now, out ReviewV2CallerFacts? caller)
    {
        caller = null;
        try
        {
            var headerBytes = Base64UrlEncoder.DecodeBytes(token.EncodedHeader); var bodyBytes = Base64UrlEncoder.DecodeBytes(token.EncodedPayload);
            if (!Unambiguous(headerBytes) || !Unambiguous(bodyBytes)) return false;
            using var header = JsonDocument.Parse(headerBytes, new() { MaxDepth = 16 }); using var body = JsonDocument.Parse(bodyBytes, new() { MaxDepth = 16 });
            var value = body.RootElement;
            if (Text(header.RootElement, "alg") != "RS256" || Text(header.RootElement, "typ") != "JWT" || Text(value, "typ") != "Bearer" ||
                Text(value, "iss") != issuer || Text(value, "azp") != profile.Client || Text(value, "acr") != VerificationDecisionPolicy.RequiredAssurance ||
                Text(value, "sid") is not { Length: > 0 and <= 200 } sid || sid.Any(char.IsControl) || string.IsNullOrWhiteSpace(sid) ||
                Text(value, "scope") is not { Length: > 0 and <= 2048 } scope || !scope.Split(' ').Contains("openid", StringComparer.Ordinal) ||
                Text(value, "gty") is "client_credentials" or "password" || !Audience(value, profile.Audience)) return false;
            var actor = new IdentityKey(issuer, Text(value, "sub") ?? "");
            if (!Merchora.Domain.UserProfile.IsValidIdentity(actor.Issuer, actor.Subject) || actor.Subject.StartsWith("service-account-", StringComparison.Ordinal)) return false;
            if (!value.TryGetProperty("resource_access", out var resources) || resources.ValueKind != JsonValueKind.Object ||
                !resources.TryGetProperty(profile.Audience, out var client) || client.ValueKind != JsonValueKind.Object ||
                !client.TryGetProperty("roles", out var roles) || roles.ValueKind != JsonValueKind.Array || roles.GetArrayLength() > 32 ||
                roles.EnumerateArray().Any(x => x.ValueKind != JsonValueKind.String) || !ReviewV2RoleMapping.TryMap(purpose, roles.EnumerateArray().Select(x => x.GetString()!), out var mapped)) return false;
            var authenticated = Time(value, "auth_time"); var issued = Time(value, "iat"); var expires = Time(value, "exp");
            if (authenticated is null || issued is null || expires is null || issued - now > VerificationDecisionPolicy.ClockTolerance || expires <= issued ||
                expires - issued > VerificationDecisionPolicy.TokenLifetime || now - expires > VerificationDecisionPolicy.ClockTolerance ||
                authenticated - now > VerificationDecisionPolicy.ClockTolerance || authenticated - issued > VerificationDecisionPolicy.ClockTolerance ||
                now - authenticated > VerificationDecisionPolicy.AuthenticationLifetime + VerificationDecisionPolicy.ClockTolerance) return false;
            caller = new(actor, purpose, profile.Client, profile.Audience, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sid))),
                VerificationDecisionPolicy.RequiredAssurance, authenticated.Value, issued.Value, expires.Value, mapped!);
            return true;
        }
        catch (Exception error) when (error is JsonException or FormatException or ArgumentException or InvalidOperationException or OverflowException) { return false; }
    }
    private static bool Audience(JsonElement value, string expected) => value.TryGetProperty("aud", out var aud) &&
        (aud.ValueKind == JsonValueKind.String && aud.GetString() == expected || aud.ValueKind == JsonValueKind.Array && aud.GetArrayLength() == 1 && aud[0].ValueKind == JsonValueKind.String && aud[0].GetString() == expected);
    private static string? Text(JsonElement value, string name) => value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var field) && field.ValueKind == JsonValueKind.String ? field.GetString() : null;
    private static DateTimeOffset? Time(JsonElement value, string name) => value.TryGetProperty(name, out var field) && field.ValueKind == JsonValueKind.Number && field.TryGetInt64(out var seconds) ? DateTimeOffset.FromUnixTimeSeconds(seconds) : null;
    internal static bool Unambiguous(byte[] bytes)
    {
        _ = new UTF8Encoding(false, true).GetCharCount(bytes);
        var reader = new Utf8JsonReader(bytes, new JsonReaderOptions { MaxDepth = 16 }); var names = new Stack<HashSet<string>>();
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.StartObject) names.Push(new(StringComparer.Ordinal));
            else if (reader.TokenType == JsonTokenType.EndObject) names.Pop();
            else if (reader.TokenType == JsonTokenType.PropertyName && (reader.ValueIsEscaped || !names.Peek().Add(reader.GetString()!))) return false;
        }
        return true;
    }
}
