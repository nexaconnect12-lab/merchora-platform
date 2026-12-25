using static Merchora.Application.Sources.SourceAdmissionRules;

namespace Merchora.Application.Sources;

// An obligation-bearing proposal, never a committed denial/audit receipt or an
// acknowledgment of session/provider effects. Persistence must prove one transaction.
public static class OfflineSourceWithdrawal
{
    public const SourceWithdrawalObligation All=SourceWithdrawalObligation.Tombstone|SourceWithdrawalObligation.Reservation|
        SourceWithdrawalObligation.Audit|SourceWithdrawalObligation.Receipt|SourceWithdrawalObligation.RecoveryFence|SourceWithdrawalObligation.Manifest|SourceWithdrawalObligation.Outbox;
    private static bool Manifest(SourceCohortManifest? m)=>m is not null&&m.Id!=Guid.Empty&&m.IndexRevision>0&&Digest(m.IndexDigest)&&Scopes(m.Scopes);
    public static string? ManifestDigest(SourceCohortManifest? m)=>!Manifest(m)?null:Hash("merchora-review-source/cohort/1",new{id=I(m!.Id),revision=N(m.IndexRevision),m.IndexDigest,scopes=OrderedScopes(m.Scopes)});
    private static bool Request(SourceWithdrawalRequest? r)=>r is not null&&r.Format==WithdrawalFormat&&r.OperationId!=Guid.Empty&&r.EventId!=Guid.Empty&&Key(r.Root)&&r.Root.Kind!=SourceDependencyKind.CredentialPolicy&&
        r.ExpectedRevision>0&&r.ExpectedRevision<long.MaxValue&&r.ExpectedEpoch>=0&&r.ExpectedEpoch<long.MaxValue&&r.ReasonCode is "fixture_withdrawal" or "fixture_compromise" or "fixture_consent_withdrawal"&&Time(r.EffectiveAt)&&Manifest(r.Manifest);
    private static bool Permit(SourceWithdrawalPermit? p,SourceDependencySnapshot root,SourceCohortManifest cohort,DateTimeOffset now,
        IEnumerable<SourceDependencySet>? callerDependencies,IEnumerable<SourceDependencySnapshot>? currentGuards)
    {
        if(p is null||!Enum.IsDefined(p.Purpose)||!Identity(p.Actor)||!Human(p.Human)||p.ApprovalId==Guid.Empty||!Scopes(p.Scopes)||!cohort.Scopes.All(p.Scopes.Contains)||
            !Window(p.ValidFrom,p.ValidUntil,now)||p.ValidUntil-p.ValidFrom>TimeSpan.FromMinutes(5))return false;
        if(root.Target is {} target&&(cohort.Scopes.Length!=1||cohort.Scopes[0]!=target.ScopeId))return false;
        if(p.Purpose==SourceWithdrawalPurpose.SourceSelf){var s=p.ServiceEnrollment;
            var credentials=currentGuards?.Take(257).ToArray();
            return p.Candidate is null&&Current(s,now)&&root.Pin.Key.Kind==SourceDependencyKind.Source&&root.Pin.Key.Id==s!.Id&&root.Pin.Key.Generation==s.Generation&&!root.Withdrawn&&
                root.Pin.Digest==EnrollmentDigest(s)&&p.Actor==s.Approval.Service&&p.Human==s.Approval.OperatorHuman&&p.ApprovalId==s.Approval.ApprovalId&&
                root.Pin.Revision==s.Revision&&root.Pin.Epoch==s.WithdrawalEpoch&&cohort.Scopes.All(s.Scopes.Contains)&&p.ValidUntil<=s.ValidUntil&&
                credentials is {Length:>=1 and <=256}&&credentials.All(SourceDependencyGuard.SnapshotShape)&&credentials.Select(x=>x.Pin.Key).Distinct().Count()==credentials.Length&&
                credentials.Any(c=>c.Pin.Key==new SourceDependencyKey(SourceDependencyKind.CredentialPolicy,s.Id,s.Generation)&&c.Pin.Revision==s.Approval.PolicyVersion&&c.Pin.Epoch==s.CredentialEpoch&&c.Pin.Digest==CredentialDigest(s)&&!c.Withdrawn&&Window(c.ValidFrom,c.ValidUntil,now));}
        if(p.Purpose==SourceWithdrawalPurpose.CandidateConsent)return !root.Withdrawn&&p.ServiceEnrollment is null&&root.Pin.Key.Kind==SourceDependencyKind.Consent&&Target(p.Candidate)&&p.Candidate==root.Target&&p.Actor==p.Candidate!.Actor&&p.Human==p.Candidate.Human;
        if(p.ServiceEnrollment is not null||p.Candidate is not null||callerDependencies is null)return false;
        var required=callerDependencies.Take(33).ToArray();
        return required.Length is >=1 and <=32&&required.All(x=>x is not null&&Target(x.Target)&&x.Target.Actor==p.Actor&&x.Target.Human==p.Human&&cohort.Scopes.Contains(x.Target.ScopeId))&&
            cohort.Scopes.All(scope=>required.Any(x=>x.Target.ScopeId==scope))&&SourceDependencyGuard.Evaluate(required,currentGuards,SourceLookupState.Found,now).Allowed;
    }
    public static string? CommandDigest(SourceWithdrawalRequest? request,SourceWithdrawalPermit? permit)=>!Request(request)||permit is null||!Identity(permit.Actor)||!Enum.IsDefined(permit.Purpose)?null:
        Hash(WithdrawalFormat,new{family="SourceWithdrawal",operation=I(request!.OperationId),eventId=I(request.EventId),actor=A(permit.Actor),purpose=permit.Purpose.ToString(),
            root=new{kind=request.Root.Kind.ToString(),id=I(request.Root.Id),generation=N(request.Root.Generation)},revision=N(request.ExpectedRevision),epoch=N(request.ExpectedEpoch),request.ReasonCode,effective=T(request.EffectiveAt),manifest=ManifestDigest(request.Manifest)});
    public static SourceOutcome<SourceWithdrawalProposal> Propose(SourceWithdrawalRequest? request,SourceDependencySnapshot? root,
        SourceCohortManifest? currentManifest,SourceWithdrawalPermit? permit,DateTimeOffset now,SourceWithdrawalReceipt? original=null,
        IEnumerable<SourceDependencySet>? callerDependencies=null,IEnumerable<SourceDependencySnapshot>? currentGuards=null)
    {
        if(!Request(request)||!SourceDependencyGuard.SnapshotShape(root)||!Manifest(currentManifest)||!Time(now))return new(SourceError.Invalid,null);
        var r=request!;var current=root!;var manifest=currentManifest!;
        if(!Permit(permit,current,manifest,now,callerDependencies,currentGuards))return new(SourceError.Denied,null);
        var command=CommandDigest(r,permit)!;
        if(r.Root!=current.Pin.Key||ManifestDigest(r.Manifest)!=ManifestDigest(manifest))return new(SourceError.Conflict,null);
        if(r.EffectiveAt>now||r.EffectiveAt<current.ValidFrom)return new(SourceError.Invalid,null);
        if(permit!.Purpose==SourceWithdrawalPurpose.CandidateConsent&&r.ReasonCode!="fixture_consent_withdrawal")return new(SourceError.Denied,null);
        if(original is not null){
            if(original.Format!=WithdrawalFormat||original.OperationId!=r.OperationId||original.EventId!=r.EventId||original.Actor!=permit.Actor||original.Purpose!=permit.Purpose||original.Root!=r.Root||
                original.CommandDigest!=command||original.Revision!=r.ExpectedRevision+1||original.Epoch!=r.ExpectedEpoch+1||original.EffectiveAt!=r.EffectiveAt||original.ManifestDigest!=ManifestDigest(manifest))return new(SourceError.Conflict,null);
            // Do not return a fabricated/future receipt or a tombstone for another state.
            if(!current.Withdrawn||current.Pin.Revision<original.Revision||current.Pin.Epoch<original.Epoch)return new(SourceError.Conflict,null);
            return new(null,new(current,original,manifest,All),true);
        }
        if(current.Withdrawn||r.ExpectedRevision!=current.Pin.Revision||r.ExpectedEpoch!=current.Pin.Epoch)return new(SourceError.Conflict,null);
        if(now-r.EffectiveAt>TimeSpan.FromMinutes(5))return new(SourceError.Invalid,null);
        var next=current with{Pin=current.Pin with{Revision=current.Pin.Revision+1,Epoch=current.Pin.Epoch+1},Withdrawn=true};
        var receipt=new SourceWithdrawalReceipt(WithdrawalFormat,r.OperationId,r.EventId,permit.Actor,permit.Purpose,r.Root,command,next.Pin.Revision,next.Pin.Epoch,r.EffectiveAt,ManifestDigest(manifest)!);
        return new(null,new(next,receipt,manifest,All));
    }
}
