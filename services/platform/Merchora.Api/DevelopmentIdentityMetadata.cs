namespace Merchora.Api;

/// <summary>Explicit loopback backchannel behind the local HTTPS identity frontend.</summary>
public static class DevelopmentIdentityMetadata
{
    public static string? Address(IConfiguration configuration, IHostEnvironment environment)
    {
        var value = configuration["Identity:DevelopmentMetadataAddress"];
        if (string.IsNullOrEmpty(value)) return null;
        if (!environment.IsDevelopment() ||
            !Uri.TryCreate(configuration["Identity:Authority"], UriKind.Absolute, out var issuer) ||
            issuer.Scheme != "https" || issuer.Host != "localhost" || issuer.UserInfo.Length != 0 ||
            issuer.Query.Length != 0 || issuer.Fragment.Length != 0 ||
            !System.Text.RegularExpressions.Regex.IsMatch(issuer.AbsolutePath, @"^/realms/[A-Za-z0-9_-]+$"))
            throw new InvalidOperationException("Development identity backchannel requires an HTTPS localhost issuer in Development.");
        var expected = "http://localhost:8080" + issuer.AbsolutePath + "/.well-known/openid-configuration";
        if (value != expected)
            throw new InvalidOperationException("Development identity backchannel must use the exact loopback realm metadata endpoint.");
        return value;
    }
}
