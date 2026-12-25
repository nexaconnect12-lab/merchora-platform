using Merchora.Application.Sources;
using Xunit;

namespace Merchora.Tests;
public sealed class OfflineSourceCutoverTests
{
    private static SourcePathObservation[] All()=>Enum.GetValues<SourceDepPath>().Select(p=>new SourcePathObservation(p,SourceCutoverInventory.Required(p),SourcePathDisposition.Fenced,new('a',64))).ToArray();
    [Fact] public void CompleteCoverageNeverEnablesManagedScopes(){var r=SourceCutoverInventory.Evaluate(All());Assert.True(r.Complete);Assert.False(r.ManagedEnabled);Assert.Empty(r.Missing);}
    [Fact] public void MissingInventoryStaysOff(){Assert.Equal(15,SourceCutoverInventory.Evaluate(null).Missing.Length);foreach(var p in Enum.GetValues<SourceDepPath>()){var r=SourceCutoverInventory.Evaluate(All().Where(x=>x.Path!=p));Assert.False(r.Complete);Assert.Contains(p,r.Missing);Assert.False(r.ManagedEnabled);}}
    [Fact] public void EveryActionIsRequired(){foreach(var row in All())foreach(var action in Enum.GetValues<SourcePathAction>().Where(a=>row.Actions.HasFlag(a))){var r=SourceCutoverInventory.Evaluate(All().Select(x=>x.Path==row.Path?x with{Actions=x.Actions&~action}:x));Assert.False(r.Complete);Assert.Contains(row.Path,r.Missing);}}
    [Fact] public void UnknownDuplicateBlockedAndBadEvidenceNeverCount(){var all=All();foreach(var invalid in new[]{all.Append(all[0]),all.Append(all[0] with{Path=(SourceDepPath)99}),all.Select(x=>x with{Disposition=SourcePathDisposition.Blocked}),all.Select(x=>x with{EvidenceDigest="invalid"})})Assert.False(SourceCutoverInventory.Evaluate(invalid).Complete);}
    [Fact] public void GuardedAndFencedAreSeparateAcceptedDispositions(){Assert.True(SourceCutoverInventory.Evaluate(All().Select(x=>x with{Disposition=SourcePathDisposition.Guarded})).Complete);Assert.Throws<ArgumentException>(()=>SourceCutoverInventory.Required((SourceDepPath)0));}
}
