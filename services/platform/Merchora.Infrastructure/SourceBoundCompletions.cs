using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Application.Sources;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace Merchora.Infrastructure;

// Unregistered, exact disposable profiles only. No API/BFF/worker registration or activation.
public sealed class SourceBoundCompletions
{
    private readonly PostgresReviewStore writer;
    private readonly SourceManagedReadProbe receipts;
    public SourceBoundCompletions(string completionConnection,string readConnection,Guid scope,OfflineReviewTrust trust,TimeProvider clock,ReviewV2PrivateCodec codec){
        writer=new(completionConnection,ReviewStorageRole.ManagedCompletion,scope,trust,TimeSpan.FromMinutes(20),clock,sourceCodec:codec);
        receipts=new(readConnection,scope,trust,clock,codec,sourceBoundReceipts:true);
    }
    public Task<ReviewV2CompletionResult> CompleteAsync(ReviewV2CompletionCommand command,ReviewV2CallerFacts caller,CancellationToken ct=default)=>writer.CompleteV2Async(command,caller,ct);
    public async Task<ReviewV2CompletionResult> ReceiptAsync(ReviewV2Route route,ReviewV2CallerFacts caller,CancellationToken ct=default){
        if(route.Kind!=ReviewV2RouteKind.CaseReceipt)return new(ReviewPersistenceError.Denied,null);
        var result=await receipts.ReadAsync(route,caller,ct);
        return result.Error is null&&result.Receipt is {} receipt?new(null,new(receipt.EventId,receipt.OperationId,receipt.SellerId,receipt.CaseId,receipt.CompletionId,receipt.InputRevision,receipt.RecordedAt)):new(result.Error==ReviewV2ReadError.Unavailable?ReviewPersistenceError.Unavailable:ReviewPersistenceError.Denied,null);
    }
}
internal static class SourceCompletionLocks
{
    internal static async Task<SourceDependencySet?> Binding(PlatformDbContext db,Guid scope,IdentityKey actor,ReviewV2PrivateCodec? codec,CancellationToken ct){
        if(codec is null)return null;var actorHash=SourceStorageCodec.ActorHash(actor);
        var binding=await db.Set<SourceParticipantBindingRow>().AsNoTracking().SingleOrDefaultAsync(x=>x.ScopeId==scope&&x.ActorHash==actorHash,ct);
        if(binding is null)return null;var set=SourceStorageCodec.Open<SourceDependencySet>(codec,"participant/"+scope.ToString("D")+"/"+actorHash,binding.Ciphertext);
        return SourceDependencyGuard.SetShape(set)?set:null;
    }
    internal static bool Original(ReviewV2CompletionReceiptRow receipt,SourceDependencySet? current,ReviewV2PrivateCodec? codec){
        if(codec is null||current is null||receipt.SourceFormat!=1||receipt.SourceBindingCiphertext is null||receipt.SourceAdmissionId!=current.Pins.Single(p=>p.Key.Kind==SourceDependencyKind.Admission).Key.Id)return false;
        var original=SourceStorageCodec.Open<SourceDependencySet>(codec,"completion-source/"+receipt.OperationId.ToString("D"),receipt.SourceBindingCiphertext);
        return SourceStorageCodec.Hash(JsonSerializer.Serialize(original))==SourceStorageCodec.Hash(JsonSerializer.Serialize(current));
    }
    internal static async Task<SourceDependencySet?> Acquire(PlatformDbContext db,string schema,Guid scope,IdentityKey actor,ReviewV2PrivateCodec? codec,CancellationToken ct){
        if(codec is null)return null;
        // Existing admission takes this exclusive before all roots/event heads. Holding
        // it shared prevents supersession while preserving concurrent completions.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock_shared(hashtextextended({"source-admission-budget/"+schema},0))",ct);
        var set=await Binding(db,scope,actor,codec,ct);if(set is null)return null;
        if(set.Target.Actor!=actor||set.Target.ScopeId!=scope||set.Pins.IsDefaultOrEmpty||set.Pins.Length>256)return null;
        foreach(var key in set.Pins.Select(p=>SourceStorageCodec.Key(p.Key)).Distinct().Order(StringComparer.Ordinal))
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock_shared(hashtextextended({"source-root/"+schema+"/"+key},0))",ct);
        return set;
    }
}
