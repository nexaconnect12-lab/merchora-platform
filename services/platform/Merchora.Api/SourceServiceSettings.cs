using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Text.RegularExpressions;
using Merchora.Infrastructure;
using Npgsql;

namespace Merchora.Api;

public sealed record SourceServiceJwtProfile(SourceServicePurpose Purpose, string Issuer, string Audience, string Client,
    string KeyId, string PublicKey, string CertificateSha256, bool ProviderIssued = false);
public sealed record SourceServiceSettings(string FixtureId, ImmutableArray<Guid> Scopes,
    ImmutableArray<SourceServiceJwtProfile> Profiles, ImmutableArray<GeneratedSourceProfile> Sources,
    string Root, string CertificatePassword, string SourceClientPassword, string Key, int Port,
    IReadOnlyDictionary<SourceStorageRole, string> Connections)
{
    public override string ToString() => nameof(SourceServiceSettings);
    public static string Audience(SourceServicePurpose purpose) => "merchora-source-" + purpose.ToString().ToLowerInvariant() + "-api";
    public static string Client(SourceServicePurpose purpose) => "merchora-source-" + purpose.ToString().ToLowerInvariant() + "-client";
    public static readonly SourceStorageRole[] Roles = [SourceStorageRole.Authentication, SourceStorageRole.Acquisition, SourceStorageRole.Admission, SourceStorageRole.Withdrawal];
    public static SourceServiceSettings? Read(IConfiguration config, IHostEnvironment environment)
    {
        var section = config.GetSection("SourceService");
        if (!section.GetValue<bool>("Enabled"))
        {
            if (section.GetChildren().Any(x => x.Key != "Enabled") || config.GetSection("ConnectionStrings").GetChildren().Any(x => x.Key.StartsWith("SourceService", StringComparison.Ordinal)))
                throw new InvalidOperationException("Dangling source service configuration.");
            return null;
        }
        try
        {
            var id = section["FixtureId"] ?? "";
            if (!environment.IsEnvironment("SourceTesting") || !Regex.IsMatch(id, "^[a-f0-9]{32}$") || config.GetSection("Kestrel:Endpoints").GetChildren().Any() ||
                !string.IsNullOrEmpty(config["urls"]) || config.GetSection("ReviewV2").GetChildren().Any() ||
                config.GetSection("VerificationAdministration").GetChildren().Any() || config.GetSection("VerificationCommands").GetChildren().Any()) throw new InvalidOperationException();
            var options = new JsonSerializerOptions { UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow };
            var scopes = JsonSerializer.Deserialize<ImmutableArray<Guid>>(section["Scopes"] ?? "", options);
            var profiles = JsonSerializer.Deserialize<ImmutableArray<SourceServiceJwtProfile>>(section["Profiles"] ?? "", options);
            var sources = JsonSerializer.Deserialize<ImmutableArray<GeneratedSourceProfile>>(section["Sources"] ?? "", options);
            if (scopes.IsDefaultOrEmpty || scopes.Length > 32 || scopes.Contains(Guid.Empty) || scopes.Distinct().Count() != scopes.Length ||
                profiles.Length != 4 || profiles.Select(p => p.Purpose).Distinct().Count() != 4 || profiles.Any(p => !Enum.IsDefined(p.Purpose)) ||
                profiles.Select(p => SourceAcquisitionWire.KeyDigest(p.PublicKey)).Distinct().Count() != 4 || profiles.Select(p => p.ProviderIssued).Distinct().Count()!=1 || profiles.Select(p => p.CertificateSha256).Distinct().Count() != 4) throw new InvalidOperationException();
            foreach (var p in profiles)
            {
                if (!Uri.TryCreate(p.Issuer, UriKind.Absolute, out var u) || u.Scheme != "https" || u.Host != "localhost" || u.Port <= 1024 ||
                    p.Issuer != u.GetLeftPart(UriPartial.Authority) + "/realms/merchora-source-" + p.Purpose.ToString().ToLowerInvariant() + "-" + id ||
                    p.Audience != Audience(p.Purpose) || p.Client != Client(p.Purpose) || (p.ProviderIssued ? p.KeyId.Length is <1 or >200 || p.KeyId.Any(c=>!char.IsAsciiLetterOrDigit(c)&&c!='-'&&c!='_') : p.KeyId != "generated-source-service-" + p.Purpose.ToString().ToLowerInvariant()) ||
                    !Merchora.Application.Sources.SourceAdmissionRules.Digest(p.CertificateSha256)) throw new InvalidOperationException();
                _ = SourceAcquisitionWire.KeyDigest(p.PublicKey);
            }
            var root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "merchora-source-service-" + id));
            if (!Directory.Exists(root) || (File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0 ||
                !File.Exists(Path.Combine(root, "owner")) || (File.GetAttributes(Path.Combine(root, "owner")) & FileAttributes.ReparsePoint) != 0 || File.ReadAllText(Path.Combine(root, "owner")) != id) throw new InvalidOperationException();
            var password = section["CertificatePassword"] ?? ""; var sourcePassword = section["SourceClientPassword"] ?? ""; var key = section["Key"] ?? "";
            if (new[] { password, sourcePassword, key }.Any(x => !Merchora.Application.Sources.SourceAdmissionRules.Digest(x)) ||
                new[] { password, sourcePassword, key }.Distinct().Count() != 3 || !int.TryParse(section["Port"], out var port) || port != 0 && port is not (> 1024 and <= 65535)) throw new InvalidOperationException();
            var connections = new Dictionary<SourceStorageRole, string>();
            foreach (var role in Roles)
            {
                var raw = config.GetConnectionString("SourceService" + role) ?? throw new InvalidOperationException();
                _ = new PostgresSourceStore(raw, role, scopes, new(Convert.FromHexString(key), "session"), TimeProvider.System);
                connections.Add(role, raw);
            }
            var dbs = connections.Values.Select(v => { var c = new NpgsqlConnectionStringBuilder(v); return (c.Host, c.Port, c.Database, c.SearchPath); }).Distinct();
            if (dbs.Count() != 1 || config.GetSection("ConnectionStrings").GetChildren().Any(x => !Roles.Any(r => x.Key == "SourceService" + r))) throw new InvalidOperationException();
            var settings = new SourceServiceSettings(id, scopes, profiles, sources, root, password, sourcePassword, key, port, connections);
            using var server = settings.Certificate("server", password); using var client = settings.Certificate("source-client", sourcePassword);
            if (!server.GetNameInfo(X509NameType.SimpleName, false).Equals("merchora-source-service-" + id, StringComparison.Ordinal) || !server.HasPrivateKey ||
                server.NotBefore.ToUniversalTime() > DateTime.UtcNow || DateTime.UtcNow >= server.NotAfter.ToUniversalTime()) throw new InvalidOperationException();
            using var network = new GeneratedSourceNetwork(sources, client);
            return settings;
        }
        catch { throw new InvalidOperationException("Only the isolated owned source service profile is supported."); }
    }
    public X509Certificate2 Certificate(string name, string password)
    {
        var file = Path.Combine(Root, name + ".pfx");
        if (!File.Exists(file) || (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0 || new FileInfo(file).Length is < 1 or > 16384) throw new InvalidOperationException("Owned certificate required.");
        return X509CertificateLoader.LoadPkcs12FromFile(file, password, OperatingSystem.IsWindows() ? X509KeyStorageFlags.UserKeySet : X509KeyStorageFlags.EphemeralKeySet);
    }
    public bool Peer(X509Certificate2? peer, SourceServicePurpose? purpose = null) => peer is not null && peer.NotBefore.ToUniversalTime() <= DateTime.UtcNow && DateTime.UtcNow < peer.NotAfter.ToUniversalTime() &&
        peer.Extensions.OfType<X509EnhancedKeyUsageExtension>().Any(e => e.EnhancedKeyUsages.Cast<Oid>().Any(o => o.Value == "1.3.6.1.5.5.7.3.2")) &&
        Profiles.Any(p => (purpose is null || p.Purpose == purpose) && p.CertificateSha256 == peer.GetCertHashString(HashAlgorithmName.SHA256).ToLowerInvariant());
}
