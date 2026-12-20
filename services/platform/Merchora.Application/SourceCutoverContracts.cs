using System.Collections.Immutable;

namespace Merchora.Application.Sources;

public enum SourceDepPath { BusinessReads=1,Completion,Decision,LifecycleReads,LifecycleWrites,CandidateBroker,SecuritySessions,SecurityBff,BusinessBff,LegacyReads,LegacyWrites,SourceAdmission,Supplier,Outbox,Recovery }
[Flags] public enum SourcePathAction { Read=1,Write=2,Replay=4,Receipt=8,Restore=16,Prepare=32,Dispatch=64,Callback=128,Claim=256,Send=512,Settle=1024,Renew=2048 }
public enum SourcePathDisposition { Blocked,Guarded,Fenced }
public sealed record SourcePathObservation(SourceDepPath Path,SourcePathAction Actions,SourcePathDisposition Disposition,string EvidenceDigest) : SourceFact;
public sealed record SourceCutoverReadiness(bool Complete,bool ManagedEnabled,ImmutableArray<SourceDepPath> Missing) : SourceFact;
public static class SourceCutoverInventory
{
    public const string Version="merchora-source/cutover/1";
    public static SourcePathAction Required(SourceDepPath path)=>path switch{
        SourceDepPath.BusinessReads or SourceDepPath.LifecycleReads or SourceDepPath.LegacyReads=>SourcePathAction.Read|SourcePathAction.Receipt,
        SourceDepPath.Completion or SourceDepPath.Decision or SourceDepPath.LifecycleWrites or SourceDepPath.LegacyWrites=>SourcePathAction.Write|SourcePathAction.Replay|SourcePathAction.Receipt,
        SourceDepPath.CandidateBroker=>SourcePathAction.Prepare|SourcePathAction.Callback|SourcePathAction.Write,
        SourceDepPath.SecuritySessions=>SourcePathAction.Restore|SourcePathAction.Prepare|SourcePathAction.Dispatch|SourcePathAction.Replay,
        SourceDepPath.SecurityBff or SourceDepPath.BusinessBff=>SourcePathAction.Restore|SourcePathAction.Read|SourcePathAction.Prepare|SourcePathAction.Dispatch|SourcePathAction.Replay|SourcePathAction.Callback,
        SourceDepPath.SourceAdmission=>SourcePathAction.Write|SourcePathAction.Replay|SourcePathAction.Renew,
        SourceDepPath.Supplier=>SourcePathAction.Write|SourcePathAction.Read,
        SourceDepPath.Outbox=>SourcePathAction.Claim|SourcePathAction.Send|SourcePathAction.Settle,
        SourceDepPath.Recovery=>SourcePathAction.Renew|SourcePathAction.Restore,
        _=>throw new ArgumentException("Unknown DEP path.")};
    // Coverage facts are a private test/operator report, not an activation capability.
    public static SourceCutoverReadiness Evaluate(IEnumerable<SourcePathObservation>? observations){
        var values=observations?.Take(16).ToArray()??[];
        var missing=Enum.GetValues<SourceDepPath>().Where(p=>values.Count(v=>v.Path==p)==1&&values.Single(v=>v.Path==p) is {} v&&
            v.Actions==Required(p)&&v.Disposition is SourcePathDisposition.Guarded or SourcePathDisposition.Fenced&&SourceAdmissionRules.Digest(v.EvidenceDigest)?false:true).ToImmutableArray();
        return new(values.Length==15&&values.All(v=>Enum.IsDefined(v.Path))&&missing.Length==0,false,missing);
    }
}
