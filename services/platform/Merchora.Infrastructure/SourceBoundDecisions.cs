using System.Text.Json;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Application.Sources;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

// Owned disposable adapters only. Never registered as an API/BFF/worker or enabled scope.
public sealed class SourceBoundDecisions
{
    private readonly PostgresReviewStore writer,reader;
    public SourceBoundDecisions(string writeConnection,string readConnection,Guid scope,OfflineReviewTrust trust,TimeProvider clock,ReviewV2PrivateCodec codec){
        writer=new(writeConnection,ReviewStorageRole.ManagedDecision,scope,trust,TimeSpan.FromMinutes(20),clock,sourceCodec:codec);
        reader=new(readConnection,ReviewStorageRole.ManagedReader,scope,trust,TimeSpan.FromMinutes(20),clock,sourceCodec:codec,sourceBoundDecisions:true);
    }
    public Task<ReviewV2DecisionResult> DecideAsync(ReviewV2DecisionCommand command,ReviewV2CallerFacts caller,CancellationToken ct=default)=>writer.DecideV2Async(command,caller,ct);
    public async Task<ReviewV2DecisionResult> ReceiptAsync(ReviewV2Route route,ReviewV2CallerFacts caller,CancellationToken ct=default){
        if(route.Kind!=ReviewV2RouteKind.CaseReceipt)return new(ReviewPersistenceError.Denied,null);
        var r=await reader.ReadContextV2Async(route,caller,ct);
        return r.Error is null&&r.Decision is {} d?new(null,new(d.EventId,d.OperationId,d.SellerId,d.CaseId,d.Revision,d.DecidedAt)):new(r.Error==ReviewV2ReadError.Unavailable?ReviewPersistenceError.Unavailable:ReviewPersistenceError.Denied,null);
    }
}
public sealed record SourceDecisionBinding(SourceDependencySet Actor,SourceDependencySet? Completer,Guid? CompletionId,Guid? CompletionOperationId):SourceFact;
internal static class SourceDecisionLocks
{
    internal static async Task<SourceDecisionBinding?> Resolve(PlatformDbContext db,Guid scope,IdentityKey actor,Guid seller,Guid review,Guid? completion,ReviewV2PrivateCodec? codec,CancellationToken ct){
        var acting=await SourceCompletionLocks.Binding(db,scope,actor,codec,ct);if(acting is null||acting.Target.Actor!=actor||acting.Target.ScopeId!=scope)return null;
        if(completion is null)return new(acting,null,null,null);
        var row=await db.Set<ReviewCompletionRow>().AsNoTracking().SingleOrDefaultAsync(x=>x.Id==completion&&x.ScopeId==scope&&x.SellerId==seller&&x.CaseId==review,ct);if(row is null)return null;
        var completing=await SourceCompletionLocks.Binding(db,scope,new(row.Issuer,row.Subject),codec,ct);
        if(completing is null||completing.Target.Actor!=new IdentityKey(row.Issuer,row.Subject)||completing.Target.ScopeId!=scope)return null;
        var receipt=await db.Set<ReviewV2CompletionReceiptRow>().AsNoTracking().SingleOrDefaultAsync(x=>x.OperationId==row.OperationId&&x.CompletionId==row.Id,ct);
        return receipt is not null&&SourceCompletionLocks.Original(receipt,completing,codec)?new(acting,completing,row.Id,row.OperationId):null;
    }
    internal static async Task<SourceDecisionBinding?> Acquire(PlatformDbContext db,string schema,Guid scope,ReviewV2DecisionCommand command,IdentityKey actor,ReviewV2PrivateCodec? codec,CancellationToken ct){
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock_shared(hashtextextended({"source-admission-budget/"+schema},0))",ct);
        var binding=await Resolve(db,scope,actor,command.Route.SellerId,command.Route.CaseId,command.CompletionId,codec,ct);if(binding is null)return null;
        var sets=binding.Completer is {} completing?new[]{binding.Actor,completing}:new[]{binding.Actor};
        // One union and one global order, never actor-first then completer-first locks.
        foreach(var key in sets.SelectMany(x=>x.Pins).Select(p=>SourceStorageCodec.Key(p.Key)).Distinct().Order(StringComparer.Ordinal))
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock_shared(hashtextextended({"source-root/"+schema+"/"+key},0))",ct);
        return binding;
    }
    internal static bool Original(ReviewV2DecisionReceiptRow row,SourceDecisionBinding? current,ReviewV2PrivateCodec? codec){
        if(codec is null||current is null||row.SourceFormat!=1||row.SourceBindingCiphertext is null||row.CompletionId!=current.CompletionId||
            row.ActorAdmissionId!=current.Actor.Pins.Single(p=>p.Key.Kind==SourceDependencyKind.Admission).Key.Id||
            row.CompleterAdmissionId!=current.Completer?.Pins.Single(p=>p.Key.Kind==SourceDependencyKind.Admission).Key.Id)return false;
        var saved=SourceStorageCodec.Open<SourceDecisionBinding>(codec,"decision-source/"+row.OperationId.ToString("D"),row.SourceBindingCiphertext);
        return JsonSerializer.Serialize(saved)==JsonSerializer.Serialize(current);
    }
}
public sealed partial class PostgresReviewStore
{
    private async Task<bool> DecisionSourcesCurrent(PlatformDbContext db,SourceDecisionBinding binding,ReviewAuthority? actor,ReviewAuthority? completing,VerificationCase target,CancellationToken ct){
        if(!await SourceManagedReadGuard.Current(db,scopeId,actor,sourceCodec,Now(),ct))return false;
        if(binding.Completer is null)return binding.CompletionId is null&&binding.CompletionOperationId is null;
        return completing is not null&&actor is not null&&actor.Actor!=completing.Actor&&actor.HumanReference!=completing.HumanReference&&
            trust.Current(completing,scopeId,ReviewCapability.Read|ReviewCapability.Complete,Now())&&
            !completing.Conflicts.PublicProfileIds.Contains(target.OwnerProfileId)&&!completing.Conflicts.PublicProfileIds.Contains(target.SubmitterProfileId)&&!completing.Conflicts.RelatedSellerIds.Contains(target.SellerId)&&
            await SourceManagedReadGuard.Current(db,scopeId,completing,sourceCodec,Now(),ct);
    }
}
