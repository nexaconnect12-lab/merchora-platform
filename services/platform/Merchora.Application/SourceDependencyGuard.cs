using System.Collections.Immutable;
using static Merchora.Application.Sources.SourceAdmissionRules;

namespace Merchora.Application.Sources;

// Eligibility intersection only. It neither grants a capability nor proves that a
// caller enumerated every participant/path or fetched these facts under real locks.
public static class SourceDependencyGuard
{
    public static bool SnapshotShape(SourceDependencySnapshot? s)=>s is not null&&Pin(s.Pin)&&Time(s.ValidFrom)&&Time(s.ValidUntil)&&s.ValidFrom<s.ValidUntil&&
        !s.Parents.IsDefault&&s.Parents.Length<=6&&s.Parents.All(Key)&&s.Parents.Distinct().Count()==s.Parents.Length&&
        (s.Pin.Key.Kind is SourceDependencyKind.Consent or SourceDependencyKind.Admission?Target(s.Target)&&s.Target!.Generation==s.Pin.Key.Generation&&s.Use is {} use&&Enum.IsDefined(use):s.Target is null&&s.Use is null);
    public static bool SetShape(SourceDependencySet? s)=>s is not null&&s.Format==DependencyFormat&&Target(s.Target)&&Enum.IsDefined(s.Use)&&Digest(s.AdmissionDigest)&&
        Time(s.ValidFrom)&&Time(s.ValidUntil)&&s.ValidFrom<s.ValidUntil&&
        !s.Pins.IsDefault&&s.Pins.Length is >=4 and <=6&&s.Pins.All(Pin)&&s.Pins.Select(x=>x.Key).Distinct().Count()==s.Pins.Length&&
        s.Pins.Count(x=>x.Key.Kind==SourceDependencyKind.Admission)==1&&s.Pins.Single(x=>x.Key.Kind==SourceDependencyKind.Admission).Digest==s.AdmissionDigest&&
        s.Pins.Count(x=>x.Key.Kind==SourceDependencyKind.Consent)==1&&s.Pins.Count(x=>x.Key.Kind==SourceDependencyKind.Source) is >=1 and <=2&&
        s.Pins.Count(x=>x.Key.Kind==SourceDependencyKind.CredentialPolicy)==s.Pins.Count(x=>x.Key.Kind==SourceDependencyKind.Source)&&
        s.Pins.Where(x=>x.Key.Kind==SourceDependencyKind.Source).All(x=>s.Pins.Any(c=>c.Key.Kind==SourceDependencyKind.CredentialPolicy&&c.Key.Id==x.Key.Id&&c.Key.Generation==x.Key.Generation));
    public static SourceOutcome<SourceGuardDecision> Evaluate(IEnumerable<SourceDependencySet>? required,IEnumerable<SourceDependencySnapshot>? current,SourceLookupState lookup,DateTimeOffset now)
    {
        if(required is null||!Enum.IsDefined(lookup)||!Time(now))return new(SourceError.Invalid,null);
        var sets=required.Take(33).ToArray();
        if(sets.Length is <1 or >32||sets.Any(x=>!SetShape(x))||sets.Select(x=>x.Target).Distinct().Count()!=sets.Length)return new(SourceError.Invalid,null);
        if(lookup==SourceLookupState.Unavailable)return new(SourceError.Unavailable,null);
        if(lookup==SourceLookupState.Missing||current is null)return new(SourceError.Denied,null);
        var rows=current.Take(257).ToArray();
        if(rows.Length>256||rows.Any(x=>!SnapshotShape(x))||rows.Select(x=>x.Pin.Key).Distinct().Count()!=rows.Length)return new(SourceError.Invalid,null);
        var byKey=rows.ToDictionary(x=>x.Pin.Key);var checkedKeys=new HashSet<SourceDependencyKey>();
        foreach(var set in sets){
            if(!Window(set.ValidFrom,set.ValidUntil,now))return new(SourceError.Expired,null);
            var keys=set.Pins.Select(x=>x.Key).ToHashSet();
            foreach(var pin in set.Pins){
                if(!byKey.TryGetValue(pin.Key,out var row)||row.Withdrawn)return new(SourceError.Denied,null);
                if(row.Pin!=pin)return new(SourceError.Conflict,null);
                if(pin.Key.Kind==SourceDependencyKind.Admission&&(row.ValidFrom!=set.ValidFrom||row.ValidUntil!=set.ValidUntil))return new(SourceError.Conflict,null);
                if(!Window(row.ValidFrom,row.ValidUntil,now))return new(SourceError.Expired,null);
                if(row.Target is not null&&(row.Target!=set.Target||row.Use!=set.Use)||row.Parents.Any(p=>!keys.Contains(p)))return new(SourceError.Denied,null);
                checkedKeys.Add(pin.Key);
            }
            var visiting=new HashSet<SourceDependencyKey>();var complete=new HashSet<SourceDependencyKey>();
            bool Visit(SourceDependencyKey key){if(complete.Contains(key))return true;if(!visiting.Add(key))return false;
                foreach(var parent in byKey[key].Parents)if(!Visit(parent))return false;visiting.Remove(key);complete.Add(key);return true;}
            if(keys.Any(k=>!Visit(k)))return new(SourceError.Invalid,null);
            // The accepted bundle must actually depend on all listed roots, rather
            // than carrying disconnected decorative epochs that are never checked.
            var reachable=new HashSet<SourceDependencyKey>();void Collect(SourceDependencyKey k){if(!reachable.Add(k))return;foreach(var p in byKey[k].Parents)Collect(p);}
            Collect(set.Pins.Single(x=>x.Key.Kind==SourceDependencyKind.Admission).Key);
            if(!reachable.SetEquals(keys))return new(SourceError.Denied,null);
        }
        return new(null,new(checkedKeys.OrderBy(Order,StringComparer.Ordinal).ToImmutableArray()));
    }
}
