using static Merchora.Application.Sources.SourceAdmissionRules;

namespace Merchora.Application.Sources;

// Version/reservation comparison only. Current source authorization, one-shot
// acquisition and the actual atomic unique reservation remain separate obligations.
public static class SourceEventReplay
{
    public static SourceOutcome<SourceEventAcceptance> Classify(SourceAssertionStamp? stamp,SourceTarget? target,SourceClaim kind,string? digest,SourceEventHead? head,SourceLookupState lookup)
    {
        if(!StampShape(stamp)||!Target(target)||kind is not (SourceClaim.Identity or SourceClaim.Consent)||!Digest(digest)||!Enum.IsDefined(lookup))return new(SourceError.Invalid,null);
        if(lookup==SourceLookupState.Unavailable)return new(SourceError.Unavailable,null);
        var next=new SourceEventHead(stamp!.SourceId,stamp.SourceGeneration,kind,stamp.EventId,stamp.EventVersion,target!,digest!);
        if(lookup==SourceLookupState.Missing)return head is null?new(null,new(SourceEventDisposition.New,next)):new(SourceError.Invalid,null);
        if(head is null||head.SourceId==Guid.Empty||head.SourceGeneration<1||head.Kind is not (SourceClaim.Identity or SourceClaim.Consent)||head.EventId==Guid.Empty||head.Version<1||!Target(head.Target)||!Digest(head.AssertionDigest))return new(SourceError.Invalid,null);
        if(head.SourceId!=next.SourceId||head.SourceGeneration!=next.SourceGeneration||head.Kind!=next.Kind||head.EventId!=next.EventId||head.Target!=next.Target)return new(SourceError.Denied,null);
        if(next.Version<head.Version||next.Version==head.Version&&next.AssertionDigest!=head.AssertionDigest)return new(SourceError.Conflict,null);
        return new(null,new(next.Version==head.Version?SourceEventDisposition.ExactReplay:SourceEventDisposition.NewVersion,next),next.Version==head.Version);
    }
}
