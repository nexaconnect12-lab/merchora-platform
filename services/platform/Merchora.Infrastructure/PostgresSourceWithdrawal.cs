using System.Collections.Immutable;
using System.Globalization;
using Merchora.Application.Sources;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed partial class PostgresSourceStore
{
    private async Task<SourceWithdrawalPermit?> Permit(PlatformDbContext db,Guid id,SourceStoreCaller caller,CancellationToken ct){var p=await Trust<SourceWithdrawalPermit>(db,SourceStorageCodec.PermitKey(id),2,ct);
        return p is not null&&p.Actor==caller.Actor&&p.Human==caller.Human&&p.Scopes.All(scopes.Contains)?p:null;}
    private async Task<(SourceCohortManifest Fact,Guid[] Members)> Cohort(PlatformDbContext db,SourceDependencySnapshot root,CancellationToken ct){
        var key=SourceStorageCodec.Key(root.Pin.Key);var members=await db.Set<SourceDependencyRow>().AsNoTracking().Where(x=>x.RootKey==key).Select(x=>x.AdmissionId).Distinct().Take(129).ToArrayAsync(ct);if(members.Length>128)throw new InvalidOperationException();
        Guid[] covered;
        if(root.Target is {} target)covered=[target.ScopeId];else{
            var s=await Trust<SourceEnrollment>(db,SourceStorageCodec.EnrollmentKey(root.Pin.Key.Id,root.Pin.Key.Generation),0,ct);if(s is null)throw new InvalidOperationException();covered=s.Scopes.ToArray();}
        if(covered.Any(x=>!scopes.Contains(x)))throw new UnauthorizedAccessException();
        members=members.OrderBy(x=>x.ToString("D"),StringComparer.Ordinal).ToArray();
        var digest=SourceStorageCodec.Hash("source-cohort/1/"+key+"/"+string.Join('/',members.Select(x=>x.ToString("D")))+"/"+string.Join('/',covered.OrderBy(x=>x.ToString("D"),StringComparer.Ordinal).Select(x=>x.ToString("D"))));
        return(new(root.Pin.Key.Id,members.LongLength+1,digest,covered.OrderBy(x=>x.ToString("D"),StringComparer.Ordinal).ToImmutableArray()),members);
    }
    public async Task<SourceOutcome<SourceCohortManifest>> ManifestAsync(SourceStoreCaller caller,Guid permitId,SourceDependencyKey rootKey,IEnumerable<SourceDependencySet>? callerDependencies=null,CancellationToken ct=default){var result=await PreviewWithdrawalAsync(caller,permitId,rootKey,callerDependencies,ct);return new(result.Error,result.Proposal?.Manifest,result.Replayed);}
    public async Task<SourceOutcome<SourceWithdrawalSelection>> PreviewWithdrawalAsync(SourceStoreCaller caller,Guid permitId,SourceDependencyKey rootKey,IEnumerable<SourceDependencySet>? callerDependencies=null,CancellationToken ct=default){
        if(role!=SourceStorageRole.Withdrawal||!Caller(caller))return new(SourceError.Denied,null);using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(10));ct=timeout.Token;
        try{await using var db=Db();await Begin(db,null,ct);var permit=await Permit(db,permitId,caller,ct);if(permit is null)return new(SourceError.Denied,null);
            callerDependencies=await ServiceWithdrawalDependencies(db,callerDependencies,ct);SourceGuardRow? row;
            if(requireServiceAuth){var keys=callerDependencies.SelectMany(d=>d.Pins.Select(p=>p.Key)).Append(rootKey).ToList();if(permit.ServiceEnrollment is {} service)keys.Add(new(SourceDependencyKind.CredentialPolicy,service.Id,service.Generation));row=(await Roots(db,keys,true,null,ct)).SingleOrDefault(x=>x.Key==SourceStorageCodec.Key(rootKey));}
            else row=await db.Set<SourceGuardRow>().AsNoTracking().SingleOrDefaultAsync(x=>x.Key==SourceStorageCodec.Key(rootKey),ct);
            if(row is null)return new(SourceError.Denied,null);var root=Fact(row);var cohort=await Cohort(db,root,ct);
            if(!await ServiceAuthorize(db,caller,"withdraw",permitId,cohort.Fact.Scopes,rootKey,ct))return new(SourceError.Denied,null);
            // Preview is not a withdrawal. It discloses only a covered immutable index
            // digest, never member identity/provenance; command validates again locked.
            if(!Enum.IsDefined(permit.Purpose)||!cohort.Fact.Scopes.All(permit.Scopes.Contains)||permit.ValidFrom>Now()||permit.ValidUntil<=Now()||permit.ValidUntil-permit.ValidFrom>TimeSpan.FromMinutes(5))return new(SourceError.Denied,null);
            if(permit.Purpose==SourceWithdrawalPurpose.SourceSelf){var s=permit.ServiceEnrollment;
                if(!SourceAdmissionRules.Current(s,Now())||root.Withdrawn||rootKey.Kind!=SourceDependencyKind.Source||s!.Id!=rootKey.Id||s.Generation!=rootKey.Generation||permit.Actor!=s.Approval.Service||permit.Human!=s.Approval.OperatorHuman||root.Pin.Digest!=SourceAdmissionRules.EnrollmentDigest(s))return new(SourceError.Denied,null);
                var credentialRows=await Roots(db,[new(SourceDependencyKind.CredentialPolicy,s.Id,s.Generation)],false,null,ct);if(credentialRows.Length!=1)return new(SourceError.Denied,null);var c=Fact(credentialRows[0]);if(c.Withdrawn||c.Pin.Epoch!=s.CredentialEpoch||c.Pin.Digest!=SourceAdmissionRules.CredentialDigest(s)||c.ValidFrom>Now()||c.ValidUntil<=Now())return new(SourceError.Denied,null);
            }
            if(permit.Purpose==SourceWithdrawalPurpose.CandidateConsent&&(root.Withdrawn||rootKey.Kind!=SourceDependencyKind.Consent||permit.Candidate!=root.Target))return new(SourceError.Denied,null);
            if(permit.Purpose==SourceWithdrawalPurpose.IndependentIncident){var required=callerDependencies?.Take(33).ToArray()??[];
                if(required.Length is <1 or >32||required.Any(s=>s is null||!SourceAdmissionRules.Target(s.Target)||s.Pins.IsDefault||s.Target.Actor!=permit.Actor||s.Target.Human!=permit.Human)||cohort.Fact.Scopes.Any(s=>!required.Any(d=>d.Target.ScopeId==s)))return new(SourceError.Denied,null);
                var current=await Roots(db,required.SelectMany(x=>x.Pins.Select(p=>p.Key)),false,null,ct);if(!SourceDependencyGuard.Evaluate(required,current.Select(Fact),SourceLookupState.Found,Now()).Allowed||!await HeadsCurrent(db,required,ct))return new(SourceError.Denied,null);
            }
            return new(null,new(rootKey,root.Pin.Revision,root.Pin.Epoch,cohort.Fact));
        }catch{return new(SourceError.Unavailable,null);}}
    public async Task<SourceStoreResult> WithdrawAsync(SourceStoreCaller caller,Guid permitId,SourceWithdrawalRequest request,IEnumerable<SourceDependencySet>? callerDependencies=null,CancellationToken ct=default){
        if(role!=SourceStorageRole.Withdrawal||!Caller(caller))return new(SourceError.Denied);var sets=callerDependencies?.Take(33).ToArray()??[];
        if(sets.Length>32||sets.Any(x=>x is null||x.Pins.IsDefault||!SourceAdmissionRules.Target(x.Target)||!scopes.Contains(x.Target.ScopeId)))return new(SourceError.Invalid);
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(10));ct=timeout.Token;
        try{await using var db=Db();await Begin(db,request.OperationId,ct);var permit=await Permit(db,permitId,caller,ct);if(permit is null)return new(SourceError.Denied);
            sets=await ServiceWithdrawalDependencies(db,sets,ct);
            var keys=sets.SelectMany(x=>x.Pins.Select(p=>p.Key)).Append(request.Root).ToList();if(permit.ServiceEnrollment is {} service)keys.Add(new(SourceDependencyKind.CredentialPolicy,service.Id,service.Generation));
            var roots=await Roots(db,keys,true,request.Root,ct);var row=roots.SingleOrDefault(x=>x.Key==SourceStorageCodec.Key(request.Root));if(row is null)return new(SourceError.Denied);var root=Fact(row);
            if(sets.Length>0&&!await HeadsCurrent(db,sets,ct))return new(SourceError.Denied);
            var cohort=await Cohort(db,root,ct);if(!await ServiceAuthorize(db,caller,"withdraw",permitId,cohort.Fact.Scopes,request.Root,ct))return new(SourceError.Denied);var existing=await db.Set<SourceOperationRow>().AsNoTracking().SingleOrDefaultAsync(x=>x.Id==request.OperationId,ct);SourceStoredReceipt? old=null;
            if(existing is not null){if(existing.Kind!=1||existing.ActorHash!=SourceStorageCodec.ActorHash(caller.Actor))return new(SourceError.Conflict);old=await Receipt(db,existing,ct);}
            var evaluated=OfflineSourceWithdrawal.Propose(request,root,cohort.Fact,permit,Now(),old?.Withdrawal,sets,roots.Select(Fact));if(!evaluated.Allowed)return new(evaluated.Error);
            if(evaluated.Replayed)return new(null,old,Replayed:true);var plan=evaluated.Proposal!;if(plan.Required!=OfflineSourceWithdrawal.All||plan.ExternalSuccess)return new(SourceError.Invalid);
            var op=new SourceOperationRow{Id=request.OperationId,EventId=request.EventId,Kind=1,ActorHash=SourceStorageCodec.ActorHash(caller.Actor),Digest=plan.Receipt.CommandDigest,TargetKey=row.Key,RecordedAt=Now()};db.Add(op);
            row.Revision=plan.Tombstone.Pin.Revision;row.Epoch=plan.Tombstone.Pin.Epoch;row.Withdrawn=true;row.WithdrawalOperation=op.Id;row.Ciphertext=SourceStorageCodec.Seal(codec,"root/"+row.Key,plan.Tombstone);
            var manifest=new SourceManifestRow{OperationId=op.Id,RootKey=row.Key,Digest=plan.Receipt.ManifestDigest,MemberCount=cohort.Members.Length,Ciphertext=SourceStorageCodec.Seal(codec,"manifest/"+op.Id.ToString("D"),plan.Manifest)};db.Add(manifest);
            for(var n=0;n<cohort.Members.Length;n++)db.Add(new SourceManifestMemberRow{OperationId=op.Id,Ordinal=n,AdmissionId=cohort.Members[n]});
            var receipt=new SourceStoredReceipt(op.Id,op.EventId,1,op.ActorHash,op.Digest,op.RecordedAt,plan.Receipt);
            AddHistory(db,op,receipt,new{format="source-audit/1",op.Id,op.EventId,op.ActorHash,op.Digest,root=row.Key,revision=plan.Receipt.Revision.ToString(CultureInfo.InvariantCulture),epoch=plan.Receipt.Epoch.ToString(CultureInfo.InvariantCulture),plan.Receipt.ManifestDigest,obligations=(int)plan.Required});
            await db.SaveChangesAsync(ct);await db.Database.CurrentTransaction!.CommitAsync(ct);return new(null,receipt);
        }catch(UnauthorizedAccessException){return new(SourceError.Denied);}catch(Exception e){return new(Error(e));}}
    public async Task<SourceMaterializationResult> MaterializeAsync(Guid operationId,long expectedVersion,int batchSize=16,CancellationToken ct=default){
        if(role!=SourceStorageRole.Materializer)return new(SourceError.Denied);if(batchSize is <1 or >16)return new(SourceError.Invalid);
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(10));ct=timeout.Token;
        try{await using var db=Db();await Begin(db,null,ct);var m=await db.Set<SourceManifestRow>().FromSqlInterpolated($"SELECT * FROM \"SourceManifests\" WHERE \"OperationId\"={operationId} FOR UPDATE").SingleOrDefaultAsync(ct);
            if(m is null||!m.RecoveryBlocked)return new(SourceError.Denied);if(m.Version!=expectedVersion)return new(SourceError.Conflict);if(m.LocalMaterialized)return new(null,m.Version,m.Cursor,true,true);
            var op=await db.Set<SourceOperationRow>().AsNoTracking().SingleOrDefaultAsync(x=>x.Id==operationId&&x.Kind==1,ct);if(op is null)return new(SourceError.Unavailable);
            var members=await db.Set<SourceManifestMemberRow>().AsNoTracking().Where(x=>x.OperationId==operationId&&x.Ordinal>=m.Cursor).OrderBy(x=>x.Ordinal).Take(batchSize).ToArrayAsync(ct);
            if(members.Length!=Math.Min(batchSize,m.MemberCount-m.Cursor)||members.Where((x,n)=>x.Ordinal!=m.Cursor+n).Any())return new(SourceError.Unavailable);
            foreach(var member in members){var a=await db.Set<SourceAdmissionRow>().SingleAsync(x=>x.Id==member.AdmissionId,ct);if(!a.Invalidated)a.Invalidated=true;db.Add(new SourceMaterializationRow{OperationId=operationId,AdmissionId=a.Id});}
            m.Cursor+=members.Length;m.Version++;m.LocalMaterialized=m.Cursor==m.MemberCount;
            await db.SaveChangesAsync(ct);await db.Database.CurrentTransaction!.CommitAsync(ct);return new(null,m.Version,m.Cursor,m.LocalMaterialized,true);
        }catch(Exception e){return new(Error(e));}}
}
