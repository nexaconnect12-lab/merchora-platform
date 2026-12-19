using System.Collections.Immutable;
using static Merchora.Application.Sources.SourceAdmissionRules;

namespace Merchora.Application.Sources;

public static class OfflineSourceAdmission
{
    private static bool Acquisition(SourceAcquisition? q,DateTimeOffset now,bool replay)=>q is not null&&q.Id!=Guid.Empty&&Digest(q.NonceDigest)&&Digest(q.RecipientDigest)&&Target(q.Target)&&Human(q.RequesterHuman)&&
        q.RequesterHuman.NamespaceId==q.Target.Human.NamespaceId&&q.RequesterHuman!=q.Target.Human&&Digest(q.OperatorSessionDigest)&&Time(q.CreatedAt)&&Time(q.ValidUntil)&&Time(now)&&q.CreatedAt<=now&&q.CreatedAt<q.ValidUntil&&(replay||now<q.ValidUntil)&&q.ValidUntil-q.CreatedAt<=TimeSpan.FromSeconds(120);
    private static bool Matches(SourceAssertionStamp s,SourceEnrollment source,SourceClaim kind,SourceAcquisition q,DateTimeOffset now)=>Current(source,now)&&
        (source.Claims&kind)==kind&&source.Scopes.Contains(q.Target.ScopeId)&&source.TargetIssuers.Contains(q.Target.Actor.Issuer)&&
        s.SourceId==source.Id&&s.SourceGeneration==source.Generation&&s.SourceRevision==source.Revision&&s.CredentialEpoch==source.CredentialEpoch&&s.WithdrawalEpoch==source.WithdrawalEpoch&&
        s.Service==source.Approval.Service&&s.KeyDigest==source.Approval.KeyDigest&&s.RequestId==q.Id&&s.NonceDigest==q.NonceDigest&&s.RecipientDigest==q.RecipientDigest&&
        s.IssuedAt>=q.CreatedAt&&s.IssuedAt>=source.ValidFrom&&s.ValidUntil<=source.ValidUntil&&Window(s.IssuedAt,s.ValidUntil,now)&&
        source.Approval.OperatorHuman.NamespaceId==q.Target.Human.NamespaceId&&source.Approval.OperatorHuman!=q.Target.Human&&source.Approval.ApproverHuman!=q.Target.Human&&source.Approval.OperatorHuman!=q.RequesterHuman;
    private static bool Policy(SourceConsentPolicy? p,DateTimeOffset now)=>p is not null&&p.Id!=Guid.Empty&&p.Version>0&&p.TextId!=Guid.Empty&&p.TextVersion>0&&Digest(p.TextDigest)&&Enum.IsDefined(p.Use)&&Actions(p.Actions)&&p.ApprovalId!=Guid.Empty&&Window(p.ValidFrom,p.ValidUntil,now);
    public static SourceOutcome<SourceAdmissionProposal> Admit(SourceAdmissionRequest? request,SourceAcquisition? acquisition,
        SourceIdentityAssertion? identity,SourceConsentAssertion? consent,SourceEnrollment? identitySource,SourceEnrollment? consentSource,
        SourceConsentPolicy? policy,DateTimeOffset now,SourceAdmissionProposal? original=null,IEnumerable<SourceDependencySnapshot>? currentGuards=null)
    {
        if(request is null||request.OperationId==Guid.Empty||request.AdmissionId==Guid.Empty||!Target(request.Target)||!Enum.IsDefined(request.Use)||!Actions(request.Actions)||
            !Acquisition(acquisition,now,original is not null)||identity is null||consent is null||IdentityDigest(identity) is not {} identityDigest||ConsentDigest(consent) is not {} consentDigest||
            !EnrollmentShape(identitySource)||!EnrollmentShape(consentSource)||!Policy(policy,now))return new(SourceError.Invalid,null);
        var q=acquisition!;var si=identitySource!;var sc=consentSource!;var p=policy!;
        if(request.Target!=q.Target||identity.Target!=q.Target||consent.Target!=q.Target||!Matches(identity.Stamp,si,SourceClaim.Identity,q,now)||!Matches(consent.Stamp,sc,SourceClaim.Consent,q,now)||
            identity.AssurancePolicyVersion!=si.Approval.PolicyVersion||consent.IdentityDigest!=identityDigest||consent.PolicyId!=p.Id||consent.PolicyVersion!=p.Version||consent.TextId!=p.TextId||consent.TextVersion!=p.TextVersion||consent.TextDigest!=p.TextDigest||
            consent.Use!=p.Use||request.Use!=p.Use||!consent.Actions.All(p.Actions.Contains)||!request.Actions.All(consent.Actions.Contains)||consent.AuthenticatedAt<q.CreatedAt||consent.RecordedAt>now||
            identity.Stamp.EventId==consent.Stamp.EventId||si.Id==sc.Id||si.Approval.Service==sc.Approval.Service||si.Approval.KeyDigest==sc.Approval.KeyDigest||
            !p.AllowCombinedSource&&si.Approval.OperatorHuman==sc.Approval.OperatorHuman)return new(SourceError.Denied,null);
        var from=new[]{identity.Stamp.IssuedAt,consent.Stamp.IssuedAt,p.ValidFrom}.Max();
        var until=new[]{identity.Stamp.ValidUntil,consent.Stamp.ValidUntil,si.ValidUntil,sc.ValidUntil,p.ValidUntil}.Min();
        if(!Window(from,until,now))return new(SourceError.Expired,null);
        var operation=Hash("merchora-review-source/admit-operation/1",new{operation=I(request.OperationId),admission=I(request.AdmissionId),target=TargetValue(request.Target),use=request.Use.ToString(),actions=OrderedActions(request.Actions),
            identityDigest,consentDigest,identityEnrollment=EnrollmentDigest(si),consentEnrollment=EnrollmentDigest(sc),policy=I(p.Id),version=N(p.Version),p.AllowCombinedSource,policyApproval=I(p.ApprovalId),
            policyActions=OrderedActions(p.Actions),policyFrom=T(p.ValidFrom),policyUntil=T(p.ValidUntil),request=I(q.Id),q.NonceDigest,q.RecipientDigest,requester=H(q.RequesterHuman),q.OperatorSessionDigest,created=T(q.CreatedAt),deadline=T(q.ValidUntil)});
        var digest=Hash(AdmissionFormat,new{operation,revision="1",from=T(from),until=T(until)});
        if(original is null&&q.ConsumedByOperation is not null||original is not null&&q.ConsumedByOperation!=request.OperationId)return new(SourceError.Conflict,null);
        var roots=new List<SourceDependencySnapshot>();
        foreach(var s in new[]{si,sc}.DistinctBy(x=>(x.Id,x.Generation))){
            var credential=new SourceDependencyPin(new(SourceDependencyKind.CredentialPolicy,s.Id,s.Generation),s.Approval.PolicyVersion,s.CredentialEpoch,
                CredentialDigest(s)!);
            roots.Add(new(credential,s.ValidFrom,s.ValidUntil,false,[]));
            roots.Add(new(new(new(SourceDependencyKind.Source,s.Id,s.Generation),s.Revision,s.WithdrawalEpoch,EnrollmentDigest(s)!),s.ValidFrom,s.ValidUntil,false,[credential.Key]));
        }
        var consentKey=new SourceDependencyKey(SourceDependencyKind.Consent,consent.ConsentId,q.Target.Generation);
        roots.Add(new(new(consentKey,consent.ConsentVersion,consent.WithdrawalEpoch,consentDigest),from,until,false,[new(SourceDependencyKind.Source,sc.Id,sc.Generation)],q.Target,request.Use));
        roots.Add(new(new(new(SourceDependencyKind.Admission,request.AdmissionId,q.Target.Generation),1,0,digest),from,until,false,[new(SourceDependencyKind.Source,si.Id,si.Generation),consentKey],q.Target,request.Use));
        var ordered=roots.OrderBy(x=>Order(x.Pin.Key),StringComparer.Ordinal).ToImmutableArray();
        var dependencies=new SourceDependencySet(DependencyFormat,q.Target,request.Use,digest,from,until,ordered.Select(x=>x.Pin).ToImmutableArray());
        var bundle=new SourceAdmissionBundle(AdmissionFormat,request.AdmissionId,1,request.OperationId,q.Target,request.Use,request.Actions.Order().ToImmutableArray(),identityDigest,consentDigest,digest,from,until,dependencies);
        var proposed=new SourceAdmissionProposal(bundle,ordered,operation,identity.Stamp.EventId,identity.Stamp.EventVersion,consent.Stamp.EventId,consent.Stamp.EventVersion);
        if(original is not null){
            if(!Same(original,proposed))return new(SourceError.Conflict,null);
            var guard=SourceDependencyGuard.Evaluate([original.Bundle.Dependencies],currentGuards,SourceLookupState.Found,now);
            if(!guard.Allowed)return new(guard.Error,null);
            return new(null,original,true);
        }
        return new(null,proposed);
    }
    private static bool Same(SourceAdmissionProposal a,SourceAdmissionProposal b){
        var x=a.Bundle;var y=b.Bundle;if(x is null||x.Dependencies is null||a.InitialGuards.IsDefault||x.Actions.IsDefault||x.Dependencies.Pins.IsDefault)return false;
        if(x.Format!=y.Format||x.Id!=y.Id||x.Revision!=y.Revision||x.OperationId!=y.OperationId||x.Target!=y.Target||x.Use!=y.Use||!x.Actions.SequenceEqual(y.Actions)||x.IdentityDigest!=y.IdentityDigest||x.ConsentDigest!=y.ConsentDigest||x.Digest!=y.Digest||x.ValidFrom!=y.ValidFrom||x.ValidUntil!=y.ValidUntil||
            a.OperationDigest!=b.OperationDigest||a.IdentityEventId!=b.IdentityEventId||a.IdentityEventVersion!=b.IdentityEventVersion||a.ConsentEventId!=b.ConsentEventId||a.ConsentEventVersion!=b.ConsentEventVersion||!a.RequiresAudit||!a.RequiresOneShotAcquisition)return false;
        var d=x.Dependencies;var e=y.Dependencies;
        if(d.Format!=e.Format||d.Target!=e.Target||d.Use!=e.Use||d.AdmissionDigest!=e.AdmissionDigest||d.ValidFrom!=e.ValidFrom||d.ValidUntil!=e.ValidUntil||!d.Pins.SequenceEqual(e.Pins)||a.InitialGuards.Length!=b.InitialGuards.Length)return false;
        return a.InitialGuards.Zip(b.InitialGuards).All(pair=>pair.First is {} f&&SourceDependencyGuard.SnapshotShape(f)&&f.Pin==pair.Second.Pin&&f.ValidFrom==pair.Second.ValidFrom&&f.ValidUntil==pair.Second.ValidUntil&&f.Withdrawn==pair.Second.Withdrawn&&f.Target==pair.Second.Target&&f.Use==pair.Second.Use&&f.Parents.SequenceEqual(pair.Second.Parents));
    }
}
