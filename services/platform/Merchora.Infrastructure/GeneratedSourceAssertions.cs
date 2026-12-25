using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Merchora.Application.Sources;

namespace Merchora.Infrastructure;

// Private, generated-only profile. There is no discovery, JWKS URL, fallback key or runtime registration.
public sealed record GeneratedSourceProfile(Guid SourceId, long Generation, string Endpoint, string KeyId,
    string PublicKey, string ServerCertificateSha256) : SourceFact;
public sealed record SourceAcquisitionPermit(SourceStoreCaller Caller, SourceAdmissionRequest Request,
    Guid IdentitySourceId, long IdentityGeneration, Guid ConsentSourceId, long ConsentGeneration,
    Guid PolicyId, long PolicyVersion, DateTimeOffset ValidFrom, DateTimeOffset ValidUntil) : SourceFact;
public sealed record SourceAcquisitionChallenge(SourceAcquisition Acquisition, SourceAdmissionRequest Request,
    string Nonce, string Recipient, string? IdentityDigest = null) : SourceFact;
public sealed record SourceAcquisitionPending(Guid PermitId, SourceAcquisitionChallenge Challenge,
    string IdentityEnrollmentDigest, string ConsentEnrollmentDigest) : SourceFact;
public sealed record SourceSignatureProvenance(Guid SourceId, long Generation, string KeyId, string KeyDigest,
    string CertificateSha256, string SigningInputDigest, string SignatureDigest, DateTimeOffset VerifiedAt) : SourceFact;
public sealed record SourceAcquisitionEvidence(SourceIdentityAssertion Identity, SourceConsentAssertion Consent,
    SourceSignatureProvenance IdentityProvenance, SourceSignatureProvenance ConsentProvenance) : SourceFact;
public sealed record SourceAcquisitionHandle(Guid Id, DateTimeOffset ValidUntil) : SourceFact;

// This profile deliberately accepts only the exact serializer output. Thus duplicate/escaped aliases,
// unknown/missing fields, alternate numeric/date/GUID spellings and ambiguous ordering are rejected.
public static class SourceAcquisitionWire
{
    private sealed class UtcMicroseconds : JsonConverter<DateTimeOffset>
    {
        private const string Format = "yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'";
        public override DateTimeOffset Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            var text = reader.GetString();
            if (!DateTimeOffset.TryParseExact(text, Format, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out var value)) throw new JsonException();
            return value;
        }
        public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options)
        {
            if (value.Offset != TimeSpan.Zero || value.UtcTicks % 10 != 0) throw new JsonException();
            writer.WriteStringValue(value.ToString(Format, System.Globalization.CultureInfo.InvariantCulture));
        }
    }
    private sealed class DecimalString : JsonConverter<long>
    {
        public override long Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            var text = reader.GetString();
            if (!long.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n) ||
                n < 0 || text != n.ToString(System.Globalization.CultureInfo.InvariantCulture)) throw new JsonException();
            return n;
        }
        public override void Write(Utf8JsonWriter writer, long value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
    private static readonly JsonSerializerOptions Options = Create();
    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, MaxDepth = 16 };
        options.Converters.Add(new DecimalString());
        options.Converters.Add(new UtcMicroseconds());
        options.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
        return options;
    }
    public static byte[] Encode<T>(T value) => JsonSerializer.SerializeToUtf8Bytes(value, Options);
    public static T Decode<T>(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 2 or > 16384) throw new JsonException();
        var value = JsonSerializer.Deserialize<T>(bytes, Options) ?? throw new JsonException();
        if (!bytes.SequenceEqual(Encode(value))) throw new JsonException();
        return value;
    }
    public static string Base64(ReadOnlySpan<byte> bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    private static byte[] Unbase64(string text)
    {
        if (text.Length == 0 || text.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-' && c != '_')) throw new JsonException();
        var value = Convert.FromBase64String(text.Replace('-', '+').Replace('_', '/') + new string('=', (4 - text.Length % 4) % 4));
        if (Base64(value) != text) throw new JsonException();
        return value;
    }
    private sealed record Header(string alg, string typ, string kid);
    private sealed record Payload<T>(string iss, string sub, string aud, string kind, T assertion);
    public const string Recipient = "merchora-generated-source-acquisition/1";
    public const string TokenType = "merchora-source-assertion+jwt";
    public static string KeyDigest(string publicKey)
    {
        using var key = RSA.Create();
        var bytes = Convert.FromBase64String(publicKey);
        key.ImportSubjectPublicKeyInfo(bytes, out var read);
        if (read != bytes.Length || key.KeySize < 2048 || key.KeySize > 4096) throw new ArgumentException("Generated RSA profile required.");
        return Convert.ToHexStringLower(SHA256.HashData(key.ExportSubjectPublicKeyInfo()));
    }
    public static (T Fact, SourceSignatureProvenance Provenance) Verify<T>(string token, GeneratedSourceProfile profile,
        SourceEnrollment enrollment, SourceClaim kind, DateTimeOffset now) where T : SourceFact
    {
        if (token.Length is < 20 or > 16384 || !SourceAdmissionRules.Current(enrollment, now) ||
            profile.SourceId != enrollment.Id || profile.Generation != enrollment.Generation ||
            KeyDigest(profile.PublicKey) != enrollment.Approval.KeyDigest) throw new JsonException();
        var parts = token.Split('.');
        if (parts.Length != 3) throw new JsonException();
        var h = Decode<Header>(Unbase64(parts[0]));
        if (h.alg != "RS256" || h.typ != TokenType || h.kid != profile.KeyId) throw new JsonException();
        var input = Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]);
        var signature = Unbase64(parts[2]);
        using var key = RSA.Create(); key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(profile.PublicKey), out _);
        if (!key.VerifyData(input, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)) throw new JsonException();
        var payload = Decode<Payload<T>>(Unbase64(parts[1]));
        if (payload.iss != enrollment.Approval.Service.Issuer || payload.sub != enrollment.Approval.Service.Subject ||
            payload.aud != Recipient || payload.kind != kind.ToString()) throw new JsonException();
        var stamp = payload.assertion switch { SourceIdentityAssertion i => i.Stamp, SourceConsentAssertion c => c.Stamp, _ => throw new JsonException() };
        if (stamp.Service != enrollment.Approval.Service || stamp.SourceId != enrollment.Id || stamp.SourceGeneration != enrollment.Generation ||
            stamp.KeyDigest != enrollment.Approval.KeyDigest || stamp.IssuedAt > now || now >= stamp.ValidUntil) throw new JsonException();
        return (payload.assertion, new(enrollment.Id, enrollment.Generation, h.kid, enrollment.Approval.KeyDigest,
            profile.ServerCertificateSha256, Convert.ToHexStringLower(SHA256.HashData(input)),
            Convert.ToHexStringLower(SHA256.HashData(signature)), now));
    }
}

public sealed class GeneratedSourceNetwork : IDisposable
{
    private readonly Dictionary<(Guid, long), (GeneratedSourceProfile Profile, HttpClient Client)> sources = [];
    public GeneratedSourceNetwork(IEnumerable<GeneratedSourceProfile> profiles, X509Certificate2 clientCertificate)
    {
        var list = profiles.Take(33).ToArray();
        if (list.Length is < 2 or > 32 || !clientCertificate.HasPrivateKey || !Purpose(clientCertificate, true) ||
            !clientCertificate.GetNameInfo(X509NameType.SimpleName, false).StartsWith("merchora-source-client-", StringComparison.Ordinal))
            throw new ArgumentException("Generated private source client required.");
        try
        {
            foreach (var p in list)
            {
                if (p.SourceId == Guid.Empty || p.Generation < 1 || p.KeyId.Length is < 1 or > 80 ||
                    p.KeyId.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-') || !SourceAdmissionRules.Digest(p.ServerCertificateSha256) ||
                    !Uri.TryCreate(p.Endpoint, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.Host != "127.0.0.1" ||
                    uri.Port <= 1024 || uri.AbsolutePath != "/private/source/assert" || uri.Query.Length != 0 || uri.Fragment.Length != 0 ||
                    uri.UserInfo.Length != 0 || p.Endpoint != uri.AbsoluteUri || sources.ContainsKey((p.SourceId, p.Generation))) throw new ArgumentException("Exact generated source profile required.");
                _ = SourceAcquisitionWire.KeyDigest(p.PublicKey);
                var handler = new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false, UseCookies = false,
                    AutomaticDecompression = DecompressionMethods.None, ClientCertificateOptions = ClientCertificateOption.Manual,
                    ServerCertificateCustomValidationCallback = (_, certificate, _, errors) => certificate is not null &&
                        (errors & (SslPolicyErrors.RemoteCertificateNameMismatch | SslPolicyErrors.RemoteCertificateNotAvailable)) == 0 &&
                        certificate.GetCertHashString(HashAlgorithmName.SHA256).ToLowerInvariant() == p.ServerCertificateSha256 &&
                        certificate.GetNameInfo(X509NameType.SimpleName, false).StartsWith("merchora-source-server-", StringComparison.Ordinal) && Purpose(certificate, false) };
                handler.ClientCertificates.Add(clientCertificate);
                sources.Add((p.SourceId, p.Generation), (p, new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(5), MaxResponseContentBufferSize = 16384 }));
            }
        }
        catch { Dispose(); throw; }
    }
    private static bool Purpose(X509Certificate2 certificate, bool client) =>
        certificate.NotBefore.ToUniversalTime() <= DateTime.UtcNow && DateTime.UtcNow < certificate.NotAfter.ToUniversalTime() &&
        certificate.Extensions.OfType<X509EnhancedKeyUsageExtension>().Any(e => e.EnhancedKeyUsages.Cast<Oid>().Any(x => x.Value == (client ? "1.3.6.1.5.5.7.3.2" : "1.3.6.1.5.5.7.3.1")));
    public async Task<(T Fact, SourceSignatureProvenance Provenance)> FetchAsync<T>(SourceEnrollment enrollment, SourceClaim kind,
        SourceAcquisitionChallenge challenge, TimeProvider clock, CancellationToken ct) where T : SourceFact
    {
        if (!sources.TryGetValue((enrollment.Id, enrollment.Generation), out var source) ||
            SourceAcquisitionWire.KeyDigest(source.Profile.PublicKey) != enrollment.Approval.KeyDigest) throw new InvalidOperationException();
        using var request = new HttpRequestMessage(HttpMethod.Post, source.Profile.Endpoint) { Version = HttpVersion.Version11, VersionPolicy = HttpVersionPolicy.RequestVersionExact };
        request.Content = new ByteArrayContent(SourceAcquisitionWire.Encode(challenge));
        request.Content.Headers.ContentType = new("application/json");
        using var response = await source.Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentType?.MediaType != "application/jwt" ||
            response.Content.Headers.ContentEncoding.Count != 0 || response.Content.Headers.ContentLength > 16384) throw new HttpRequestException();
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream(); var bytes = new byte[2048];
        while (true) { var n = await stream.ReadAsync(bytes, ct); if (n == 0) break; if (buffer.Length + n > 16384) throw new HttpRequestException(); buffer.Write(bytes, 0, n); }
        var token = new UTF8Encoding(false, true).GetString(buffer.ToArray());
        var now = clock.GetUtcNow(); now = new(now.UtcTicks - now.UtcTicks % 10, TimeSpan.Zero);
        var result = SourceAcquisitionWire.Verify<T>(token, source.Profile, enrollment, kind, now);
        var (stamp, target) = result.Fact switch
        {
            SourceIdentityAssertion identity when SourceAdmissionRules.IdentityDigest(identity) is not null && identity.AssurancePolicyVersion == enrollment.Approval.PolicyVersion => (identity.Stamp, identity.Target),
            SourceConsentAssertion consent when SourceAdmissionRules.ConsentDigest(consent) is not null && consent.IdentityDigest == challenge.IdentityDigest => (consent.Stamp, consent.Target),
            _ => throw new JsonException()
        };
        var q = challenge.Acquisition;
        if (target != q.Target || stamp.RequestId != q.Id || stamp.NonceDigest != q.NonceDigest || stamp.RecipientDigest != q.RecipientDigest ||
            stamp.SourceRevision != enrollment.Revision || stamp.CredentialEpoch != enrollment.CredentialEpoch || stamp.WithdrawalEpoch != enrollment.WithdrawalEpoch ||
            stamp.IssuedAt < q.CreatedAt || stamp.IssuedAt < enrollment.ValidFrom || stamp.ValidUntil > enrollment.ValidUntil ||
            (enrollment.Claims & kind) != kind || !enrollment.Scopes.Contains(target.ScopeId) || !enrollment.TargetIssuers.Contains(target.Actor.Issuer)) throw new JsonException();
        return result;
    }
    public void Dispose() { foreach (var source in sources.Values) source.Client.Dispose(); sources.Clear(); }
}
