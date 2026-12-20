using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Application.Sources;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

// Disposable validation adapter only: never registered as a business API, BFF or active managed scope.
public sealed class SourceManagedReadProbe
{
    private readonly PostgresReviewStore reader;
    public SourceManagedReadProbe(string connection,Guid scope,OfflineReviewTrust trust,TimeProvider clock,ReviewV2PrivateCodec codec,
        Func<CancellationToken,Task>? beforeFinal=null,bool sourceBoundReceipts=false)=>reader=new(connection,ReviewStorageRole.ManagedReader,scope,trust,TimeSpan.FromMinutes(20),clock,sourceCodec:codec,beforeSourceFinal:beforeFinal,sourceBoundReceipts:sourceBoundReceipts);
    public Task<ReviewV2ReadResult> ReadAsync(ReviewV2Route route,ReviewV2CallerFacts caller,CancellationToken ct=default)=>reader.ReadContextV2Async(route,caller,ct);
}
internal static class SourceManagedReadGuard
{
    internal static async Task<bool> Current(PlatformDbContext db,Guid scope,ReviewAuthority? authority,ReviewV2PrivateCodec? codec,DateTimeOffset now,CancellationToken ct){
        if(authority is null||codec is null)return false;
        var marker=await db.Set<SourceManagedScopeRow>().AsNoTracking().SingleOrDefaultAsync(x=>x.ScopeId==scope,ct);
        if(marker is null||marker.Enabled||marker.Epoch!=1)return false; // Validation never opens an enabled runtime scope.
        var actor=SourceStorageCodec.ActorHash(authority.Actor);var row=await db.Set<SourceParticipantBindingRow>().AsNoTracking().SingleOrDefaultAsync(x=>x.ScopeId==scope&&x.ActorHash==actor,ct);
        if(row is null||row.EnrollmentId!=authority.EnrollmentId||row.Generation!=authority.Generation)return false;
        var set=SourceStorageCodec.Open<SourceDependencySet>(codec,"participant/"+scope.ToString("D")+"/"+actor,row.Ciphertext);
        if(!SourceDependencyGuard.SetShape(set))return false;
        if(set.Target.Actor!=authority.Actor||set.Target.EnrollmentId!=authority.EnrollmentId||set.Target.Generation!=authority.Generation||set.Target.Human.Reference!=authority.HumanReference||set.Target.ScopeId!=scope||
            set.Pins.IsDefault||!set.Pins.Any(p=>p.Key.Kind==SourceDependencyKind.Admission&&p.Key.Id==row.AdmissionId))return false;
        var keys=set.Pins.Select(p=>SourceStorageCodec.Key(p.Key)).ToArray();var rows=await db.Set<SourceGuardRow>().AsNoTracking().Where(x=>keys.Contains(x.Key)).ToArrayAsync(ct);
        var roots=new List<SourceDependencySnapshot>();foreach(var r in rows){var fact=SourceStorageCodec.Open<SourceDependencySnapshot>(codec,"root/"+r.Key,r.Ciphertext);
            if(SourceStorageCodec.Key(fact.Pin.Key)!=r.Key||(int)fact.Pin.Key.Kind!=r.Kind||fact.Pin.Key.Id!=r.Id||fact.Pin.Key.Generation!=r.Generation||fact.Pin.Revision!=r.Revision||fact.Pin.Epoch!=r.Epoch||fact.Pin.Digest!=r.Digest||fact.ValidFrom!=r.ValidFrom||fact.ValidUntil!=r.ValidUntil||fact.Withdrawn!=r.Withdrawn)return false;roots.Add(fact);}
        if(!SourceDependencyGuard.Evaluate([set],roots,SourceLookupState.Found,now).Allowed)return false;
        var admission=await db.Set<SourceAdmissionRow>().AsNoTracking().SingleOrDefaultAsync(x=>x.Id==row.AdmissionId,ct);if(admission is null||admission.Invalidated||admission.ScopeId!=scope)return false;
        var proposal=SourceStorageCodec.Open<SourceAdmissionProposal>(codec,"admission/"+row.AdmissionId.ToString("D"),admission.Ciphertext);if(proposal.Bundle.Digest!=set.AdmissionDigest||proposal.Bundle.Target!=set.Target)return false;
        var assertions=await db.Set<SourceAssertionRow>().AsNoTracking().Where(x=>x.OperationId==admission.OperationId).ToArrayAsync(ct);if(assertions.Length!=2)return false;
        foreach(var s in assertions){var head=await db.Set<SourceEventHeadRow>().AsNoTracking().SingleOrDefaultAsync(x=>x.SourceId==s.SourceId&&x.Generation==s.Generation&&x.Kind==s.Kind&&x.EventId==s.EventId,ct);if(head is null||head.Version!=s.Version)return false;
            var value=SourceStorageCodec.Open<SourceEventHead>(codec,$"head/assertion/{s.SourceId:D}/{s.Generation}/{s.Kind}/{s.EventId:D}/0",head.Ciphertext);
            if(value.SourceId!=head.SourceId||value.SourceGeneration!=head.Generation||(int)value.Kind!=head.Kind||value.EventId!=head.EventId||value.Version!=head.Version||value.AssertionDigest!=s.Digest||value.Target!=set.Target)return false;
        }return true;
    }
}
