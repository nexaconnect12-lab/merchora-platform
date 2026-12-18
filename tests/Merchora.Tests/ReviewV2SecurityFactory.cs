using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Merchora.Api;
using Merchora.Application;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Merchora.Tests;

public sealed class ReviewV2SecurityFactory : WebApplicationFactory<Program>
{
    private readonly RSA signer = RSA.Create(2048);
    private readonly string root, password = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
    private readonly X509Certificate2 server, service;
    private readonly string reader;
    private readonly string? writer, proofKey;
    private readonly Guid scope;
    public string Id { get; }
    public string? IssuerOverride { get; init; }
    public string? PublicIssuerOverride { get; init; }
    public byte[]? FixtureCa { get; init; }
    public string Issuer => IssuerOverride ?? "https://localhost:12345/realms/merchora-review-admin-" + Id;
    public string PublicIssuer => PublicIssuerOverride ?? "https://localhost:12345/realms/merchora-review-public-" + Id;
    public IReadOnlyDictionary<string, string> Extra { get; init; } = new Dictionary<string, string>();
    public ReviewV2SecurityFactory(string id, Guid scope, string reader, string? writer, byte[] proofKey)
    {
        Id = id; this.scope = scope; this.reader = reader; this.writer = writer; this.proofKey = writer is null ? null : Convert.ToHexStringLower(proofKey);
        root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "merchora-review-security-" + id));
        if (Directory.Exists(root)) throw new InvalidOperationException("Fresh certificate directory required.");
        server = Certificate("merchora-review-security-api-" + id, false); service = Certificate("merchora-review-security-svc-" + id, true);
        try
        {
            Directory.CreateDirectory(root); File.WriteAllText(Path.Combine(root, "owner"), id); File.WriteAllBytes(Path.Combine(root, "server.pfx"), server.Export(X509ContentType.Pfx, password));
            UseKestrel();
        }
        catch { Cleanup(); server.Dispose(); service.Dispose(); signer.Dispose(); throw; }
    }
    private RsaSecurityKey Key => new(signer) { KeyId = "generated-security-test-key" };
    public static X509Certificate2 Certificate(string name, bool client)
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=" + name, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { new(client ? "1.3.6.1.5.5.7.3.2" : "1.3.6.1.5.5.7.3.1") }, true));
        if (!client) { var san = new SubjectAlternativeNameBuilder(); san.AddDnsName("localhost"); san.AddIpAddress(IPAddress.Loopback); request.CertificateExtensions.Add(san.Build()); }
        using var cert = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(15));
        return X509CertificateLoader.LoadPkcs12(cert.Export(X509ContentType.Pfx), null,
            (OperatingSystem.IsWindows() ? X509KeyStorageFlags.UserKeySet : X509KeyStorageFlags.EphemeralKeySet) | X509KeyStorageFlags.Exportable);
    }
    public string Token(string subject = "fixture-operator", Dictionary<string, object?>? changes = null)
    {
        if (FixtureCa is not null) throw new InvalidOperationException("Genuine provider mode cannot mint fixture tokens.");
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds(); var p = ReviewV2SecuritySettings.Profile;
        var payload = new Dictionary<string, object?> { ["iss"] = Issuer, ["sub"] = subject, ["aud"] = p.Audience, ["azp"] = p.Client, ["typ"] = "Bearer", ["scope"] = "openid",
            ["acr"] = VerificationDecisionPolicy.RequiredAssurance, ["sid"] = "provider/" + subject, ["auth_time"] = now - 1, ["iat"] = now, ["exp"] = now + 120,
            ["resource_access"] = Roles("review.enrollment.manage", "review.enrollment.approve", "review.authority.deny") };
        if (changes is not null) foreach (var item in changes) payload[item.Key] = item.Value;
        return Sign(JsonSerializer.Serialize(payload));
    }
    public static object Roles(params string[] roles) => new Dictionary<string, object> { [ReviewV2SecuritySettings.Profile.Audience] = new { roles } };
    public string Sign(string body) => FixtureCa is not null ? throw new InvalidOperationException("Genuine provider mode cannot sign tokens.") :
        new JsonWebTokenHandler().CreateToken(body, new SigningCredentials(Key, SecurityAlgorithms.RsaSha256));
    public string ExportOwnedService(string password)
    {
        if (password.Length != 64 || !password.All(char.IsAsciiHexDigit)) throw new ArgumentException("Generated fixture password required.");
        var file = Path.Combine(root, "service.pfx"); if (File.Exists(file)) throw new InvalidOperationException("Fresh private export required.");
        File.WriteAllBytes(file, service.Export(X509ContentType.Pfx, password)); return file;
    }
    public string ServerCertificate => Convert.ToBase64String(server.RawData);
    internal Dictionary<string,string> CandidateProfile(string origin,string connection,string secret,byte[] ca) => new() {
        ["ReviewV2:CandidateBrokerEnabled"]="true",["ReviewV2:FixtureId"]=Id,["ReviewV2:ScopeId"]=scope.ToString(),["ReviewV2:Authority"]=Issuer,["Identity:Authority"]=PublicIssuer,
        ["ReviewV2:Client"]=ReviewV2SecuritySettings.Profile.Client,["ConnectionStrings:ReviewV2SecurityReads"]=reader,["ConnectionStrings:ReviewV2CandidateBroker"]=connection,
        ["ReviewV2:SecurityServiceCertificateSha256"]=service.GetCertHashString(HashAlgorithmName.SHA256).ToLowerInvariant(),["ReviewV2:SecurityCertificatePath"]=Path.Combine(root,"server.pfx"),
        ["ReviewV2:SecurityCertificatePassword"]=password,["ReviewV2:SecurityPort"]="0",["ReviewV2:CandidateOrigin"]=origin,["ReviewV2:CandidateSecret"]=secret,
        ["ReviewV2:CandidateProofKey"]=proofKey!,["ReviewV2:CandidateStateKey"]=Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)),["ReviewV2:CandidateCa"]=Convert.ToBase64String(ca) };
    public HttpClient PrivateClient(bool certificate = true, X509Certificate2? different = null)
    {
        var address = Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        var handler = new HttpClientHandler { AllowAutoRedirect = false, ClientCertificateOptions = ClientCertificateOption.Manual,
            ServerCertificateCustomValidationCallback = (_, cert, _, errors) => cert is not null && (errors & SslPolicyErrors.RemoteCertificateNameMismatch) == 0 &&
                CryptographicOperations.FixedTimeEquals(cert.GetCertHash(HashAlgorithmName.SHA256), server.GetCertHash(HashAlgorithmName.SHA256)) };
        if (certificate) handler.ClientCertificates.Add(different ?? service);
        return new(handler) { BaseAddress = new Uri(address), Timeout = TimeSpan.FromSeconds(15) };
    }
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("VerificationTesting"); builder.UseContentRoot(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../services/platform/Merchora.Api")));
        var settings = new Dictionary<string, string> { ["ReviewV2:SecurityEnabled"] = "true", ["ReviewV2:FixtureId"] = Id, ["ReviewV2:ScopeId"] = scope.ToString(),
            ["ReviewV2:Authority"] = Issuer, ["Identity:Authority"] = PublicIssuer, ["ReviewV2:Client"] = ReviewV2SecuritySettings.Profile.Client,
            ["ConnectionStrings:ReviewV2SecurityReads"] = reader, ["ReviewV2:SecurityServiceCertificateSha256"] = service.GetCertHashString(HashAlgorithmName.SHA256).ToLowerInvariant(),
            ["ReviewV2:SecurityCertificatePath"] = Path.Combine(root, "server.pfx"), ["ReviewV2:SecurityCertificatePassword"] = password, ["ReviewV2:SecurityPort"] = "0" };
        if (writer is not null) { settings["ReviewV2:SecurityTransitionsEnabled"] = "true"; settings["ConnectionStrings:ReviewV2Lifecycle"] = writer; settings["ReviewV2:SecurityProofKey"] = proofKey!; }
        foreach (var (key, value) in settings.Concat(Extra)) builder.UseSetting(key, value);
        builder.ConfigureLogging(log => log.ClearProviders());
        builder.ConfigureServices(services => services.Configure<JwtBearerOptions>(ReviewV2SecuritySettings.Profile.Scheme, options =>
        {
            if (FixtureCa is null) { options.Authority = null; options.Configuration = new OpenIdConnectConfiguration { Issuer = Issuer }; options.Configuration.SigningKeys.Add(Key); }
            else options.BackchannelHttpHandler = new VerificationAdminDocuments(Issuer, new HttpClientHandler { AllowAutoRedirect = false,
                ServerCertificateCustomValidationCallback = (request, certificate, _, errors) => {
                    if (request.RequestUri?.GetLeftPart(UriPartial.Authority) != new Uri(Issuer).GetLeftPart(UriPartial.Authority) || certificate is null ||
                        (errors & SslPolicyErrors.RemoteCertificateNameMismatch) != 0) return false;
                    using var chain = new X509Chain(); using var ca = X509CertificateLoader.LoadCertificate(FixtureCa);
                    chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust; chain.ChainPolicy.CustomTrustStore.Add(ca);
                    chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck; return chain.Build(certificate);
                } });
        }));
    }
    public override async ValueTask DisposeAsync()
    {
        try { await base.DisposeAsync(); }
        finally { signer.Dispose(); server.Dispose(); service.Dispose(); Cleanup(); }
    }
    private void Cleanup()
    {
        if (!Directory.Exists(root)) return;
        if (Path.GetFullPath(root) != Path.GetFullPath(Path.Combine(Path.GetTempPath(), "merchora-review-security-" + Id)) ||
            (File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0 || File.ReadAllText(Path.Combine(root, "owner")) != Id) throw new InvalidOperationException("Certificate ownership refused.");
        File.Delete(Path.Combine(root, "service.pfx")); File.Delete(Path.Combine(root, "server.pfx")); File.Delete(Path.Combine(root, "owner")); Directory.Delete(root, false);
    }
}
