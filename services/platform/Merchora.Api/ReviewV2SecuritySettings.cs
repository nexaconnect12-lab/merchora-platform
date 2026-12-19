using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Infrastructure;
using Npgsql;

namespace Merchora.Api;

public sealed record ReviewV2SecuritySettings(string FixtureId, string Issuer, string PublicIssuer, Guid ScopeId, string Reader,
    string? Writer, string? ProofKey, string ServiceCertificateSha256, string CertificatePath, string CertificatePassword, int Port)
{
    public static readonly ReviewV2Profile Profile = ReviewV2Profile.For(ReviewV2Purpose.SecurityManagement);
    public string ServiceIdentity => "merchora-review-security-svc-" + FixtureId;
    public override string ToString() => nameof(ReviewV2SecuritySettings);
    public static ReviewV2SecuritySettings? Read(IConfiguration config, IHostEnvironment environment)
    {
        try
        {
            if (!config.GetValue<bool>("ReviewV2:SecurityEnabled"))
            {
                if(config.GetValue<bool>("ReviewV2:SecurityConfirmationEnabled")||config.GetValue<bool>("ReviewV2:SecurityWebEnabled")||
                    !string.IsNullOrEmpty(config["ReviewV2:SecurityWebKey"])||!string.IsNullOrEmpty(config.GetConnectionString("ReviewV2SecurityWeb")))throw new InvalidOperationException();
                if (config.GetValue<bool>("ReviewV2:SecurityTransitionsEnabled") || config.GetValue<bool>("ReviewV2:AttestationsEnabled") ||
                    !string.IsNullOrEmpty(config.GetConnectionString("ReviewV2SecurityReads")) || !string.IsNullOrEmpty(config.GetConnectionString("ReviewV2Lifecycle")) ||
                    new[] { "SecurityProofKey", "SecurityServiceCertificateSha256", "SecurityCertificatePath", "SecurityCertificatePassword", "SecurityPort" }
                        .Any(k => !string.IsNullOrEmpty(config["ReviewV2:" + k]))) throw new InvalidOperationException();
                return null;
            }
            var id = config["ReviewV2:FixtureId"] ?? ""; var issuer = config["ReviewV2:Authority"] ?? ""; var publicIssuer = config["Identity:Authority"] ?? "";
            if (!environment.IsEnvironment("VerificationTesting") || !Regex.IsMatch(id, "^[a-f0-9]{32}$") ||
                !Uri.TryCreate(issuer, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.Host != "localhost" || uri.Port <= 1024 ||
                uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 ||
                issuer != uri.GetLeftPart(UriPartial.Authority) + "/realms/merchora-review-admin-" + id ||
                publicIssuer != uri.GetLeftPart(UriPartial.Authority) + "/realms/merchora-review-public-" + id ||
                config["ReviewV2:Client"] != Profile.Client || !ReviewV2Syntax.Id(config["ReviewV2:ScopeId"], out var scope) ||
                new[] { "ReviewV2:ReadEnabled", "ReviewV2:CompletionEnabled", "ReviewV2:DecisionEnabled", "ReviewV2:AttestationsEnabled",
                    "VerificationAdministration:Enabled", "VerificationCommands:Enabled" }.Any(k => config.GetValue<bool>(k)) ||
                new[] { "Platform", "VerificationCommands", "VerificationReceipts", "ReviewV2Reads", "ReviewV2Completion", "ReviewV2Decisions" }
                    .Any(k => !string.IsNullOrEmpty(config.GetConnectionString(k))) || config.GetSection("Kestrel:Endpoints").GetChildren().Any() ||
                !string.IsNullOrEmpty(config["urls"])) throw new InvalidOperationException();
            var reader = Connection(config.GetConnectionString("ReviewV2SecurityReads"), id, "lifecyclereaderv2");
            string? writer = null; string? proof = null;
            if (config.GetValue<bool>("ReviewV2:SecurityTransitionsEnabled"))
            {
                writer = Connection(config.GetConnectionString("ReviewV2Lifecycle"), id, "lifecyclev2"); proof = config["ReviewV2:SecurityProofKey"];
                if (!ReviewV2Syntax.Digest(proof) || new NpgsqlConnectionStringBuilder(reader).Port != new NpgsqlConnectionStringBuilder(writer).Port) throw new InvalidOperationException();
            }
            else if (!string.IsNullOrEmpty(config.GetConnectionString("ReviewV2Lifecycle")) || !string.IsNullOrEmpty(config["ReviewV2:SecurityProofKey"])) throw new InvalidOperationException();
            var pin = config["ReviewV2:SecurityServiceCertificateSha256"] ?? ""; var password = config["ReviewV2:SecurityCertificatePassword"] ?? "";
            if (!ReviewV2Syntax.Digest(pin) || !ReviewV2Syntax.Digest(password) || password == proof || !int.TryParse(config["ReviewV2:SecurityPort"], out var port) ||
                port != 0 && port is not (> 1024 and <= 65535)) throw new InvalidOperationException();
            var root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "merchora-review-security-" + id));
            var file = Path.GetFullPath(config["ReviewV2:SecurityCertificatePath"] ?? "");
            if (!string.Equals(file, Path.Combine(root, "server.pfx"), OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal) ||
                !Directory.Exists(root) || (File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0 ||
                !File.Exists(Path.Combine(root, "owner")) || (File.GetAttributes(Path.Combine(root, "owner")) & FileAttributes.ReparsePoint) != 0 ||
                new FileInfo(Path.Combine(root, "owner")).Length != 32 || File.ReadAllText(Path.Combine(root, "owner")) != id ||
                !File.Exists(file) || (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0 || new FileInfo(file).Length is < 1 or > 16384) throw new InvalidOperationException();
            _ = new OfflineReviewTrust(issuer, publicIssuer, Profile.Audience, Profile.Client);
            var settings = new ReviewV2SecuritySettings(id, issuer, publicIssuer, scope, reader, writer, proof, pin, file, password, port);
            if(config.GetValue<bool>("ReviewV2:SecurityWebEnabled")){
                if(writer is null||!config.GetValue<bool>("ReviewV2:SecurityConfirmationEnabled")||!ReviewV2Syntax.Digest(config["ReviewV2:SecurityWebKey"])||
                    new[]{proof,password}.Contains(config["ReviewV2:SecurityWebKey"],StringComparer.Ordinal))throw new InvalidOperationException();
                var web=Connection(config.GetConnectionString("ReviewV2SecurityWeb"),id,"securitywebv2");if(new NpgsqlConnectionStringBuilder(web).Port!=new NpgsqlConnectionStringBuilder(reader).Port)throw new InvalidOperationException();
            }else if(!string.IsNullOrEmpty(config.GetConnectionString("ReviewV2SecurityWeb"))||!string.IsNullOrEmpty(config["ReviewV2:SecurityWebKey"]))throw new InvalidOperationException();
            using var certificate = settings.LoadServerCertificate(); return settings;
        }
        catch { throw new InvalidOperationException("Only the isolated generated private security profile is supported."); }
    }
    private static string Connection(string? connection, string id, string role)
    {
        var db = new NpgsqlConnectionStringBuilder(connection ?? "");
        if (db.Host != "127.0.0.1" || db.Port <= 1024 || db.Database != "admin_disposable" || db.Username != "review_" + role + "_" + id ||
            db.SearchPath != "review_it_" + id || db.IncludeErrorDetail || db.LogParameters || !string.IsNullOrEmpty(db.Options) ||
            db.Password is not { Length: 64 } secret || !Regex.IsMatch(secret, "^[a-fA-F0-9]{64}$")) throw new InvalidOperationException();
        return new NpgsqlConnectionStringBuilder { Host = db.Host, Port = db.Port, Database = db.Database, Username = db.Username, Password = secret,
            SearchPath = db.SearchPath, Pooling = false, Timeout = 2, CommandTimeout = 5 }.ConnectionString;
    }
    public X509Certificate2 LoadServerCertificate()
    {
        // Windows SChannel needs a temporary user key container; no PersistKeySet or certificate-store/trust installation.
        var cert = X509CertificateLoader.LoadPkcs12FromFile(CertificatePath, CertificatePassword,
            OperatingSystem.IsWindows() ? X509KeyStorageFlags.UserKeySet : X509KeyStorageFlags.EphemeralKeySet);
        if (!cert.HasPrivateKey || !Certificate(cert, "merchora-review-security-api-" + FixtureId, "1.3.6.1.5.5.7.3.1", DateTimeOffset.UtcNow))
        { cert.Dispose(); throw new InvalidOperationException("Invalid private TLS profile."); }
        return cert;
    }
    public bool ServiceCertificate(X509Certificate2? cert, DateTimeOffset now) => cert is not null &&
        CryptographicOperations.FixedTimeEquals(cert.GetCertHash(HashAlgorithmName.SHA256), Convert.FromHexString(ServiceCertificateSha256)) &&
        Certificate(cert, ServiceIdentity, "1.3.6.1.5.5.7.3.2", now);
    private static bool Certificate(X509Certificate2 cert, string name, string eku, DateTimeOffset now)
    {
        using var key = cert.GetRSAPublicKey();
        return key is { KeySize: >= 2048 } && cert.GetNameInfo(X509NameType.SimpleName, false) == name && cert.NotBefore.ToUniversalTime() <= now.UtcDateTime &&
            cert.NotAfter.ToUniversalTime() > now.UtcDateTime && cert.NotAfter - cert.NotBefore <= TimeSpan.FromMinutes(30) &&
            cert.Extensions.OfType<X509BasicConstraintsExtension>().SingleOrDefault() is { CertificateAuthority: false } &&
            cert.Extensions.OfType<X509KeyUsageExtension>().SingleOrDefault() is { } usage && usage.KeyUsages.HasFlag(X509KeyUsageFlags.DigitalSignature) &&
            !usage.KeyUsages.HasFlag(X509KeyUsageFlags.KeyCertSign) && cert.Extensions.OfType<X509EnhancedKeyUsageExtension>().SingleOrDefault() is { } uses &&
            uses.EnhancedKeyUsages.Count == 1 && uses.EnhancedKeyUsages[0].Value == eku;
    }
}

public sealed class ReviewV2SecurityBoundary(ReviewV2SecuritySettings settings) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            await using var db = new NpgsqlConnection(settings.Reader); await db.OpenAsync(timeout.Token);
            await ReviewPersistencePrivileges.ValidateAsync(db, "review_it_" + settings.FixtureId, ReviewStorageRole.LifecycleReaderV2, timeout.Token);
            await using var query = new NpgsqlCommand("SELECT EXISTS(SELECT 1 FROM \"ReviewV2LifecycleStates\" s JOIN \"ReviewEnrollments\" e ON e.\"Id\"=s.\"EnrollmentId\" WHERE e.\"ScopeId\"=@scope)", db);
            query.Parameters.AddWithValue("scope", settings.ScopeId); if (await query.ExecuteScalarAsync(timeout.Token) is not true) throw new InvalidOperationException();
            if (settings.Writer is { } writer)
            {
                await using var connection = new NpgsqlConnection(writer); await connection.OpenAsync(timeout.Token);
                await ReviewPersistencePrivileges.ValidateAsync(connection, "review_it_" + settings.FixtureId, ReviewStorageRole.LifecycleV2, timeout.Token);
            }
        }
        catch { throw new InvalidOperationException("Private security database boundary validation failed."); }
    }
    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
