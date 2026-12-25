using System.Collections.Immutable;
using System.Globalization;
using Merchora.Application;
using Merchora.Application.Sources;
using Merchora.Domain;
using Xunit;
using static Merchora.Application.Sources.SourceAdmissionRules;

namespace Merchora.Tests;

public sealed class OfflineSourceAdmissionTests
{
    internal static readonly DateTimeOffset Now=new(2026,12,19,0,0,0,TimeSpan.Zero);
    private const string Issuer="https://identity.test/realms/source-admin";
    private static Guid G(int n)=>Guid.Parse($"00000000-0000-0000-0000-{n:000000000000}");
    private static IdentityKey Actor(string subject)=>new(Issuer,subject);
    private static SourceHuman Human(int n)=>new(G(2),G(n));
    private static string D(char c)=>new(c,64);
    private static readonly ImmutableArray<ReviewerLifecycleAction> Actions=[ReviewerLifecycleAction.BindIdentity,ReviewerLifecycleAction.ValidateMfa,ReviewerLifecycleAction.Review,ReviewerLifecycleAction.Activate,ReviewerLifecycleAction.Suspend,ReviewerLifecycleAction.Revoke];
    internal sealed class Fixture
    {
        private DateTimeOffset fixtureNow=Now;
        public SourceEnrollment IdentitySource,ConsentSource;
        public SourceAcquisition Acquisition;
        public SourceIdentityAssertion Identity;
        public SourceConsentAssertion Consent;
        public SourceConsentPolicy Policy;
        public SourceAdmissionRequest Request;
        public Fixture(int target=10){
            IdentitySource=Enrollment(100,17,SourceClaim.Identity,30,'d');ConsentSource=Enrollment(200,19,SourceClaim.Consent,31,'e');
            var person=new SourceTarget(Actor("generated-person-"+target),Human(target),G(300+target),4,G(1));
            Acquisition=new(G(400+target),D('a'),D('b'),person,Human(20),D('c'),Now.AddSeconds(-20),Now.AddSeconds(100));
            SourceAssertionStamp Stamp(SourceEnrollment s,int e)=>new(AssertionFormat,s.Id,s.Generation,s.Revision,s.CredentialEpoch,s.WithdrawalEpoch,G(e),1,s.Approval.Service,s.Approval.KeyDigest,Acquisition.Id,Acquisition.NonceDigest,Acquisition.RecipientDigest,Now.AddSeconds(-10),Now.AddMinutes(3));
            Identity=new(Stamp(IdentitySource,500+target),person,G(600+target),D('f'),1,Now.AddSeconds(-15));
            Policy=new(G(700),1,G(701),2,D('1'),SourceUse.ReviewerAuthority,Actions,false,G(702),Now.AddHours(-1),Now.AddHours(1));
            Consent=new(Stamp(ConsentSource,800+target),G(900+target),1,0,person,IdentityDigest(Identity)!,Policy.Id,Policy.Version,Policy.TextId,Policy.TextVersion,Policy.TextDigest,Policy.Use,Actions,G(1000+target),D('2'),Now.AddSeconds(-18),Now.AddSeconds(-11),true);
            Request=new(G(1100+target),G(1200+target),person,SourceUse.ReviewerAuthority,[ReviewerLifecycleAction.ValidateMfa,ReviewerLifecycleAction.Review]);
        }
        internal void Rebase(DateTimeOffset at){var delta=at-fixtureNow;fixtureNow=at;
            SourceEnrollment Shift(SourceEnrollment s)=>s with{ValidFrom=s.ValidFrom+delta,ValidUntil=s.ValidUntil+delta,Approval=s.Approval with{ValidFrom=s.Approval.ValidFrom+delta,ValidUntil=s.Approval.ValidUntil+delta}};
            SourceAssertionStamp Stamp(SourceAssertionStamp s)=>s with{IssuedAt=s.IssuedAt+delta,ValidUntil=s.ValidUntil+delta};
            IdentitySource=Shift(IdentitySource);ConsentSource=Shift(ConsentSource);Acquisition=Acquisition with{CreatedAt=Acquisition.CreatedAt+delta,ValidUntil=Acquisition.ValidUntil+delta};
            Identity=Identity with{Stamp=Stamp(Identity.Stamp),ObservedAt=Identity.ObservedAt+delta};Consent=Consent with{Stamp=Stamp(Consent.Stamp),AuthenticatedAt=Consent.AuthenticatedAt+delta,RecordedAt=Consent.RecordedAt+delta,IdentityDigest=IdentityDigest(Identity)!};
            Policy=Policy with{ValidFrom=Policy.ValidFrom+delta,ValidUntil=Policy.ValidUntil+delta};}
        public SourceOutcome<SourceAdmissionProposal> Admit(DateTimeOffset? now=null,SourceAdmissionProposal? original=null,IEnumerable<SourceDependencySnapshot>? guards=null)=>OfflineSourceAdmission.Admit(Request,Acquisition,Identity,Consent,IdentitySource,ConsentSource,Policy,now??fixtureNow,original,guards);
        public SourceAdmissionProposal Plan(){var result=Admit();Assert.Null(result.Error);return Assert.IsType<SourceAdmissionProposal>(result.Proposal);}
    }
    private static SourceEnrollment Enrollment(int id,long generation,SourceClaim claim,int human,char key){
        var approval=new SourceBootstrap(G(id+1),G(id),generation,new("https://source.test/private","source-"+id),Actor("source-operator-"+id),Human(human),Actor("approver-"+id),Human(human+10),D(key),claim,[G(1),G(9)],[Issuer,"https://identity.test/realms/other"],1,D('3'),Now.AddHours(-2),Now.AddHours(2));
        return new(G(id),generation,1,1,0,approval,claim,[G(1),G(9)],[Issuer,"https://identity.test/realms/other"],Now.AddHours(-1),Now.AddHours(1),false);
    }
    private static SourceOutcome<SourceGuardDecision> Guard(SourceAdmissionProposal p,IEnumerable<SourceDependencySnapshot>? roots=null,DateTimeOffset? now=null,SourceLookupState lookup=SourceLookupState.Found)=>SourceDependencyGuard.Evaluate([p.Bundle.Dependencies],roots??p.InitialGuards,lookup,now??Now);
    private static SourceCohortManifest Manifest(params Guid[] scopes)=>new(G(1400),9,D('4'),scopes.Length==0?[G(1)]:scopes.ToImmutableArray());
    private static SourceWithdrawalRequest Withdrawal(SourceDependencySnapshot root,SourceCohortManifest m)=>new(WithdrawalFormat,G(1500),G(1501),root.Pin.Key,root.Pin.Revision,root.Pin.Epoch,"fixture_withdrawal",Now,m);
    private static SourceWithdrawalPermit Candidate(Fixture f)=>new(SourceWithdrawalPurpose.CandidateConsent,f.Request.Target.Actor,f.Request.Target.Human,G(1600),[G(1)],Now.AddSeconds(-1),Now.AddMinutes(3),Candidate:f.Request.Target);
    private static (SourceWithdrawalPermit Permit,SourceAdmissionProposal Plan) Incident(){var f=new Fixture(70);var p=f.Plan();return(new(SourceWithdrawalPurpose.IndependentIncident,f.Request.Target.Actor,f.Request.Target.Human,G(1601),[G(1)],Now.AddSeconds(-1),Now.AddMinutes(3)),p);}

    [Fact] public void AdmissionIsDeterministicImmutableAndCreatesOnlyObligations(){var f=new Fixture();var p=f.Plan();var second=f.Plan();Assert.Equal(p.Bundle.Digest,second.Bundle.Digest);Assert.Equal(p.OperationDigest,second.OperationDigest);
        Assert.True(p.RequiresAudit&&p.RequiresOneShotAcquisition);Assert.Equal(6,p.InitialGuards.Length);Assert.True(Guard(p).Allowed);Assert.Equal(17,p.InitialGuards.Single(x=>x.Pin.Key.Kind==SourceDependencyKind.Source&&x.Pin.Key.Id==f.IdentitySource.Id).Pin.Key.Generation);Assert.Equal(4,p.Bundle.Target.Generation);
        Assert.Equal(Now.AddMinutes(3),p.Bundle.ValidUntil);Assert.Equal(0,f.IdentitySource.WithdrawalEpoch);Assert.Null(f.Acquisition.ConsumedByOperation);Assert.DoesNotContain("generated-person",p.ToString());}
    [Theory]
    [InlineData("self-actor")] [InlineData("self-human")] [InlineData("namespace")] [InlineData("key")] [InlineData("scope")] [InlineData("claim")] [InlineData("issuer")] [InlineData("policy")] [InlineData("service-human")]
    public void SourceEnrollmentRequiresExternalIndependentBoundedApproval(string fault){var s=new Fixture().IdentitySource;s=fault switch{
        "self-actor"=>s with{Approval=s.Approval with{Approver=s.Approval.SourceOperator}},"self-human"=>s with{Approval=s.Approval with{ApproverHuman=s.Approval.OperatorHuman}},
        "namespace"=>s with{Approval=s.Approval with{ApproverHuman=new(G(99),G(40))}},"key"=>s with{Approval=s.Approval with{KeyDigest="not-a-key"}},
        "scope"=>s with{Scopes=[G(88)]},"claim"=>s with{Claims=SourceClaim.Identity|SourceClaim.Consent},"issuer"=>s with{TargetIssuers=["https://foreign.test"]},"policy"=>s with{Approval=s.Approval with{PolicyVersion=0}},
        _=>s with{Approval=s.Approval with{Service=s.Approval.SourceOperator}}};Assert.False(Enroll(s,Now).Allowed);}
    [Fact] public void EnrollmentNeverRefreshesOrResetsExistingEpochs(){var s=new Fixture().IdentitySource;Assert.True(Enroll(s,Now).Allowed);foreach(var changed in new[]{s with{Revision=2},s with{CredentialEpoch=2},s with{WithdrawalEpoch=1},s with{Withdrawn=true},s with{ValidUntil=s.Approval.ValidUntil.AddSeconds(1)}})Assert.False(Enroll(changed,Now).Allowed);Assert.False(Enroll(s,s.ValidUntil).Allowed);}
    [Theory]
    [InlineData("identity-target")] [InlineData("target-generation")] [InlineData("source-generation")] [InlineData("scope")] [InlineData("subject-case")] [InlineData("human-space")] [InlineData("requester")]
    public void AdmissionNeverReinterpretsSourceTargetHumanOrScope(string fault){var f=new Fixture();switch(fault){
        case "identity-target":f.Identity=f.Identity with{Target=f.Identity.Target with{Actor=Actor("foreign")}};break;
        case "target-generation":f.Request=f.Request with{Target=f.Request.Target with{Generation=17}};break;
        case "source-generation":f.Identity=f.Identity with{Stamp=f.Identity.Stamp with{SourceGeneration=4}};break;
        case "scope":f.Request=f.Request with{Target=f.Request.Target with{ScopeId=G(9)}};break;
        case "subject-case":f.Identity=f.Identity with{Target=f.Identity.Target with{Actor=Actor("Generated-person-10")}};break;
        case "human-space":f.Acquisition=f.Acquisition with{Target=f.Acquisition.Target with{Human=new(G(99),G(10))}};break;
        default:f.Acquisition=f.Acquisition with{RequesterHuman=f.IdentitySource.Approval.OperatorHuman};break;
        }Assert.False(f.Admit().Allowed);}
    [Theory]
    [InlineData("format")] [InlineData("nonce")] [InlineData("recipient")] [InlineData("service")] [InlineData("key")] [InlineData("revision")] [InlineData("credential")] [InlineData("withdrawal")] [InlineData("future")] [InlineData("old-observation")] [InlineData("long-life")]
    public void AssertionAcquisitionPinsAndFiniteTimesCannotBeSubstituted(string fault){var f=new Fixture();var s=f.Identity.Stamp;f.Identity=fault switch{
        "format"=>f.Identity with{Stamp=s with{Format="merchora-review-v2/source/2"}},"nonce"=>f.Identity with{Stamp=s with{NonceDigest=D('9')}},"recipient"=>f.Identity with{Stamp=s with{RecipientDigest=D('9')}},
        "service"=>f.Identity with{Stamp=s with{Service=f.ConsentSource.Approval.Service}},"key"=>f.Identity with{Stamp=s with{KeyDigest=f.ConsentSource.Approval.KeyDigest}},"revision"=>f.Identity with{Stamp=s with{SourceRevision=2}},
        "credential"=>f.Identity with{Stamp=s with{CredentialEpoch=2}},"withdrawal"=>f.Identity with{Stamp=s with{WithdrawalEpoch=1}},"future"=>f.Identity with{Stamp=s with{IssuedAt=Now.AddSeconds(1)}},
        "old-observation"=>f.Identity with{ObservedAt=Now.AddMinutes(-6)},_=>f.Identity with{Stamp=s with{ValidUntil=Now.AddMinutes(6)}}};Assert.False(f.Admit().Allowed);}
    [Theory]
    [InlineData("missing")] [InlineData("deliberate")] [InlineData("identity-digest")] [InlineData("policy")] [InlineData("text")] [InlineData("use")] [InlineData("action")] [InlineData("duplicates")] [InlineData("auth")] [InlineData("session")]
    public void ConsentRequiresActualTrustedCeremonyAndExactIdentityPolicyUse(string fault){var f=new Fixture();f.Consent=fault switch{
        "missing"=>null!,"deliberate"=>f.Consent with{Deliberate=false},"identity-digest"=>f.Consent with{IdentityDigest=D('9')},"policy"=>f.Consent with{PolicyVersion=2},"text"=>f.Consent with{TextDigest=D('9')},
        "use"=>f.Consent with{Use=(SourceUse)99},"action"=>f.Consent with{Actions=[ReviewerLifecycleAction.BindIdentity]},"duplicates"=>f.Consent with{Actions=[ReviewerLifecycleAction.Review,ReviewerLifecycleAction.Review]},
        "auth"=>f.Consent with{AuthenticatedAt=Now.AddMinutes(-6)},_=>f.Consent with{CandidateSessionDigest="browser-cookie"}};Assert.False(f.Admit().Allowed);}
    [Fact] public void CombinedOrganizationStillNeedsSeparateSourceCredentialAndEvidence(){var f=new Fixture();f.ConsentSource=f.ConsentSource with{Approval=f.ConsentSource.Approval with{OperatorHuman=f.IdentitySource.Approval.OperatorHuman}};Assert.False(f.Admit().Allowed);
        f.Policy=f.Policy with{AllowCombinedSource=true};Assert.True(f.Admit().Allowed);f.ConsentSource=f.ConsentSource with{Approval=f.ConsentSource.Approval with{KeyDigest=f.IdentitySource.Approval.KeyDigest}};Assert.False(f.Admit().Allowed);}
    [Theory] [InlineData(0)] [InlineData(1)] [InlineData(2)]
    public void EverySourceAndAcquisitionDeadlineIsStrict(int mode){var f=new Fixture();if(mode==0)f.IdentitySource=f.IdentitySource with{Withdrawn=true};if(mode==1)f.ConsentSource=f.ConsentSource with{ValidUntil=Now};if(mode==2)f.Acquisition=f.Acquisition with{ValidUntil=Now};Assert.False(f.Admit().Allowed);}
    [Fact] public void GuardRequiresAllEpochsAndChecksDependentParticipants(){var a=new Fixture().Plan();var b=new Fixture(70).Plan();var roots=a.InitialGuards.Concat(b.InitialGuards).DistinctBy(x=>x.Pin.Key).ToArray();Assert.True(SourceDependencyGuard.Evaluate([a.Bundle.Dependencies,b.Bundle.Dependencies],roots,SourceLookupState.Found,Now).Allowed);
        var bad=b.InitialGuards.Single(x=>x.Pin.Key.Kind==SourceDependencyKind.Consent);roots=roots.Select(x=>x.Pin.Key==bad.Pin.Key?x with{Withdrawn=true}:x).ToArray();Assert.False(SourceDependencyGuard.Evaluate([a.Bundle.Dependencies,b.Bundle.Dependencies],roots,SourceLookupState.Found,Now).Allowed);Assert.True(Guard(a).Allowed);}
    [Theory] [InlineData(SourceDependencyKind.Source)] [InlineData(SourceDependencyKind.CredentialPolicy)] [InlineData(SourceDependencyKind.Consent)] [InlineData(SourceDependencyKind.Admission)]
    public void AnyDependencyEpochRevisionOrTombstoneInvalidatesOldFacts(SourceDependencyKind kind){var p=new Fixture().Plan();var chosen=p.InitialGuards.First(x=>x.Pin.Key.Kind==kind);
        foreach(var changed in new[]{chosen with{Withdrawn=true},chosen with{Pin=chosen.Pin with{Epoch=chosen.Pin.Epoch+1}},chosen with{Pin=chosen.Pin with{Revision=chosen.Pin.Revision+1}},chosen with{Pin=chosen.Pin with{Digest=D('9')}}})Assert.False(Guard(p,p.InitialGuards.Select(x=>x==chosen?changed:x)).Allowed);}
    [Fact] public void GuardDistinguishesMissingUnavailableAndExpiredWithoutFallback(){var p=new Fixture().Plan();Assert.Equal(SourceError.Unavailable,Guard(p,lookup:SourceLookupState.Unavailable).Error);Assert.Equal(SourceError.Denied,Guard(p,lookup:SourceLookupState.Missing).Error);Assert.False(Guard(p,[]).Allowed);Assert.Equal(SourceError.Expired,Guard(p,now:p.Bundle.ValidUntil).Error);Assert.False(Guard(p,p.InitialGuards.Append(p.InitialGuards[0])).Allowed);}
    [Fact] public void GuardRejectsCyclesDisconnectedRootsAndTargetRebinding(){var p=new Fixture().Plan();var admission=p.InitialGuards.Single(x=>x.Pin.Key.Kind==SourceDependencyKind.Admission);var c=p.InitialGuards.Single(x=>x.Pin.Key.Kind==SourceDependencyKind.Consent);
        Assert.False(Guard(p,p.InitialGuards.Select(x=>x==c?x with{Parents=[admission.Pin.Key]}:x)).Allowed);Assert.False(Guard(p,p.InitialGuards.Select(x=>x==admission?x with{Parents=[]}:x)).Allowed);
        var changed=p.Bundle.Dependencies with{Target=p.Bundle.Target with{ScopeId=G(9)}};Assert.False(SourceDependencyGuard.Evaluate([changed],p.InitialGuards,SourceLookupState.Found,Now).Allowed);}
    [Fact] public void ExactAdmissionReplayRequiresCurrentGuardAndNoFreshConsumption(){var f=new Fixture();var p=f.Plan();Assert.False(f.Admit(original:p,guards:p.InitialGuards).Allowed);f.Acquisition=f.Acquisition with{ConsumedByOperation=f.Request.OperationId};
        var replay=f.Admit(original:p,guards:p.InitialGuards);Assert.True(replay.Replayed);Assert.Same(p,replay.Proposal);Assert.False(f.Admit(original:p).Allowed);
        Assert.False(f.Admit().Allowed);Assert.True(f.Admit(Now.AddSeconds(130),p,p.InitialGuards).Replayed);f.Request=f.Request with{Actions=[ReviewerLifecycleAction.ValidateMfa]};Assert.Equal(SourceError.Conflict,f.Admit(original:p,guards:p.InitialGuards).Error);}
    [Fact] public void CanonicalDigestsAreOrderCultureAndUtcOffsetStableAndLossless(){var f=new Fixture();var a=EnrollmentDigest(f.IdentitySource);var old=CultureInfo.CurrentCulture;try{CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("tr-TR");Assert.Equal(a,EnrollmentDigest(f.IdentitySource with{Scopes=f.IdentitySource.Scopes.Reverse().ToImmutableArray(),TargetIssuers=f.IdentitySource.TargetIssuers.Reverse().ToImmutableArray(),ValidFrom=f.IdentitySource.ValidFrom.ToOffset(TimeSpan.FromHours(8))}));}finally{CultureInfo.CurrentCulture=old;}
        var stamp=f.Identity.Stamp with{SourceRevision=9007199254740993};Assert.NotEqual(IdentityDigest(f.Identity with{Stamp=stamp}),IdentityDigest(f.Identity with{Stamp=stamp with{SourceRevision=9007199254740992}}));Assert.NotEqual(a,EnrollmentDigest(f.IdentitySource with{Approval=f.IdentitySource.Approval with{PolicyVersion=2}}));}
    [Fact] public void SourceSelfWithdrawalIsBoundedAuditedAndNeverClaimsExternalSuccess(){var f=new Fixture();var p=f.Plan();var root=p.InitialGuards.Single(x=>x.Pin.Key.Kind==SourceDependencyKind.Source&&x.Pin.Key.Id==f.IdentitySource.Id);var m=Manifest(G(1),G(9));
        var permit=new SourceWithdrawalPermit(SourceWithdrawalPurpose.SourceSelf,f.IdentitySource.Approval.Service,f.IdentitySource.Approval.OperatorHuman,f.IdentitySource.Approval.ApprovalId,[G(1),G(9)],Now.AddSeconds(-1),Now.AddMinutes(3),f.IdentitySource);
        var r=OfflineSourceWithdrawal.Propose(Withdrawal(root,m),root,m,permit,Now,currentGuards:p.InitialGuards);Assert.True(r.Allowed);var proposal=r.Proposal!;Assert.True(proposal.Tombstone.Withdrawn);Assert.Equal(2,proposal.Tombstone.Pin.Revision);Assert.Equal(1,proposal.Tombstone.Pin.Epoch);Assert.Equal(OfflineSourceWithdrawal.All,proposal.Required);Assert.False(proposal.ExternalSuccess);Assert.False(root.Withdrawn);
        Assert.False(Guard(p,p.InitialGuards.Select(x=>x==root?proposal.Tombstone:x)).Allowed);Assert.False(OfflineSourceWithdrawal.Propose(Withdrawal(root,m),proposal.Tombstone,m,permit,Now,proposal.Receipt).Allowed);}
    [Fact] public void CandidateCanOnlyDenyOwnExactConsentEvenAfterEligibilityExpiry(){var f=new Fixture();var p=f.Plan();var root=p.InitialGuards.Single(x=>x.Pin.Key.Kind==SourceDependencyKind.Consent);var expired=root with{ValidUntil=Now};var m=Manifest();var request=Withdrawal(expired,m) with{ReasonCode="fixture_consent_withdrawal"};Assert.True(OfflineSourceWithdrawal.Propose(request,expired,m,Candidate(f),Now).Allowed);
        Assert.False(OfflineSourceWithdrawal.Propose(request,expired,m,Candidate(f) with{Actor=Actor("foreign")},Now).Allowed);Assert.False(OfflineSourceWithdrawal.Propose(request,expired,m,Candidate(f) with{Candidate=f.Request.Target with{Generation=5}},Now).Allowed);}
    [Fact] public void IncidentWithdrawalAndExactReplayNeedIndependentCurrentScopedGuards(){var f=new Fixture();var p=f.Plan();var root=p.InitialGuards.Single(x=>x.Pin.Key.Kind==SourceDependencyKind.Consent);var m=Manifest();var request=Withdrawal(root,m);var incident=Incident();
        SourceOutcome<SourceWithdrawalProposal> Call(SourceDependencySnapshot current,SourceWithdrawalReceipt? receipt=null)=>OfflineSourceWithdrawal.Propose(request,current,m,incident.Permit,Now,receipt,[incident.Plan.Bundle.Dependencies],incident.Plan.InitialGuards);
        Assert.False(OfflineSourceWithdrawal.Propose(request,root,m,incident.Permit,Now).Allowed);var first=Call(root);Assert.True(first.Allowed);var replay=Call(first.Proposal!.Tombstone,first.Proposal.Receipt);Assert.True(replay.Replayed);Assert.Equal(first.Proposal.Receipt,replay.Proposal!.Receipt);
        Assert.False(OfflineSourceWithdrawal.Propose(request,root,m,incident.Permit,Now,callerDependencies:[p.Bundle.Dependencies],currentGuards:p.InitialGuards).Allowed);}
    [Theory] [InlineData("revision")] [InlineData("epoch")] [InlineData("manifest")] [InlineData("future")] [InlineData("reason")] [InlineData("format")] [InlineData("scope")] [InlineData("overflow")]
    public void WithdrawalNeverExpandsOrRebasesRootScopeAndOriginalOperation(string fault){var f=new Fixture();var root=f.Plan().InitialGuards.Single(x=>x.Pin.Key.Kind==SourceDependencyKind.Consent);var m=Manifest();var r=Withdrawal(root,m) with{ReasonCode="fixture_consent_withdrawal"};r=fault switch{
        "revision"=>r with{ExpectedRevision=2},"epoch"=>r with{ExpectedEpoch=1},"manifest"=>r with{Manifest=m with{IndexDigest=D('9')}},"future"=>r with{EffectiveAt=Now.AddSeconds(1)},"reason"=>r with{ReasonCode="fixture_compromise"},"format"=>r with{Format="v2"},"scope"=>r with{Manifest=Manifest(G(9))},_=>r with{ExpectedEpoch=long.MaxValue}};
        Assert.False(OfflineSourceWithdrawal.Propose(r,root,m,Candidate(f),Now).Allowed);}
    [Fact] public void EpochAndRevisionCanAdvanceToInt64MaxButCannotWrap(){var f=new Fixture();var root=f.Plan().InitialGuards.Single(x=>x.Pin.Key.Kind==SourceDependencyKind.Consent);root=root with{Pin=root.Pin with{Epoch=long.MaxValue-1,Revision=long.MaxValue-1}};var m=Manifest();var request=Withdrawal(root,m) with{ReasonCode="fixture_consent_withdrawal"};var result=OfflineSourceWithdrawal.Propose(request,root,m,Candidate(f),Now);Assert.True(result.Allowed);Assert.Equal(long.MaxValue,result.Proposal!.Receipt.Epoch);Assert.Equal(long.MaxValue,result.Proposal.Receipt.Revision);}
    [Fact] public void AllFactDiagnosticsAreRedacted(){var f=new Fixture();var p=f.Plan();SourceFact[] facts=[f.Request,f.Acquisition,f.IdentitySource,f.IdentitySource.Approval,f.Identity,f.Identity.Stamp,f.Consent,f.Policy,p,p.Bundle,p.Bundle.Dependencies,p.InitialGuards[0],p.InitialGuards[0].Pin,p.InitialGuards[0].Pin.Key,Candidate(f),Manifest()];foreach(var fact in facts){Assert.Equal(fact.GetType().Name,fact.ToString());Assert.DoesNotContain("generated-person",fact.ToString());}}
    [Theory] [InlineData("target")] [InlineData("action")] [InlineData("window")] [InlineData("dependency")] [InlineData("guard")] [InlineData("audit")] [InlineData("event")] [InlineData("null")]
    public void HistoricalAdmissionCannotBeTamperedEvenWhenDigestAndOperationMatch(string fault){var f=new Fixture();var p=f.Plan();f.Acquisition=f.Acquisition with{ConsumedByOperation=f.Request.OperationId};var changed=fault switch{
        "target"=>p with{Bundle=p.Bundle with{Target=p.Bundle.Target with{Actor=Actor("foreign")}}},"action"=>p with{Bundle=p.Bundle with{Actions=[ReviewerLifecycleAction.Revoke]}},
        "window"=>p with{Bundle=p.Bundle with{ValidUntil=p.Bundle.ValidUntil.AddSeconds(1)}},"dependency"=>p with{Bundle=p.Bundle with{Dependencies=p.Bundle.Dependencies with{Target=p.Bundle.Target with{ScopeId=G(9)}}}},
        "guard"=>p with{InitialGuards=p.InitialGuards.Select(x=>x with{ValidUntil=x.ValidUntil.AddSeconds(1)}).ToImmutableArray()},"audit"=>p with{RequiresAudit=false},"event"=>p with{ConsentEventVersion=2},_=>p with{Bundle=null!}};
        Assert.Equal(SourceError.Conflict,f.Admit(original:changed,guards:p.InitialGuards).Error);}
    [Theory] [InlineData("source")] [InlineData("consent")] [InlineData("credential")] [InlineData("acquisition")]
    public void HistoricalReplayCannotBypassCurrentEpochOrReservation(string fault){var f=new Fixture();var p=f.Plan();f.Acquisition=f.Acquisition with{ConsumedByOperation=f.Request.OperationId};var kind=fault switch{"source"=>SourceDependencyKind.Source,"consent"=>SourceDependencyKind.Consent,_=>SourceDependencyKind.CredentialPolicy};
        var rows=p.InitialGuards.Select(x=>x.Pin.Key.Kind==kind?x with{Withdrawn=true}:x).ToArray();if(fault=="acquisition"){f.Acquisition=f.Acquisition with{ConsumedByOperation=G(9999)};rows=p.InitialGuards.ToArray();}Assert.False(f.Admit(original:p,guards:rows).Allowed);}
    [Theory] [InlineData("scopes")] [InlineData("issuers")] [InlineData("actions")] [InlineData("default")]
    public void CollectionsAreBoundedClosedAndCopiedByImmutableValues(string fault){var f=new Fixture();switch(fault){
        case "scopes":f.IdentitySource=f.IdentitySource with{Scopes=Enumerable.Range(1,33).Select(G).ToImmutableArray()};break;
        case "issuers":f.IdentitySource=f.IdentitySource with{TargetIssuers=[Issuer,Issuer]};break;
        case "actions":f.Request=f.Request with{Actions=[(ReviewerLifecycleAction)99]};break;
        default:f.Policy=f.Policy with{Actions=default};break;}Assert.False(f.Admit().Allowed);}
    [Fact] public void MissingAndDefaultInputsNeverCreateAProposal(){Assert.False(Enroll(null,Now).Allowed);Assert.Null(IdentityDigest(null));Assert.Null(ConsentDigest(null));Assert.False(OfflineSourceAdmission.Admit(null,null,null,null,null,null,null,Now).Allowed);
        Assert.False(SourceDependencyGuard.Evaluate(null,null,SourceLookupState.Found,Now).Allowed);Assert.False(SourceDependencyGuard.Evaluate([],[],SourceLookupState.Found,Now).Allowed);Assert.False(OfflineSourceWithdrawal.Propose(null,null,null,null,Now).Allowed);}
    [Fact] public void CohortOrderIsStableButGenerationAndVersionNeverAlias(){var m=Manifest(G(1),G(9));Assert.Equal(OfflineSourceWithdrawal.ManifestDigest(m),OfflineSourceWithdrawal.ManifestDigest(m with{Scopes=m.Scopes.Reverse().ToImmutableArray()}));
        var f=new Fixture();var root=f.Plan().InitialGuards.Single(x=>x.Pin.Key.Kind==SourceDependencyKind.Consent);var request=Withdrawal(root,Manifest()) with{ReasonCode="fixture_consent_withdrawal"};Assert.NotEqual(OfflineSourceWithdrawal.CommandDigest(request,Candidate(f)),OfflineSourceWithdrawal.CommandDigest(request with{Root=root.Pin.Key with{Generation=17}},Candidate(f)));}
    [Fact] public void SourceWithdrawalRequiresCurrentCredentialAndNormalizedSourceEpoch(){var f=new Fixture();var p=f.Plan();var root=p.InitialGuards.Single(x=>x.Pin.Key.Kind==SourceDependencyKind.Source&&x.Pin.Key.Id==f.IdentitySource.Id);var m=Manifest(G(1),G(9));var permit=new SourceWithdrawalPermit(SourceWithdrawalPurpose.SourceSelf,f.IdentitySource.Approval.Service,f.IdentitySource.Approval.OperatorHuman,f.IdentitySource.Approval.ApprovalId,[G(1),G(9)],Now.AddSeconds(-1),Now.AddMinutes(3),f.IdentitySource);
        Assert.False(OfflineSourceWithdrawal.Propose(Withdrawal(root,m),root,m,permit,Now).Allowed);
        var revoked=p.InitialGuards.Select(x=>x.Pin.Key.Kind==SourceDependencyKind.CredentialPolicy?x with{Pin=x.Pin with{Epoch=2}}:x);Assert.False(OfflineSourceWithdrawal.Propose(Withdrawal(root,m),root,m,permit,Now,currentGuards:revoked).Allowed);
        var inconsistent=root with{Pin=root.Pin with{Revision=2}};Assert.False(OfflineSourceWithdrawal.Propose(Withdrawal(inconsistent,m),inconsistent,m,permit,Now,currentGuards:p.InitialGuards).Allowed);}
    [Fact] public void WithdrawalReplayCannotChangeManifestEventOrEpochAndLosesCallerCoverage(){var f=new Fixture();var root=f.Plan().InitialGuards.Single(x=>x.Pin.Key.Kind==SourceDependencyKind.Consent);var m=Manifest();var request=Withdrawal(root,m);var incident=Incident();
        var first=OfflineSourceWithdrawal.Propose(request,root,m,incident.Permit,Now,callerDependencies:[incident.Plan.Bundle.Dependencies],currentGuards:incident.Plan.InitialGuards).Proposal!;
        foreach(var changed in new[]{first.Receipt with{EventId=G(9999)},first.Receipt with{Epoch=99},first.Receipt with{ManifestDigest=D('9')}})Assert.False(OfflineSourceWithdrawal.Propose(request,first.Tombstone,m,incident.Permit,Now,changed,[incident.Plan.Bundle.Dependencies],incident.Plan.InitialGuards).Allowed);
        Assert.False(OfflineSourceWithdrawal.Propose(request,first.Tombstone,m,incident.Permit,Now,first.Receipt,[incident.Plan.Bundle.Dependencies],incident.Plan.InitialGuards.Select(x=>x with{Withdrawn=true})).Allowed);}
    [Fact] public void GuardHasNoPositiveEmptyFallbackAndCapsParticipantsAndSnapshots(){var p=new Fixture().Plan();Assert.False(SourceDependencyGuard.Evaluate(Enumerable.Repeat(p.Bundle.Dependencies,33),p.InitialGuards,SourceLookupState.Found,Now).Allowed);Assert.False(Guard(p,Enumerable.Repeat(p.InitialGuards[0],257)).Allowed);
        var s=p.Bundle.Dependencies with{Pins=default};Assert.False(SourceDependencyGuard.Evaluate([s],p.InitialGuards,SourceLookupState.Found,Now).Allowed);}
    [Fact] public void ACurrentProjectionCannotExtendTheImmutableAdmissionHorizon(){var p=new Fixture().Plan();var extended=p.InitialGuards.Select(x=>x with{ValidUntil=Now.AddHours(1)}).ToArray();Assert.False(Guard(p,extended).Allowed);Assert.Equal(SourceError.Expired,Guard(p,extended,Now.AddMinutes(4)).Error);}
    [Fact] public void SourceEventVersionComparisonIsPureAndExact(){var f=new Fixture();var stamp=f.Identity.Stamp;var hash=IdentityDigest(f.Identity)!;var first=SourceEventReplay.Classify(stamp,f.Identity.Target,SourceClaim.Identity,hash,null,SourceLookupState.Missing);Assert.Equal(SourceEventDisposition.New,first.Proposal!.Disposition);var head=first.Proposal.Next;
        Assert.True(SourceEventReplay.Classify(stamp,f.Identity.Target,SourceClaim.Identity,hash,head,SourceLookupState.Found).Replayed);Assert.Equal(SourceError.Conflict,SourceEventReplay.Classify(stamp,f.Identity.Target,SourceClaim.Identity,D('9'),head,SourceLookupState.Found).Error);
        var newer=SourceEventReplay.Classify(stamp with{EventVersion=2},f.Identity.Target,SourceClaim.Identity,D('9'),head,SourceLookupState.Found);Assert.Equal(SourceEventDisposition.NewVersion,newer.Proposal!.Disposition);Assert.Equal(1,head.Version);Assert.False(SourceEventReplay.Classify(stamp,f.Identity.Target,SourceClaim.Identity,hash,newer.Proposal.Next,SourceLookupState.Found).Allowed);}
    [Theory] [InlineData("source")] [InlineData("generation")] [InlineData("kind")] [InlineData("target")] [InlineData("unavailable")]
    public void SourceEventReplayCannotCrossIdentityOrUseMissingAsUnavailable(string fault){var f=new Fixture();var stamp=f.Identity.Stamp;var h=IdentityDigest(f.Identity)!;var head=new SourceEventHead(stamp.SourceId,stamp.SourceGeneration,SourceClaim.Identity,stamp.EventId,1,f.Identity.Target,h);head=fault switch{
        "source"=>head with{SourceId=G(9999)},"generation"=>head with{SourceGeneration=4},"kind"=>head with{Kind=SourceClaim.Consent},"target"=>head with{Target=head.Target with{Actor=Actor("foreign")}},_=>head};
        var result=SourceEventReplay.Classify(stamp,f.Identity.Target,SourceClaim.Identity,h,head,fault=="unavailable"?SourceLookupState.Unavailable:SourceLookupState.Found);Assert.False(result.Allowed);if(fault=="unavailable")Assert.Equal(SourceError.Unavailable,result.Error);}
}
