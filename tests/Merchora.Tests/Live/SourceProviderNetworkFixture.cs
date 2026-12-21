using System.Net.Security;
using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Text.RegularExpressions;
using Merchora.Api;
using Merchora.Application.Sources;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Merchora.Tests.Live;

public sealed record SourceProviderNetworkInput(string Id,string Origin,string Ca,string Database,string Directory,string CertificatePassword,
    SourceServiceJwtProfile[] Profiles,Dictionary<string,string> Tokens, bool Informed = false, bool Consumers = false)
{
    public DateTimeOffset Epoch {get;}=new(DateTimeOffset.UtcNow.UtcTicks/10*10,TimeSpan.Zero);
    public override string ToString()=>nameof(SourceProviderNetworkInput);
    public X509Certificate2 Certificate(SourceServicePurpose purpose){
        var expected=Path.GetFullPath(Path.Combine(System.IO.Directory.GetCurrentDirectory(),".artifacts","admin-mfa",Id));
        if(!Regex.IsMatch(Id,"^[a-f0-9]{32}$")||Path.GetFullPath(Directory)!=expected||!System.IO.Directory.Exists(expected)||
            (File.GetAttributes(expected)&FileAttributes.ReparsePoint)!=0||File.ReadAllText(Path.Combine(expected,"owner"))!=Id)throw new ArgumentException("Owned peer directory required.");
        var file=Path.Combine(expected,"peer-"+purpose.ToString().ToLowerInvariant()+".pfx");
        if(!File.Exists(file)||(File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0||new FileInfo(file).Length is <1 or >16384||!SourceAdmissionRules.Digest(CertificatePassword))throw new ArgumentException("Owned peer required.");
        var certificate=X509CertificateLoader.LoadPkcs12FromFile(file,CertificatePassword,OperatingSystem.IsWindows()?X509KeyStorageFlags.UserKeySet:X509KeyStorageFlags.EphemeralKeySet);
        if(certificate.GetCertHashString(HashAlgorithmName.SHA256).ToLowerInvariant()!=Profiles.Single(p=>p.Purpose==purpose).CertificateSha256){certificate.Dispose();throw new ArgumentException("Peer mismatch.");}
        return certificate;
    }
}
public sealed partial class ReviewPersistenceDatabaseTests
{
    private readonly SourceProviderNetworkInput? sourceProviderNetwork;
    private readonly Dictionary<SourceServicePurpose,SourceServiceCredential> sourceProviderCredentials=[];
    private SourceApiState? sourceProviderState;
    private ReviewPersistenceDatabaseTests(SourceProviderNetworkInput input){
        if(!Regex.IsMatch(input.Id,"^[a-f0-9]{32}$")||!Uri.TryCreate(input.Origin,UriKind.Absolute,out var origin)||origin.Scheme!="https"||origin.Host!="localhost"||origin.Port<=1024||input.Origin!=origin.GetLeftPart(UriPartial.Authority)||
            input.Profiles.Length!=4||input.Profiles.Select(p=>p.Purpose).Distinct().Count()!=4||input.Tokens.Count!=4||input.Profiles.Any(p=>!Enum.IsDefined(p.Purpose)||!p.ProviderIssued||p.Issuer!=input.Origin+"/realms/merchora-source-"+p.Purpose.ToString().ToLowerInvariant()+"-"+input.Id))throw new ArgumentException("Owned provider profile required.");
        id=input.Id;sourceProviderNetwork=input;clock.Realtime=true;
    }
    public static async Task<ReviewPersistenceDatabaseTests> CreateSourceProviderNetworkAsync(SourceProviderNetworkInput input){
        var fixture=new ReviewPersistenceDatabaseTests(input);
        try{
            using var ca=X509CertificateLoader.LoadCertificate(Convert.FromBase64String(input.Ca));
            using var handler=new HttpClientHandler{AllowAutoRedirect=false,UseProxy=false,UseCookies=false,ServerCertificateCustomValidationCallback=(request,certificate,_,errors)=>{
                if(request.RequestUri?.GetLeftPart(UriPartial.Authority)!=input.Origin||certificate is null||(errors&SslPolicyErrors.RemoteCertificateNameMismatch)!=0)return false;
                using var chain=new X509Chain();chain.ChainPolicy.TrustMode=X509ChainTrustMode.CustomRootTrust;chain.ChainPolicy.CustomTrustStore.Add(ca);chain.ChainPolicy.RevocationMode=X509RevocationMode.NoCheck;return chain.Build(certificate);
            }};
            using var http=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(5),MaxResponseContentBufferSize=65536};
            var skeleton=new SourceServiceSettings(input.Id,[OfflineReviewEligibilityTests.G(1)],input.Profiles.ToImmutableArray(),[],"","","","",0,new Dictionary<SourceStorageRole,string>());
            foreach(var profile in input.Profiles){
                using var discovery=JsonDocument.Parse(await http.GetByteArrayAsync(profile.Issuer+"/.well-known/openid-configuration"));
                var issuer=discovery.RootElement;Assert.Equal(profile.Issuer,issuer.GetProperty("issuer").GetString());Assert.Equal(profile.Issuer+"/protocol/openid-connect/token",issuer.GetProperty("token_endpoint").GetString());
                Assert.Equal(profile.Issuer+"/protocol/openid-connect/certs",issuer.GetProperty("jwks_uri").GetString());
                var jwks=new JsonWebKeySet(System.Text.Encoding.UTF8.GetString(await http.GetByteArrayAsync(profile.Issuer+"/protocol/openid-connect/certs")));
                var jwk=Assert.Single(jwks.Keys,k=>k.Kid==profile.KeyId&&k.Kty=="RSA"&&k.Alg=="RS256"&&k.Use=="sig");
                using var key=RSA.Create();key.ImportParameters(new(){Modulus=Base64UrlEncoder.DecodeBytes(jwk.N),Exponent=Base64UrlEncoder.DecodeBytes(jwk.E)});
                Assert.Equal(SourceAcquisitionWire.KeyDigest(profile.PublicKey),SourceAcquisitionWire.KeyDigest(Convert.ToBase64String(key.ExportSubjectPublicKeyInfo())));
                using var peer=input.Certificate(profile.Purpose);
                var credential=await SourceServiceAuthentication.Authenticate(input.Tokens[profile.Purpose.ToString()],skeleton,profile.CertificateSha256,fixture.clock.GetUtcNow(),stage=>Console.Error.WriteLine("SOURCE_PROVIDER_HOST_AUTH_STAGE: "+stage));
                if(credential is null)Console.Error.WriteLine("SOURCE_PROVIDER_HOST_AUTH_PURPOSE: "+profile.Purpose);
                Assert.NotNull(credential);fixture.sourceProviderCredentials[profile.Purpose]=credential;
            }
            await fixture.InitializeAsync();fixture.sourceProviderState=await fixture.SourceApiSetup(false);
            if (input.Informed) fixture.sourceProviderState.Network.BrowserConsent = fixture.BrowserConsentAsync;
            return fixture;
        }catch{await fixture.DisposeAsync();throw;}
    }
    public object SourceProviderReady{
        get{var s=sourceProviderState??throw new InvalidOperationException();
            string Body<T>(T value)=>System.Text.Encoding.UTF8.GetString(SourceAcquisitionWire.Encode(value));
            var incidentRoot=new SourceDependencyKey(SourceDependencyKind.Admission,sourceFixture.Request.AdmissionId,sourceFixture.Request.Target.Generation);
            return new{kind="ready",policy=sourceProviderNetwork!.Informed ? ConsentText : null, binding=sourceProviderNetwork.Informed ? ConsentBinding() : null,origin=s.Host.Origin,serverCertificate=s.Host.ServerCertificate,
                prepare=Body(new SourcePrepareCommand(acquisitionPermit,s.RequestId)),acquire=Body(new SourceAcquireCommand(s.RequestId)),
                candidatePreview=Body(new SourceWithdrawalPreviewCommand(s.CandidatePermit,s.ConsentRoot)),sourcePreview=Body(new SourceWithdrawalPreviewCommand(s.SourcePermit,s.SourceRoot)),
                incidentPreview=Body(new SourceWithdrawalPreviewCommand(s.IncidentPermit,incidentRoot)),candidatePermit=s.CandidatePermit,sourcePermit=s.SourcePermit,incidentPermit=s.IncidentPermit};
        }
    }
    public async Task<object> SourceProviderControlAsync(string command,int admissions=0,int withdrawals=0){
        var s=sourceProviderState??throw new InvalidOperationException();
        switch(command){
            case "stage-informed" when sourceProviderNetwork!.Informed:
                if (sourceProviderNetwork.Consumers) await PrepareConsumerFixture();
                else await StageOwnedPaths(s);
                break;
            case "consumer-eligible" when sourceProviderNetwork is { Informed: true, Consumers: true }:
                return new { kind = "ok", eligible = await ConsumerEligible() };
            case "consumer-plan" when sourceProviderNetwork is { Informed: true, Consumers: true }:
                return await ConsumerPlan(s, false);
            case "consumer-current" when sourceProviderNetwork is { Informed: true, Consumers: true }:
                return await ConsumerPlan(s, true);
            case "preview-informed" when sourceProviderNetwork!.Informed:
                return new { kind = "ok", preview = await PreviewBrowserConsent() };
            case var confirm when sourceProviderNetwork!.Informed && confirm.StartsWith("confirm-", StringComparison.Ordinal):
                return new { kind = "ok", accepted = await ConfirmBrowserConsent(confirm[8..]) };
            case "verify":await SourceCounts(admissions+2,withdrawals);await using(var db=Owner()){
                if (sourceProviderNetwork!.Informed)
                {
                    Assert.False((await Cutover().InspectAsync(OfflineReviewEligibilityTests.G(1))).ManagedEnabled);
                    Assert.False(await db.Set<SourceManagedScopeRow>().AnyAsync(x => x.Enabled));
                    if (admissions == 1)
                    {
                        var consent = Assert.IsType<SourceConsentAssertion>(s.Network.LastConsent);
                        Assert.Equal(browserConsent!.IdentityDigest, consent.IdentityDigest);
                        Assert.Equal(browserConsent.CeremonyId, consent.CeremonyId);
                        Assert.Equal(browserConsent.CandidateSessionDigest, consent.CandidateSessionDigest);
                        Assert.Equal(SourceStorageCodec.Hash(ConsentText), consent.TextDigest);
                        Assert.True(consent.Actions.SequenceEqual(sourceFixture.Request.Actions));
                    }
                    if (withdrawals == 1) Assert.True(await db.Set<SourceGuardRow>().AnyAsync(x =>
                        x.Key == SourceStorageCodec.Key(s.ConsentRoot) && x.Withdrawn));
                }
                Assert.Equal(4,await db.Set<SourceServiceSessionRow>().CountAsync());Assert.All(await db.Set<SourceManifestRow>().ToArrayAsync(),m=>Assert.True(m.RecoveryBlocked));
                foreach(var row in await db.Set<SourceServiceSessionRow>().ToArrayAsync()){Assert.DoesNotMatch(@"eyJ[A-Za-z0-9_-]+\.eyJ",row.Ciphertext);Assert.DoesNotContain("access_token",row.Ciphertext);}
            }break;
            case "deny-reader":await Sql($"REVOKE SELECT ON \"SourceServiceSessions\" FROM \"source_authentication_{id}\"");break;
            case "restore-reader":await Sql($"GRANT SELECT ON \"SourceServiceSessions\" TO \"source_authentication_{id}\"");break;
            case "revoke-operator":await Sql($"UPDATE \"SourceServiceSessions\" SET \"Revoked\"=true,\"Revision\"=2 WHERE \"Id\"='{s.Host.Sessions[SourceServicePurpose.Operator].Id:D}'");break;
            case "audit-fail":await Sql("CREATE FUNCTION source_provider_fail() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'fixture'; END $$; REVOKE ALL ON FUNCTION source_provider_fail() FROM PUBLIC; CREATE TRIGGER source_provider_fail BEFORE INSERT ON \"SourceAudit\" FOR EACH ROW EXECUTE FUNCTION source_provider_fail()");break;
            case "audit-restore":await Sql("DROP TRIGGER source_provider_fail ON \"SourceAudit\"; DROP FUNCTION source_provider_fail()");break;
            case "stage-cutover":await StageOwnedPaths(s);await SourceCounts(3,3);break;
            default:throw new ArgumentException("Unknown owned source control.");
        }return new{kind="ok"};
    }
    public async Task CloseSourceProviderAsync(){try{if(sourceProviderState is not null)await sourceProviderState.DisposeAsync();}finally{sourceProviderState=null;await DisposeAsync();}}
}
