using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Merchora.Api;
using Merchora.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Merchora.Tests.Live;

namespace Merchora.Tests;

internal sealed class SourceServiceFactory : WebApplicationFactory<Program>
{
    private readonly string id, root;
    private readonly TimeProvider clock;
    private readonly Dictionary<string, string> configuration;
    private readonly X509Certificate2 server;
    private readonly Dictionary<SourceServicePurpose, X509Certificate2> clients = [];
    private readonly Dictionary<SourceServicePurpose, RSA> keys = [];
    private readonly SourceProviderNetworkInput? provider;
    internal readonly Dictionary<SourceServicePurpose, SourceServiceSession> Sessions = [];
    internal IReadOnlyDictionary<string, string>? Overrides { get; set; }
    internal static string Issuer(string id, SourceServicePurpose purpose) => "https://localhost:12345/realms/merchora-source-" + purpose.ToString().ToLowerInvariant() + "-" + id;
    internal SourceServiceFactory(string id, TimeProvider clock, IReadOnlyDictionary<SourceStorageRole, string> connections, byte[] key, GeneratedSourceFixture source, SourceProviderNetworkInput? provider=null)
    {
        this.provider=provider;
        this.id = id; this.clock = clock; root = Path.Combine(Path.GetTempPath(), "merchora-source-service-" + id);
        if (Directory.Exists(root)) throw new InvalidOperationException("Fresh owned source service directory required.");
        server = ReviewV2SecurityFactory.Certificate("merchora-source-service-" + id, false);
        var password = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)); var sourcePassword = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        try
        {
            Directory.CreateDirectory(root); File.WriteAllText(Path.Combine(root, "owner"), id);
            File.WriteAllBytes(Path.Combine(root, "server.pfx"), server.Export(X509ContentType.Pfx, password));
            File.WriteAllBytes(Path.Combine(root, "source-client.pfx"), source.Client.Export(X509ContentType.Pfx, sourcePassword));
            foreach (var purpose in Enum.GetValues<SourceServicePurpose>()) { if(provider is null){keys[purpose] = RSA.Create(2048); clients[purpose] = ReviewV2SecurityFactory.Certificate("merchora-source-caller-" + purpose + "-" + id, true);}else clients[purpose]=provider.Certificate(purpose); }
            var profiles = provider?.Profiles??keys.Select(k => new SourceServiceJwtProfile(k.Key, Issuer(id, k.Key), SourceServiceSettings.Audience(k.Key), SourceServiceSettings.Client(k.Key),
                "generated-source-service-" + k.Key.ToString().ToLowerInvariant(), Convert.ToBase64String(k.Value.ExportSubjectPublicKeyInfo()), clients[k.Key].GetCertHashString(HashAlgorithmName.SHA256).ToLowerInvariant())).ToArray();
            configuration = new() { ["SourceService:Enabled"] = "true", ["SourceService:FixtureId"] = id, ["SourceService:Scopes"] = JsonSerializer.Serialize(new[] { OfflineReviewEligibilityTests.G(1), OfflineReviewEligibilityTests.G(9) }),
                ["SourceService:Profiles"] = JsonSerializer.Serialize(profiles), ["SourceService:Sources"] = JsonSerializer.Serialize(new[] { source.IdentityProfile, source.ConsentProfile }),
                ["SourceService:CertificatePassword"] = password, ["SourceService:SourceClientPassword"] = sourcePassword, ["SourceService:Key"] = Convert.ToHexStringLower(key), ["SourceService:Port"] = "0" };
            foreach (var role in SourceServiceSettings.Roles) configuration["ConnectionStrings:SourceService" + role] = connections[role];
            UseKestrel();
        }
        catch { Cleanup(); server.Dispose(); foreach (var k in keys.Values) k.Dispose(); foreach (var c in clients.Values) c.Dispose(); throw; }
    }
    internal string OwnedRoot => root;
    internal SourceServicePurpose[] ClientProfiles => clients.Keys.ToArray();
    internal string CertificateHash(SourceServicePurpose purpose) => clients[purpose].GetCertHashString(HashAlgorithmName.SHA256).ToLowerInvariant();
    internal string Token(SourceServicePurpose purpose, Dictionary<string, object?>? changes = null)
    {
        if(provider is not null){if(changes is not null)throw new InvalidOperationException("Provider mode cannot mint or modify tokens.");return provider.Tokens[purpose.ToString()];}
        var s = Sessions[purpose]; var now = clock.GetUtcNow().ToUnixTimeSeconds();
        var payload = new Dictionary<string, object?> { ["iss"] = Issuer(id, purpose), ["sub"] = s.Caller.Actor.Subject,
            ["aud"] = SourceServiceSettings.Audience(purpose), ["azp"] = SourceServiceSettings.Client(purpose), ["typ"] = "Bearer", ["purpose"] = purpose.ToString(),
            ["role"] = "source." + purpose.ToString().ToLowerInvariant(), ["sid"] = s.Id.ToString("D"), ["jti"] = TokenId(purpose).ToString("D"),
            ["iat"] = now, ["exp"] = now + 120, ["auth_time"] = s.AuthenticatedAt.ToUnixTimeSeconds(),
            ["cnf"] = new Dictionary<string, string> { ["x5t#S256"] = Base64UrlEncoder.Encode(Convert.FromHexString(CertificateHash(purpose))) },
            ["gty"] = purpose == SourceServicePurpose.Source ? "client_credentials" : "authorization_code" };
        if (purpose != SourceServicePurpose.Source) payload["acr"] = Merchora.Application.VerificationDecisionPolicy.RequiredAssurance;
        if (changes is not null) foreach (var pair in changes) { if (pair.Value is null) payload.Remove(pair.Key); else payload[pair.Key] = pair.Value; }
        return new JsonWebTokenHandler().CreateToken(JsonSerializer.Serialize(payload), new SigningCredentials(new RsaSecurityKey(keys[purpose]) { KeyId = "generated-source-service-" + purpose.ToString().ToLowerInvariant() }, SecurityAlgorithms.RsaSha256));
    }
    internal Guid TokenId(SourceServicePurpose purpose) => new(Enumerable.Repeat((byte)((int)purpose + 1), 16).ToArray());
    internal string Origin=>Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
    internal string ServerCertificate=>Convert.ToBase64String(server.RawData);
    internal HttpClient Client(SourceServicePurpose purpose, bool certificate = true, SourceServicePurpose? other = null)
    {
        var address = Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        var handler = new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false, UseCookies = false, ClientCertificateOptions = ClientCertificateOption.Manual,
            ServerCertificateCustomValidationCallback = (_, cert, _, errors) => cert is not null && (errors & SslPolicyErrors.RemoteCertificateNameMismatch) == 0 && cert.GetCertHashString(HashAlgorithmName.SHA256) == server.GetCertHashString(HashAlgorithmName.SHA256) };
        if (certificate) handler.ClientCertificates.Add(clients[other ?? purpose]);
        var client = new HttpClient(handler) { BaseAddress = new(address), Timeout = TimeSpan.FromSeconds(25) };
        client.DefaultRequestHeaders.Authorization = new("Bearer", Token(purpose)); return client;
    }
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("SourceTesting");builder.UseContentRoot(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../services/platform/Merchora.Api"))); foreach (var pair in configuration) builder.UseSetting(pair.Key, pair.Value);
        if (Overrides is not null) foreach (var pair in Overrides) builder.UseSetting(pair.Key, pair.Value);
        builder.ConfigureServices(services => services.AddSingleton(clock));
    }
    public override async ValueTask DisposeAsync()
    {
        try { await base.DisposeAsync(); } finally { Cleanup(); server.Dispose(); foreach (var k in keys.Values) k.Dispose(); foreach (var c in clients.Values) c.Dispose(); }
    }
    private void Cleanup()
    {
        if (!Directory.Exists(root)) return;
        if (Path.GetFullPath(root) != Path.GetFullPath(Path.Combine(Path.GetTempPath(), "merchora-source-service-" + id)) ||
            (File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0 || File.ReadAllText(Path.Combine(root, "owner")) != id) throw new InvalidOperationException("Source service ownership refused.");
        foreach (var name in new[] { "server.pfx", "source-client.pfx", "owner" }) File.Delete(Path.Combine(root, name));
        Directory.Delete(root, false);
    }
}
