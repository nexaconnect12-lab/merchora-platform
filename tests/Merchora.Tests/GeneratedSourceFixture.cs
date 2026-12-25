using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Merchora.Application.Sources;
using Merchora.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Merchora.Tests;

// Actual loopback Kestrel/mTLS sources. No external organization, evidence or human consent is simulated as real.
internal sealed class GeneratedSourceFixture : IAsyncDisposable
{
    public readonly OfflineSourceAdmissionTests.Fixture Facts = new();
    private readonly RSA identityKey = RSA.Create(2048), consentKey = RSA.Create(2048);
    internal readonly X509Certificate2 Client = ReviewV2SecurityFactory.Certificate("merchora-source-client-" + Guid.NewGuid().ToString("N"), true);
    private readonly X509Certificate2 identityServer = ReviewV2SecurityFactory.Certificate("merchora-source-server-" + Guid.NewGuid().ToString("N"), false);
    private readonly X509Certificate2 consentServer = ReviewV2SecurityFactory.Certificate("merchora-source-server-" + Guid.NewGuid().ToString("N"), false);
    private readonly List<WebApplication> hosts = [];
    private readonly ConcurrentDictionary<(SourceClaim, Guid), SourceFact> assertions = new();
    internal GeneratedSourceProfile IdentityProfile = null!, ConsentProfile = null!;
    public GeneratedSourceNetwork Network = null!;
    internal string? Fault;
    internal int IdentityRequests, ConsentRequests;
    internal Func<Task>? BeforeConsent;
    internal SourceIdentityAssertion? LastIdentity;
    internal SourceConsentAssertion? LastConsent;
    internal Guid? KnownConsentId;
    internal Func<SourceAcquisitionChallenge, Task<SourceConsentAssertion?>>? BrowserConsent;
    private GeneratedSourceFixture(Action<OfflineSourceAdmissionTests.Fixture>? configure=null)
    {
        configure?.Invoke(Facts);
        Facts.IdentitySource = Key(Facts.IdentitySource, identityKey);
        Facts.ConsentSource = Key(Facts.ConsentSource, consentKey);
        Facts.Identity = Facts.Identity with { Stamp = Facts.Identity.Stamp with { KeyDigest = Facts.IdentitySource.Approval.KeyDigest } };
        Facts.Consent = Facts.Consent with { Stamp = Facts.Consent.Stamp with { KeyDigest = Facts.ConsentSource.Approval.KeyDigest }, IdentityDigest = SourceAdmissionRules.IdentityDigest(Facts.Identity)! };
    }
    private static SourceEnrollment Key(SourceEnrollment s, RSA key) => s with { Approval = s.Approval with { KeyDigest = SourceAcquisitionWire.KeyDigest(Convert.ToBase64String(key.ExportSubjectPublicKeyInfo())) } };
    public static async Task<GeneratedSourceFixture> StartAsync(Action<OfflineSourceAdmissionTests.Fixture>? configure=null)
    {
        var fixture = new GeneratedSourceFixture(configure);
        try
        {
            fixture.IdentityProfile = await fixture.StartSource(fixture.Facts.IdentitySource, SourceClaim.Identity, fixture.identityKey, fixture.identityServer);
            fixture.ConsentProfile = await fixture.StartSource(fixture.Facts.ConsentSource, SourceClaim.Consent, fixture.consentKey, fixture.consentServer);
            fixture.Network = new([fixture.IdentityProfile, fixture.ConsentProfile], fixture.Client);
            return fixture;
        }
        catch { await fixture.DisposeAsync(); throw; }
    }
    private async Task<GeneratedSourceProfile> StartSource(SourceEnrollment enrollment, SourceClaim kind, RSA signer, X509Certificate2 certificate)
    {
        var builder = WebApplication.CreateSlimBuilder(); builder.Logging.ClearProviders();
        var clientHash = Client.GetCertHashString(HashAlgorithmName.SHA256);
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.Limits.MaxRequestBodySize = 16384;
            options.Listen(IPAddress.Loopback, 0, listen => listen.UseHttps(https =>
            {
                https.ServerCertificate = certificate;
                https.ClientCertificateMode = ClientCertificateMode.RequireCertificate;
                https.ClientCertificateValidation = (peer, _, _) => peer.GetCertHashString(HashAlgorithmName.SHA256) == clientHash &&
                    peer.NotBefore.ToUniversalTime() <= DateTime.UtcNow && DateTime.UtcNow < peer.NotAfter.ToUniversalTime();
            }));
        });
        var app = builder.Build(); hosts.Add(app);
        app.MapPost("/private/source/assert", async context =>
        {
            try
            {
                using var bytes = new MemoryStream(); await context.Request.Body.CopyToAsync(bytes, context.RequestAborted);
                var challenge = SourceAcquisitionWire.Decode<SourceAcquisitionChallenge>(bytes.ToArray());
                if (challenge.Acquisition.Target != Facts.Request.Target || challenge.Request.Target != Facts.Request.Target ||
                    SourceStorageCodec.Hash(challenge.Nonce) != challenge.Acquisition.NonceDigest || challenge.Recipient != SourceAcquisitionWire.Recipient)
                { context.Response.StatusCode = 403; return; }
                if (kind == SourceClaim.Identity) Interlocked.Increment(ref IdentityRequests);
                else { Interlocked.Increment(ref ConsentRequests); if (BeforeConsent is not null) await BeforeConsent(); }
                SourceConsentAssertion? confirmation = null;
                if (kind == SourceClaim.Consent && BrowserConsent is not null)
                {
                    confirmation = await BrowserConsent(challenge);
                    if (confirmation is null) { context.Response.StatusCode = 403; return; }
                }
                var fact = assertions.GetOrAdd((kind, challenge.Acquisition.Id), _ => Assertion(enrollment, kind, challenge, confirmation));
                if (fact is SourceIdentityAssertion i) LastIdentity = i; else LastConsent = (SourceConsentAssertion)fact;
                var fault = Fault;
                if (fault == "redirect") { context.Response.StatusCode = 307; context.Response.Headers.Location = "https://127.0.0.1:1/forbidden"; return; }
                if (fault == "oversize") { context.Response.ContentType = "application/jwt"; await context.Response.WriteAsync(new string('x', 16385)); return; }
                if (fault == "nonce" && fact is SourceIdentityAssertion nonce) fact = nonce with { Stamp = nonce.Stamp with { NonceDigest = new('0', 64) } };
                if (fault == "target" && fact is SourceIdentityAssertion target) fact = target with { Target = target.Target with { ScopeId = Guid.NewGuid() } };
                if (fault == "generation" && fact is SourceIdentityAssertion generation) fact = generation with { Stamp = generation.Stamp with { SourceGeneration = 4 } };
                if (fault == "consent" && fact is SourceConsentAssertion consent) fact = consent with { Deliberate = false };
                if (fault == "policy" && fact is SourceConsentAssertion policy) fact = policy with { TextVersion = 99 };
                var token = Sign(signer, enrollment, kind, fact, fault);
                context.Response.ContentType = "application/jwt"; await context.Response.WriteAsync(token);
            }
            catch { context.Response.StatusCode = 400; }
        });
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        return new(enrollment.Id, enrollment.Generation, address + "/private/source/assert", "generated-source-key",
            Convert.ToBase64String(signer.ExportSubjectPublicKeyInfo()), certificate.GetCertHashString(HashAlgorithmName.SHA256).ToLowerInvariant());
    }
    private SourceFact Assertion(SourceEnrollment enrollment, SourceClaim kind, SourceAcquisitionChallenge challenge, SourceConsentAssertion? confirmation)
    {
        var q = challenge.Acquisition;
        var stamp = new SourceAssertionStamp(SourceAdmissionRules.AssertionFormat, enrollment.Id, enrollment.Generation, enrollment.Revision,
            enrollment.CredentialEpoch, enrollment.WithdrawalEpoch, Guid.NewGuid(), 1, enrollment.Approval.Service, enrollment.Approval.KeyDigest,
            q.Id, q.NonceDigest, q.RecipientDigest, q.CreatedAt, q.CreatedAt.AddMinutes(3));
        if (kind == SourceClaim.Identity) return Facts.Identity with { Stamp = stamp, ObservedAt = q.CreatedAt };
        if (confirmation is not null) return confirmation with { Stamp = stamp with { IssuedAt = confirmation.RecordedAt }, IdentityDigest = challenge.IdentityDigest! };
        return Facts.Consent with { Stamp = stamp, IdentityDigest = challenge.IdentityDigest!, ConsentId = KnownConsentId ?? Guid.NewGuid(), CeremonyId = Guid.NewGuid(),
            AuthenticatedAt = q.CreatedAt, RecordedAt = q.CreatedAt };
    }
    internal static string Sign(RSA signer, SourceEnrollment enrollment, SourceClaim kind, SourceFact fact, string? fault = null)
        => fact switch { SourceIdentityAssertion i => SignFact(signer, enrollment, kind, i, fault), SourceConsentAssertion c => SignFact(signer, enrollment, kind, c, fault), _ => throw new InvalidOperationException() };
    private static string SignFact<T>(RSA signer, SourceEnrollment enrollment, SourceClaim kind, T fact, string? fault) where T : SourceFact
    {
        var header = SourceAcquisitionWire.Encode(new { alg = fault == "algorithm" ? "HS256" : "RS256", typ = fault == "purpose" ? "JWT" : SourceAcquisitionWire.TokenType,
            kid = fault == "kid" ? "unregistered-key" : "generated-source-key" });
        var body = SourceAcquisitionWire.Encode(new { iss = enrollment.Approval.Service.Issuer, sub = fault == "service" ? "human-operator" : enrollment.Approval.Service.Subject,
            aud = fault == "audience" ? "business-review" : SourceAcquisitionWire.Recipient, kind = kind.ToString(), assertion = fact });
        if (fault == "duplicate") body = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(body).Replace("\"aud\":", "\"aud\":\"duplicate\",\"aud\":", StringComparison.Ordinal));
        if (fault == "metadata") header = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(header).Replace("\"alg\":", "\"jku\":\"https://unapproved.invalid/keys\",\"alg\":", StringComparison.Ordinal));
        var input = SourceAcquisitionWire.Base64(header) + "." + SourceAcquisitionWire.Base64(body);
        var signature = signer.SignData(Encoding.ASCII.GetBytes(input), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        if (fault == "signature") signature[0] ^= 1;
        return input + "." + SourceAcquisitionWire.Base64(signature);
    }
    public async ValueTask DisposeAsync()
    {
        Network?.Dispose();
        foreach (var host in hosts) { await host.StopAsync(); await host.DisposeAsync(); }
        hosts.Clear(); identityKey.Dispose(); consentKey.Dispose(); identityServer.Dispose(); consentServer.Dispose(); Client.Dispose();
    }
}
