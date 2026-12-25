using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Merchora.Application.Sources;
using Merchora.Application;
using Merchora.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Merchora.Infrastructure;

public sealed record SourceStoreCaller(IdentityKey Actor,SourceHuman Human,string SessionDigest) : SourceFact;
public sealed record SourceStoredReceipt(Guid OperationId,Guid EventId,int Kind,string ActorHash,string BindingDigest,DateTimeOffset RecordedAt,SourceWithdrawalReceipt? Withdrawal=null) : SourceFact;
public sealed record SourceStoreResult(SourceError? Error,SourceStoredReceipt? Receipt=null,SourceAdmissionProposal? Admission=null,bool Replayed=false) : SourceFact;
public sealed record SourceMaterializationResult(SourceError? Error,long Version=0,int Cursor=0,bool LocalMaterialized=false,bool RecoveryBlocked=true) : SourceFact;
public static class SourceStorageCodec
{
    public static string Hash(string text)=>Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    public static string ActorHash(IdentityKey a)=>Hash(JsonSerializer.Serialize(new{a.Issuer,a.Subject}));
    public static string Key(SourceDependencyKey k)=>((int)k.Kind).ToString("D2",CultureInfo.InvariantCulture)+"/"+k.Id.ToString("D")+"/"+k.Generation.ToString("D19",CultureInfo.InvariantCulture);
    public static string EnrollmentKey(Guid id,long generation)=>"enrollment/"+id.ToString("D")+"/"+generation.ToString(CultureInfo.InvariantCulture);
    public static string PolicyKey(Guid id,long version)=>"policy/"+id.ToString("D")+"/"+version.ToString(CultureInfo.InvariantCulture);
    public static string PermitKey(Guid id)=>"permit/"+id.ToString("D");
    public static string Seal<T>(ReviewV2PrivateCodec codec,string binding,T value)=>codec.Seal("source-store/1/"+binding,value);
    public static T Open<T>(ReviewV2PrivateCodec codec,string binding,string ciphertext)=>codec.Open<T>("source-store/1/"+binding,ciphertext);
    public static SourceGuardRow Root(ReviewV2PrivateCodec codec,SourceDependencySnapshot fact,Guid? origin=null)=>new(){Key=Key(fact.Pin.Key),Kind=(int)fact.Pin.Key.Kind,Id=fact.Pin.Key.Id,Generation=fact.Pin.Key.Generation,Revision=fact.Pin.Revision,Epoch=fact.Pin.Epoch,Digest=fact.Pin.Digest,ValidFrom=fact.ValidFrom,ValidUntil=fact.ValidUntil,Withdrawn=fact.Withdrawn,OriginOperation=origin,Ciphertext=Seal(codec,"root/"+Key(fact.Pin.Key),fact)};
    public static SourceTrustRow Trust<T>(ReviewV2PrivateCodec codec,string key,int kind,T fact)=>new(){Key=key,Kind=kind,Ciphertext=Seal(codec,"trust/"+key,fact)};
}

// Generated disposable adapter only. No DI, migrations, provisioning, signatures,
// HTTP, real reviewers, business mutation or external consumers are registered here.
public sealed partial class PostgresSourceStore
{
    private readonly string connection,schema;private readonly SourceStorageRole role;private readonly ImmutableHashSet<Guid> scopes;
    private readonly ReviewV2PrivateCodec codec;private readonly TimeProvider clock;
    private readonly SourceServiceCredential? serviceCredential;private readonly bool requireServiceAuth;
    public PostgresSourceStore(string connection,SourceStorageRole role,IEnumerable<Guid> scopes,ReviewV2PrivateCodec codec,TimeProvider clock,SourceServiceCredential? credential=null,bool requireServiceAuth=false){
        this.serviceCredential=credential;this.requireServiceAuth=requireServiceAuth;
        var p=new NpgsqlConnectionStringBuilder(connection);schema=p.SearchPath??"";var match=Regex.Match(schema,"^review_it_([a-f0-9]{32})$");var allowed=scopes.Take(33).ToArray();
        if(!Enum.IsDefined(role)||!match.Success||p.Host!="127.0.0.1"||p.Port<=1024||p.Database!="admin_disposable"||p.Username!="source_"+role.ToString().ToLowerInvariant()+"_"+match.Groups[1].Value||p.IncludeErrorDetail||p.LogParameters||!string.IsNullOrEmpty(p.Options)||p.Password is not {Length:64} secret||!secret.All(char.IsAsciiHexDigit)||allowed.Length is <1 or >32||allowed.Contains(Guid.Empty)||allowed.Distinct().Count()!=allowed.Length)throw new ArgumentException("Exact disposable source profile required.");
        p.Pooling=false;p.Timeout=2;p.CommandTimeout=5;this.connection=p.ConnectionString;this.role=role;this.scopes=allowed.ToImmutableHashSet();this.codec=codec;this.clock=clock;
    }
    private PlatformDbContext Db()=>new(new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql(connection).UseLoggerFactory(NullLoggerFactory.Instance).EnableSensitiveDataLogging(false).EnableDetailedErrors(false).Options);
    private DateTimeOffset Now(){var n=clock.GetUtcNow();return new(n.UtcTicks-n.UtcTicks%10,TimeSpan.Zero);}
    private static bool Caller(SourceStoreCaller? c)=>c is not null&&c.Actor is not null&&UserProfile.IsValidIdentity(c.Actor.Issuer,c.Actor.Subject)&&c.Human is not null&&c.Human.NamespaceId!=Guid.Empty&&c.Human.Reference!=Guid.Empty&&SourceAdmissionRules.Digest(c.SessionDigest);
    private async Task Begin(PlatformDbContext db,Guid? operation,CancellationToken ct){await db.Database.OpenConnectionAsync(ct);await SourcePersistencePrivileges.ValidateAsync((NpgsqlConnection)db.Database.GetDbConnection(),schema,role,ct);
        if(!requireServiceAuth&&await SourceCutoverFence.Quarantined((NpgsqlConnection)db.Database.GetDbConnection(),schema,ct))throw new InvalidOperationException("Trusted fixture paths are fenced in a source cutover schema.");
        await db.Database.BeginTransactionAsync(ct);await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout='2s'; SET LOCAL statement_timeout='5s'",ct);
        if(operation is {} id)await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({id.ToString("D")},0))",ct);}
    private async Task<T?> Trust<T>(PlatformDbContext db,string key,int kind,CancellationToken ct)where T:class{var row=await db.Set<SourceTrustRow>().AsNoTracking().SingleOrDefaultAsync(x=>x.Key==key&&x.Kind==kind,ct);return row is null?null:SourceStorageCodec.Open<T>(codec,"trust/"+key,row.Ciphertext);}
    private SourceDependencySnapshot Fact(SourceGuardRow row){var v=SourceStorageCodec.Open<SourceDependencySnapshot>(codec,"root/"+row.Key,row.Ciphertext);
        if(!SourceDependencyGuard.SnapshotShape(v)||SourceStorageCodec.Key(v.Pin.Key)!=row.Key||(int)v.Pin.Key.Kind!=row.Kind||v.Pin.Key.Id!=row.Id||v.Pin.Key.Generation!=row.Generation||v.Pin.Revision!=row.Revision||v.Pin.Epoch!=row.Epoch||v.Pin.Digest!=row.Digest||v.ValidFrom!=row.ValidFrom||v.ValidUntil!=row.ValidUntil||v.Withdrawn!=row.Withdrawn)throw new InvalidOperationException("Source projection mismatch.");return v;}
    private async Task<SourceGuardRow[]> Roots(PlatformDbContext db,IEnumerable<SourceDependencyKey> keys,bool locked,SourceDependencyKey? exclusive,CancellationToken ct){if(locked)keys=await ServiceKeys(db,keys,ct);var names=keys.Select(SourceStorageCodec.Key).Distinct().Order(StringComparer.Ordinal).ToArray();if(names.Length>256)throw new ArgumentException();
        if(!locked)return await db.Set<SourceGuardRow>().AsNoTracking().Where(x=>names.Contains(x.Key)).ToArrayAsync(ct);
        var result=new List<SourceGuardRow>();foreach(var name in names){var write=exclusive is not null&&name==SourceStorageCodec.Key(exclusive);
            if(write)await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"source-root/"+schema+"/"+name},0))",ct);
            else await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock_shared(hashtextextended({"source-root/"+schema+"/"+name},0))",ct);
            var rows=write?db.Set<SourceGuardRow>().FromSqlInterpolated($"SELECT * FROM \"SourceGuards\" WHERE \"Key\"={name} FOR UPDATE"):db.Set<SourceGuardRow>().FromSqlInterpolated($"SELECT * FROM \"SourceGuards\" WHERE \"Key\"={name} FOR SHARE");var row=await rows.SingleOrDefaultAsync(ct);if(row is not null)result.Add(row);}
        return result.ToArray();}
    private static string AssertionBinding(Guid source,long generation,int kind,Guid id,long version)=>$"assertion/{source:D}/{generation.ToString(CultureInfo.InvariantCulture)}/{kind}/{id:D}/{version.ToString(CultureInfo.InvariantCulture)}";
    private SourceEventHead Head(SourceEventHeadRow row){var h=SourceStorageCodec.Open<SourceEventHead>(codec,"head/"+AssertionBinding(row.SourceId,row.Generation,row.Kind,row.EventId,0),row.Ciphertext);if(h.SourceId!=row.SourceId||h.SourceGeneration!=row.Generation||(int)h.Kind!=row.Kind||h.EventId!=row.EventId||h.Version!=row.Version||!SourceAdmissionRules.Target(h.Target)||!SourceAdmissionRules.Digest(h.AssertionDigest))throw new InvalidOperationException("Source head projection mismatch.");return h;}
    private async Task<bool> HeadsCurrent(PlatformDbContext db,IEnumerable<SourceDependencySet> sets,CancellationToken ct){foreach(var set in sets){var id=set.Pins.Single(x=>x.Key.Kind==SourceDependencyKind.Admission).Key.Id;
            var a=await db.Set<SourceAdmissionRow>().AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct);if(a is null||a.Invalidated)return false;
            var p=SourceStorageCodec.Open<SourceAdmissionProposal>(codec,"admission/"+id.ToString("D"),a.Ciphertext);if(p.Bundle.Target!=set.Target||p.Bundle.Digest!=set.AdmissionDigest)return false;
            var assertions=await db.Set<SourceAssertionRow>().AsNoTracking().Where(x=>x.OperationId==a.OperationId).ToArrayAsync(ct);if(assertions.Length!=2)return false;
            foreach(var s in assertions){var h=await db.Set<SourceEventHeadRow>().AsNoTracking().SingleOrDefaultAsync(x=>x.SourceId==s.SourceId&&x.Generation==s.Generation&&x.Kind==s.Kind&&x.EventId==s.EventId,ct);if(h is null||h.Version!=s.Version)return false;var value=Head(h);if(value.AssertionDigest!=s.Digest||value.Target!=p.Bundle.Target)return false;}
        }return true;}
    public async Task<SourceOutcome<SourceGuardDecision>> ReadGuardAsync(IEnumerable<SourceDependencySet> required,CancellationToken ct=default){if(role!=SourceStorageRole.Reader)return new(SourceError.Denied,null);var sets=required.Take(33).ToArray();if(sets.Length is <1 or >32||sets.Any(x=>x is null||!SourceAdmissionRules.Target(x.Target)||!scopes.Contains(x.Target.ScopeId)||x.Pins.IsDefault))return new(SourceError.Invalid,null);
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(10));ct=timeout.Token;
        try{await using var db=Db();await Begin(db,null,ct);await db.Database.ExecuteSqlRawAsync("SET TRANSACTION ISOLATION LEVEL REPEATABLE READ, READ ONLY",ct);var rows=await Roots(db,sets.SelectMany(x=>x.Pins.Select(p=>p.Key)),false,null,ct);
            var result=SourceDependencyGuard.Evaluate(sets,rows.Select(Fact),SourceLookupState.Found,Now());if(!result.Allowed)return result;
            if(!await HeadsCurrent(db,sets,ct))return new(SourceError.Denied,null);return result;
        }catch{return new(SourceError.Unavailable,null);}}
    public async Task<SourceStoreResult> AdmitAsync(SourceStoreCaller caller,SourceAdmissionRequest request,Guid acquisitionId,SourceIdentityAssertion identity,SourceConsentAssertion consent,CancellationToken ct=default){
        if(role!=SourceStorageRole.Admission||!Caller(caller)||!SourceAdmissionRules.Target(request.Target)||!scopes.Contains(request.Target.ScopeId))return new(SourceError.Denied);
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(10));ct=timeout.Token;
        try{await using var db=Db();await Begin(db,request.OperationId,ct);await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"source-admission-budget/"+schema},0))",ct);
            var si=await Trust<SourceEnrollment>(db,SourceStorageCodec.EnrollmentKey(identity.Stamp.SourceId,identity.Stamp.SourceGeneration),0,ct);var sc=await Trust<SourceEnrollment>(db,SourceStorageCodec.EnrollmentKey(consent.Stamp.SourceId,consent.Stamp.SourceGeneration),0,ct);var policy=await Trust<SourceConsentPolicy>(db,SourceStorageCodec.PolicyKey(consent.PolicyId,consent.PolicyVersion),1,ct);if(si is null||sc is null||policy is null)return new(SourceError.Denied);
            var keys=new[]{new SourceDependencyKey(SourceDependencyKind.Source,si.Id,si.Generation),new(SourceDependencyKind.CredentialPolicy,si.Id,si.Generation),new(SourceDependencyKind.Source,sc.Id,sc.Generation),new(SourceDependencyKind.CredentialPolicy,sc.Id,sc.Generation),new(SourceDependencyKind.Consent,consent.ConsentId,request.Target.Generation),new(SourceDependencyKind.Admission,request.AdmissionId,request.Target.Generation)};
            var roots=await Roots(db,keys,true,null,ct);var facts=roots.Select(Fact).ToArray();
            var acquisition=await db.Set<SourceAcquisitionRow>().FromSqlInterpolated($"SELECT * FROM \"SourceAcquisitions\" WHERE \"Id\"={acquisitionId} FOR UPDATE").SingleOrDefaultAsync(ct);
            if(acquisition is null||acquisition.ActorHash!=SourceStorageCodec.ActorHash(caller.Actor))return new(SourceError.Denied);
            var q=SourceStorageCodec.Open<SourceAcquisition>(codec,"acquisition/"+acquisitionId.ToString("D"),acquisition.Ciphertext) with{ConsumedByOperation=acquisition.ConsumedBy};
            if(q.RequesterHuman!=caller.Human||q.OperatorSessionDigest!=caller.SessionDigest||q.Id!=acquisitionId)return new(SourceError.Denied);
            if(!await AcquiredBinding(db,caller,request,q,identity,consent,ct))return new(SourceError.Denied);
            if(requireServiceAuth){var pendingRow=await db.Set<SourceAcquisitionRequestRow>().AsNoTracking().SingleOrDefaultAsync(x=>x.Id==q.Id,ct);if(pendingRow is null||!await ServiceAuthorize(db,caller,"admit",Pending(pendingRow).PermitId,[request.Target.ScopeId],null,ct))return new(SourceError.Denied);}
            var existing=await db.Set<SourceOperationRow>().AsNoTracking().SingleOrDefaultAsync(x=>x.Id==request.OperationId,ct);SourceAdmissionProposal? original=null;
            if(existing is not null){if(existing.Kind!=0||existing.ActorHash!=acquisition.ActorHash)return new(SourceError.Conflict);var a=await db.Set<SourceAdmissionRow>().AsNoTracking().SingleOrDefaultAsync(x=>x.OperationId==existing.Id,ct);if(a is null)return new(SourceError.Unavailable);original=SourceStorageCodec.Open<SourceAdmissionProposal>(codec,"admission/"+a.Id.ToString("D"),a.Ciphertext);}
            var evaluation=OfflineSourceAdmission.Admit(request,q,identity,consent,si,sc,policy,Now(),original,facts);if(!evaluation.Allowed)return new(evaluation.Error);
            var plan=evaluation.Proposal!;
            foreach(var expected in plan.InitialGuards.Where(x=>x.Pin.Key.Kind is SourceDependencyKind.Source or SourceDependencyKind.CredentialPolicy))if(!facts.Any(x=>x.Pin==expected.Pin&&!x.Withdrawn&&x.ValidFrom==expected.ValidFrom&&x.ValidUntil==expected.ValidUntil))return new(SourceError.Denied);
            if(original is not null){if(!await HeadsCurrent(db,[original.Bundle.Dependencies],ct))return new(SourceError.Denied);var stored=await Receipt(db,existing!,ct);return new(null,stored,original,true);}
            if(await db.Set<SourceAdmissionRow>().CountAsync(ct)>=128)return new(SourceError.Denied);
            var eventId=Guid.NewGuid();var op=new SourceOperationRow{Id=request.OperationId,Kind=0,EventId=eventId,ActorHash=acquisition.ActorHash,Digest=plan.OperationDigest,TargetKey="admission/"+request.AdmissionId.ToString("D"),RecordedAt=Now()};db.Add(op);
            foreach(var item in new[]{(Stamp:identity.Stamp,Kind:SourceClaim.Identity,Digest:plan.Bundle.IdentityDigest,Body:JsonSerializer.SerializeToElement(identity)),(Stamp:consent.Stamp,Kind:SourceClaim.Consent,Digest:plan.Bundle.ConsentDigest,Body:JsonSerializer.SerializeToElement(consent))}.OrderBy(x=>x.Stamp.SourceId).ThenBy(x=>x.Stamp.EventId)){
                var s=item.Stamp;var eventLock=$"source-event/{schema}/{s.SourceId:D}/{s.SourceGeneration}/{(int)item.Kind}/{s.EventId:D}";await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({eventLock},0))",ct);
                var head=await db.Set<SourceEventHeadRow>().SingleOrDefaultAsync(x=>x.SourceId==s.SourceId&&x.Generation==s.SourceGeneration&&x.Kind==(int)item.Kind&&x.EventId==s.EventId,ct);
                var prior=head is null?null:Head(head);
                var compare=SourceEventReplay.Classify(s,request.Target,item.Kind,item.Digest,prior,head is null?SourceLookupState.Missing:SourceLookupState.Found);if(!compare.Allowed||compare.Replayed)return new(compare.Error??SourceError.Conflict);
                db.Add(new SourceAssertionRow{SourceId=s.SourceId,Generation=s.SourceGeneration,Kind=(int)item.Kind,EventId=s.EventId,Version=s.EventVersion,Digest=item.Digest,OperationId=op.Id,Ciphertext=SourceStorageCodec.Seal(codec,AssertionBinding(s.SourceId,s.SourceGeneration,(int)item.Kind,s.EventId,s.EventVersion),item.Body)});
                var encrypted=SourceStorageCodec.Seal(codec,"head/"+AssertionBinding(s.SourceId,s.SourceGeneration,(int)item.Kind,s.EventId,0),compare.Proposal!.Next);
                if(head is null)db.Add(new SourceEventHeadRow{SourceId=s.SourceId,Generation=s.SourceGeneration,Kind=(int)item.Kind,EventId=s.EventId,Version=s.EventVersion,Ciphertext=encrypted});else{head.Version=s.EventVersion;head.Ciphertext=encrypted;}
            }
            foreach(var fact in plan.InitialGuards.Where(x=>x.Pin.Key.Kind is SourceDependencyKind.Consent or SourceDependencyKind.Admission)){
                var old=roots.SingleOrDefault(x=>x.Key==SourceStorageCodec.Key(fact.Pin.Key));if(old is not null)return new(SourceError.Conflict);db.Add(SourceStorageCodec.Root(codec,fact,op.Id));}
            db.Add(new SourceAdmissionRow{Id=request.AdmissionId,OperationId=op.Id,ScopeId=request.Target.ScopeId,Ciphertext=SourceStorageCodec.Seal(codec,"admission/"+request.AdmissionId.ToString("D"),plan)});
            foreach(var pin in plan.Bundle.Dependencies.Pins)db.Add(new SourceDependencyRow{AdmissionId=request.AdmissionId,RootKey=SourceStorageCodec.Key(pin.Key)});
            acquisition.ConsumedBy=op.Id;var receipt=new SourceStoredReceipt(op.Id,eventId,0,op.ActorHash,op.Digest,op.RecordedAt);AddHistory(db,op,receipt,new{format="source-audit/1",op.Id,eventId,op.ActorHash,op.Digest,admissionId=request.AdmissionId,plan.IdentityEventId,plan.ConsentEventId});
            await db.SaveChangesAsync(ct);await db.Database.CurrentTransaction!.CommitAsync(ct);return new(null,receipt,plan);
        }catch(Exception e){return new(Error(e));}}
    private async Task<SourceStoredReceipt> Receipt(PlatformDbContext db,SourceOperationRow op,CancellationToken ct){var row=await db.Set<SourceReceiptRow>().AsNoTracking().SingleAsync(x=>x.OperationId==op.Id,ct);var value=SourceStorageCodec.Open<SourceStoredReceipt>(codec,"receipt/"+op.Id.ToString("D"),row.Ciphertext);if(value.OperationId!=op.Id||value.EventId!=op.EventId||value.ActorHash!=op.ActorHash||value.Kind!=op.Kind||value.BindingDigest!=op.Digest||value.RecordedAt!=op.RecordedAt)throw new InvalidOperationException();return value;}
    private void AddHistory(PlatformDbContext db,SourceOperationRow op,SourceStoredReceipt receipt,object audit){db.Add(new SourceAuditRow{OperationId=op.Id,EventId=op.EventId,Ciphertext=SourceStorageCodec.Seal(codec,"audit/"+op.Id.ToString("D"),audit)});db.Add(new SourceReceiptRow{OperationId=op.Id,EventId=op.EventId,Ciphertext=SourceStorageCodec.Seal(codec,"receipt/"+op.Id.ToString("D"),receipt)});}
    private static SourceError Error(Exception e)=>e is DbUpdateException{InnerException:PostgresException{SqlState:"23505"}} or PostgresException{SqlState:"23505"}?SourceError.Conflict:e is ArgumentException?SourceError.Invalid:SourceError.Unavailable;
}
