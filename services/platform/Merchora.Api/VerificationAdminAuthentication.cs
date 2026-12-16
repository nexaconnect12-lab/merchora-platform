using System.Text.Json;
using Merchora.Application;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Merchora.Api;

public sealed record VerificationAdminSettings(string Issuer, string PublicIssuer, string Client)
{
    public const string Scheme = "VerificationAdmin", Policy = "VerificationAdminRead", Audience = "merchora-admin-api";
    public static VerificationAdminSettings? Read(IConfiguration configuration, IHostEnvironment environment)
    {
        if (!configuration.GetValue<bool>("VerificationAdministration:Enabled")) return null;
        // Activation beyond the isolated test host is a separately reviewed slice.
        if (!environment.IsEnvironment("VerificationTesting")) throw new InvalidOperationException("Administrator reads require the isolated verification test environment.");
        var settings = new VerificationAdminSettings(configuration["VerificationAdministration:Authority"] ?? "",
            configuration["Identity:Authority"] ?? "", configuration["VerificationAdministration:Client"] ?? "");
        _ = new VerificationDecisionPolicy(settings.Issuer, settings.PublicIssuer, Audience, settings.Client, VerificationReasonCatalog.Empty);
        return settings;
    }
}

public static class VerificationAdminAuthentication
{
    public static void Configure(JwtBearerOptions options, VerificationAdminSettings settings)
    {
        options.Authority = settings.Issuer; options.Audience = VerificationAdminSettings.Audience;
        options.RequireHttpsMetadata = true; options.MapInboundClaims = false; options.SaveToken = false; options.IncludeErrorDetails = false;
        options.BackchannelHttpHandler = new VerificationAdminDocuments(settings.Issuer, new HttpClientHandler { AllowAutoRedirect = false });
        options.BackchannelTimeout = TimeSpan.FromSeconds(5);
        options.TokenHandlers.Clear(); options.TokenHandlers.Add(new JsonWebTokenHandler { MaximumTokenSizeInBytes = 32768, MapInboundClaims = false });
        options.TokenValidationParameters.ValidIssuer = settings.Issuer;
        options.TokenValidationParameters.ValidAlgorithms = [SecurityAlgorithms.RsaSha256];
        options.TokenValidationParameters.RequireSignedTokens = true; options.TokenValidationParameters.ValidateIssuerSigningKey = true;
        options.TokenValidationParameters.IncludeTokenOnFailedValidation = false; options.TokenValidationParameters.LogTokenId = false;
        options.TokenValidationParameters.LogValidationExceptions = false;
        options.TokenValidationParameters.ClockSkew = TimeSpan.FromSeconds(30);
        options.TokenValidationParameters.AuthenticationType = VerificationAdminSettings.Scheme;
        options.TokenValidationParameters.IssuerValidator = (issuer, _, _) => issuer == settings.Issuer ? issuer : throw new SecurityTokenInvalidIssuerException("Invalid administrator issuer.");
        options.Events = new()
        {
            OnMessageReceived = context =>
            {
                var header = context.Request.Headers.Authorization;
                if (header.Count > 1 || header.ToString().Length > 32775) context.Fail("Invalid administrator token.");
                return Task.CompletedTask;
            },
            OnTokenValidated = context =>
            {
                if (context.SecurityToken is not JsonWebToken jwt || !TryRead(jwt, settings, context.HttpContext.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow(), out var authentication))
                    context.Fail("Invalid administrator authentication.");
                else context.HttpContext.Items[typeof(VerificationAuthentication)] = authentication;
                return Task.CompletedTask;
            }
        };
    }

    // Called only AFTER JwtBearer signature/issuer/audience/lifetime validation.
    private static bool TryRead(JsonWebToken token, VerificationAdminSettings settings, DateTimeOffset now, out VerificationAuthentication? authentication)
    {
        authentication = null;
        try
        {
            using var header = JsonDocument.Parse(Base64UrlEncoder.DecodeBytes(token.EncodedHeader), new() { MaxDepth = 16 });
            using var body = JsonDocument.Parse(Base64UrlEncoder.DecodeBytes(token.EncodedPayload), new() { MaxDepth = 16 });
            if (!Unique(header.RootElement) || !Unique(body.RootElement)) return false;
            var value = body.RootElement;
            if (Text(header.RootElement, "alg") != "RS256" || Text(header.RootElement, "typ") != "JWT" || Text(value, "typ") != "Bearer" ||
                Text(value, "iss") != settings.Issuer || Text(value, "azp") != settings.Client || Text(value, "acr") != VerificationDecisionPolicy.RequiredAssurance ||
                string.IsNullOrWhiteSpace(Text(value, "sid")) || !(Text(value, "scope") ?? "").Split(' ').Contains("openid", StringComparer.Ordinal)) return false;
            var actor = new IdentityKey(Text(value, "iss")!, Text(value, "sub") ?? "");
            if (!Merchora.Domain.UserProfile.IsValidIdentity(actor.Issuer, actor.Subject)) return false;
            var authenticated = Time(value, "auth_time"); var issued = Time(value, "iat"); var expires = Time(value, "exp");
            if (authenticated is null || issued is null || expires is null || issued - now > VerificationDecisionPolicy.ClockTolerance || expires <= issued ||
                expires - issued > VerificationDecisionPolicy.TokenLifetime || now - expires > VerificationDecisionPolicy.ClockTolerance ||
                authenticated - now > VerificationDecisionPolicy.ClockTolerance || authenticated - issued > VerificationDecisionPolicy.ClockTolerance ||
                now - authenticated > VerificationDecisionPolicy.AuthenticationLifetime + VerificationDecisionPolicy.ClockTolerance) return false;
            // Only this API client's signed roles count; arbitrary realm roles never confer access.
            if (!value.TryGetProperty("resource_access", out var resources) || resources.ValueKind != JsonValueKind.Object ||
                !resources.TryGetProperty(VerificationAdminSettings.Audience, out var client) || client.ValueKind != JsonValueKind.Object ||
                !client.TryGetProperty("roles", out var roles) || roles.ValueKind != JsonValueKind.Array || roles.GetArrayLength() > 32) return false;
            var permissions = VerificationPermission.None; var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var role in roles.EnumerateArray())
            {
                if (role.ValueKind != JsonValueKind.String || role.GetString() is not { Length: > 0 and <= 100 } name || !seen.Add(name)) return false;
                permissions |= name switch { "verification.read" => VerificationPermission.Read, "verification.decide" => VerificationPermission.Decide,
                    "verification.suspend" => VerificationPermission.Suspend, "verification.reopen" => VerificationPermission.Reopen, _ => VerificationPermission.None };
            }
            if (!permissions.HasFlag(VerificationPermission.Read)) return false;
            authentication = new(actor, VerificationAdminSettings.Audience, settings.Client, VerificationDecisionPolicy.RequiredAssurance,
                authenticated, issued, expires, true, true, permissions);
            return true;
        }
        catch (Exception error) when (error is JsonException or FormatException or ArgumentException or InvalidOperationException or OverflowException) { return false; }
    }

    private static string? Text(JsonElement value, string name) => value.TryGetProperty(name, out var item) && item.ValueKind == JsonValueKind.String ? item.GetString() : null;
    private static DateTimeOffset? Time(JsonElement value, string name) => value.TryGetProperty(name, out var item) && item.ValueKind == JsonValueKind.Number && item.TryGetInt64(out var seconds)
        ? DateTimeOffset.FromUnixTimeSeconds(seconds) : null;
    private static bool Unique(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in value.EnumerateObject()) if (!names.Add(property.Name) || !Unique(property.Value)) return false;
        }
        else if (value.ValueKind == JsonValueKind.Array) foreach (var item in value.EnumerateArray()) if (!Unique(item)) return false;
        return true;
    }
}

public sealed class VerificationAdminDocuments(string issuer, HttpMessageHandler inner) : DelegatingHandler(inner)
{
    private readonly string metadata = new Uri(issuer + "/.well-known/openid-configuration").AbsoluteUri;
    private readonly string keys = new Uri(issuer + "/protocol/openid-connect/certs").AbsoluteUri;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri?.AbsoluteUri;
        if (request.Method != HttpMethod.Get || (uri != metadata && uri != keys))
            throw new HttpRequestException("Administrator identity document scope denied.");
        return base.SendAsync(request, cancellationToken);
    }
}
