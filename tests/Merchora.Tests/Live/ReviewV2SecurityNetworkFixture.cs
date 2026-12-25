using System.Text.Json;
using System.Text.RegularExpressions;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;
using static Merchora.Tests.OfflineReviewEligibilityTests;

namespace Merchora.Tests.Live;

public sealed record ReviewSecurityIdentity(string Subject, string Session, long AuthenticatedAt, long IssuedAt, long ExpiresAt)
{ public override string ToString() => nameof(ReviewSecurityIdentity); }
public sealed record ReviewSecurityNetworkInput(string Issuer, string PublicIssuer, string Ca, string Database, string ServicePassword,
    Dictionary<string, ReviewSecurityIdentity> Identities, bool CandidateBroker=false,string? CandidateOrigin=null,string? CandidateSecret=null,bool SecurityBff=false)
{ public override string ToString() => nameof(ReviewSecurityNetworkInput); }
public sealed partial class ReviewPersistenceDatabaseTests
{
    private readonly ReviewSecurityNetworkInput? securityNetwork;
    private ReviewV2CandidateFactory? candidateFactory;
    public ReviewPersistenceDatabaseTests() { }
    private ReviewPersistenceDatabaseTests(ReviewSecurityNetworkInput input)
    {
        var match = Regex.Match(input.Issuer, "^https://localhost:[0-9]{4,5}/realms/merchora-review-admin-([a-f0-9]{32})$");
        if (!match.Success || input.PublicIssuer != new Uri(input.Issuer).GetLeftPart(UriPartial.Authority)+"/realms/merchora-review-public-"+match.Groups[1].Value ||
            input.Identities.Count != 7 || input.Identities.Values.Any(x => !Guid.TryParseExact(x.Subject,"D",out _) || string.IsNullOrWhiteSpace(x.Session) ||
                x.Session.Length > 200 || x.Session.Any(char.IsControl) || x.ExpiresAt<=x.IssuedAt || x.ExpiresAt-x.IssuedAt>300 || x.AuthenticatedAt>x.IssuedAt) ||
            input.Identities.Values.Select(x=>x.Subject).Distinct().Count()!=7) throw new ArgumentException("Owned genuine security identities required.");
        id = match.Groups[1].Value; securityNetwork = input;
    }
    private string NetworkSubject(string subject) => securityNetwork is null ? subject : subject switch {
        "fixture-operator" => securityNetwork.Identities["security"].Subject, "fixture-peer" => securityNetwork.Identities["securityPeer"].Subject,
        "fixture-candidate" => securityNetwork.Identities["candidate"].Subject, "completer" => securityNetwork.Identities["completer"].Subject,
        "decider" => securityNetwork.Identities["business"].Subject, _ => subject };
    private string ProviderDigest(IdentityKey actor) => securityNetwork is null ? H("provider/"+actor.Subject) :
        H(securityNetwork.Identities.Values.Single(x=>x.Subject==actor.Subject).Session);
    public static async Task<ReviewPersistenceDatabaseTests> CreateSecurityNetworkAsync(ReviewSecurityNetworkInput input)
    {
        var fixture = new ReviewPersistenceDatabaseTests(input);
        try { await fixture.InitializeAsync(); await fixture.SapiSetup(extra:input.SecurityBff?new Dictionary<string,string>{
            ["ReviewV2:SecurityConfirmationEnabled"]="true",["ReviewV2:SecurityWebEnabled"]="true",
            ["ConnectionStrings:ReviewV2SecurityWeb"]=fixture.sources[ReviewStorageRole.SecurityWebV2],
            ["ReviewV2:SecurityWebKey"]=Convert.ToHexStringLower(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32))}:null);
            if(input.CandidateBroker){fixture.candidateFactory=new(fixture.securityFactory!.CandidateProfile(input.CandidateOrigin!,fixture.sources[ReviewStorageRole.BrokerAcquisitionV2],input.CandidateSecret!,Convert.FromBase64String(input.Ca)));
                _=fixture.candidateFactory.PrivateOrigin;}
            return fixture; }
        catch { await fixture.DisposeAsync(); throw; }
    }
    public object SecurityNetworkReady => new { kind="ready", origin=securityClient.BaseAddress!.GetLeftPart(UriPartial.Authority), enrollmentId=candidate.Id,
        servicePfx=securityFactory!.ExportOwnedService(securityNetwork!.ServicePassword), serverCertificate=securityFactory.ServerCertificate,
        sessions=new { security=Local(proposer.Actor), securityPeer=Local(peer.Actor) }, brokerOrigin=candidateFactory?.PrivateOrigin,database="postgres-private-security" };
    public async Task<object> SecurityNetworkControlAsync(string command, string? action = null)
    {
        if (securityNetwork is null) throw new InvalidOperationException();
        switch(command)
        {
            case "verify-web":
                await using(var db=Owner()){
                    var sessions=await db.Set<ReviewV2SessionSecretRow>().AsNoTracking().ToArrayAsync();Assert.True(sessions.Length>=2);
                    Assert.DoesNotContain(sessions,x=>Regex.IsMatch(x.Ciphertext,@"eyJ[A-Za-z0-9_-]+\.eyJ"));
                    var records=await db.Set<ReviewV2SecurityWebRow>().AsNoTracking().ToArrayAsync();Assert.Contains(records,x=>x.Kind==0&&x.Version==1);Assert.Contains(records,x=>x.Kind==1);
                    Assert.All(records,x=>{Assert.DoesNotContain("fixture_lifecycle",x.Ciphertext);Assert.DoesNotContain("mfaAttestationRef",x.Ciphertext);});
                }break;
            case "verify-broker":
                Assert.True(securityNetwork.CandidateBroker);
                await using(var db=Owner()){
                    var roots=await db.Set<ReviewV2ProofRootRow>().AsNoTracking().ToArrayAsync();Assert.Equal(3,roots.Length);
                    Assert.Equal(5,await db.Set<ReviewV2ChallengeRow>().CountAsync());
                    foreach(var row in roots){var fact=proofCipher.Open<ReviewV2MfaRoot>(PostgresReviewStore.RootEnvelopeBinding(row),row.Ciphertext);
                        Assert.Equal(candidate.Actor,fact.Target);Assert.Equal("fixture-review-enrollment-v2",fact.Client);Assert.Equal("merchora-review-enrollment-proof-v2",fact.Audience);
                        Assert.Single(fact.AllowedActions);Assert.True(fact.AuthenticatedAt>=DateTimeOffset.FromUnixTimeSeconds(securityNetwork.Identities["candidate"].AuthenticatedAt));
                    }
                    Assert.Equal(3,await db.Set<ReviewV2SessionRow>().CountAsync(x=>x.EnrollmentId==candidate.Id));
                    Assert.Equal(4,await db.Set<ReviewV2ProofStepRow>().CountAsync(x=>x.Kind==1));
                }break;
            case "prepare":
                Assert.True(Enum.TryParse<ReviewerLifecycleAction>(action,false,out var transition) && Enum.IsDefined(transition)); clock.Set(DateTimeOffset.UtcNow);
                return new {kind="prepared",body=SapiBody(await LbiRequest(transition,addProof:!securityNetwork.CandidateBroker||transition==ReviewerLifecycleAction.BindIdentity))};
            case "verify":
                await using(var db=Owner()) {
                    var receipts=await db.Set<ReviewV2LifecycleReceiptRow>().AsNoTracking().ToArrayAsync();
                    Assert.True(int.TryParse(action,out var expected) && expected is >= 0 and <= 7); Assert.Equal(expected,receipts.Length);
                    await LbiCounts(expected,receipts.Count(x=>x.Action<4),receipts.Count(x=>x.Action>=4)*2);
                    Assert.All(await db.Set<ReviewOperationRow>().ToArrayAsync(),x=> { Assert.Equal(3,x.Kind);Assert.Equal(G(1),x.ScopeId);Assert.Equal(securityNetwork.Issuer,x.Issuer); });
                    await using var connection=new NpgsqlConnection(sources[ReviewStorageRole.LifecycleReaderV2]);await connection.OpenAsync();
                    await ReviewPersistencePrivileges.ValidateAsync(connection,schema,ReviewStorageRole.LifecycleReaderV2);
                } break;
            case "remove-manage": await SetGrant(proposer with { Capabilities=ReviewCapability.SuspendAuthority,GrantRevision=4 });break;
            case "restore-manage": await SetGrant(proposer);break;
            case "revoke-caller": await SetGrant(proposer with { Active=false });break;
            case "restore-caller": await SetGrant(proposer);break;
            case "revoke-session": await Sql($"UPDATE \"ReviewV2Sessions\" SET \"Revoked\"=true,\"Epoch\"=\"Epoch\"+1 WHERE \"SessionHash\"='{Local(proposer.Actor)}'");break;
            case "deny-read": case "restore-read": await Sql($"{(command=="deny-read"?"REVOKE":"GRANT")} SELECT ON \"ReviewV2Sessions\" {(command=="deny-read"?"FROM":"TO")} \"review_lifecyclereaderv2_{id}\"");break;
            case "self-denial":
                await using(var db=Owner()) {
                    var e=ReviewSnapshotCodec.Read<ReviewerEnrollment>((await db.Set<ReviewEnrollmentRow>().SingleAsync(x=>x.Id==proposer.EnrollmentId)).Payload);
                    var source=new ReviewV2SourcePin(ReviewV2SourcePin.FormatVersion,G(190),1,G(1),proposer.Actor,proposer.HumanReference,G(191),1,0,DateTimeOffset.UtcNow.AddMinutes(-1),DateTimeOffset.UtcNow.AddMinutes(10),false);
                    var plan=new ReviewV2ContainmentPlan([new(ReviewV2DenyEffect.LocalSessions,"fixture_sessions",[G(1)]),new(ReviewV2DenyEffect.ProviderLogout,"fixture_provider",[G(1)])]);
                    db.Add(new ReviewV2SubjectFenceRow{Issuer=proposer.Actor.Issuer,Subject=proposer.Actor.Subject});
                    db.Add(new ReviewV2LifecycleSourceRow{EnrollmentId=e.Id,Generation=e.Generation,Version=1,PinPayload=ReviewSnapshotCodec.Write(source)});
                    db.Add(new ReviewV2ContainmentRow{Id=G(192),EnrollmentId=e.Id,Generation=e.Generation,Version=1,PlanDigest=ReviewV2ContainmentPlan.Digest(plan)!,PlanPayload=ReviewSnapshotCodec.Write(plan)});await db.SaveChangesAsync();
                    db.Add(new ReviewV2LifecycleStateRow{EnrollmentId=e.Id,Generation=e.Generation});await db.SaveChangesAsync();
                    candidate=e;
                }
                clock.Set(DateTimeOffset.UtcNow);return new {kind="prepared",body=SapiBody(await LbiRequest(ReviewerLifecycleAction.Revoke)),enrollmentId=candidate.Id};
            default: throw new ArgumentException("Unknown private fixture control.");
        }
        return new {kind="ok"};
    }
}
