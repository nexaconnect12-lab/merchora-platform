using Merchora.Application;

namespace Merchora.Application.Rehearsal;

public sealed record StockLevel(Guid Variant,int Available);
public sealed record StockSnapshot(Guid Product,int Version,int ListingRevision,IReadOnlyList<StockLevel> Levels);

public sealed partial class CommercialSandbox
{
    private readonly Dictionary<Guid,int> versions=[];
    private readonly Dictionary<(string,Guid),StockSnapshot> inventory=[];

    // Use the authoritative net availability after Seller reservations. Never sum channel copies.
    public CommandReceipt? Synchronize(StoreScope current,Guid operation,ShopItem item,int sourceVersion)
    {
        if(item.Mode!="ready-stock" || item.Options is not {Length:>0} || sourceVersion<=0)return null;
        var options=item.Options.ToArray();
        if(options.Any(o=>o.Id==Guid.Empty || o.Available is null or <0) ||
            options.DistinctBy(o=>o.Id).Count()!=options.Length ||
            options.DistinctBy(o=>(o.Size,o.Color)).Count()!=options.Length)return null;
        return Apply(current,operation,"sync",item.Id,new {sourceVersion,item.Revision,item.ListingRevision,options},()=>{
            if(versions.GetValueOrDefault(item.Id)>=sourceVersion)return false;
            var channels=drafts.Where(d=>d.Key.Item2==item.Id).ToArray();
            if(channels.Length==0)return false;
            var levels=new Dictionary<(string,Guid),StockSnapshot>();
            foreach(var (key,draft) in channels)
            {
                if(draft.Mode!=item.Mode || draft.Options.Count!=options.Length)return false;
                var mapped=new List<StockLevel>();
                foreach(var variant in draft.Options)
                {
                    var match=options.SingleOrDefault(o=>o.Size==variant.Size && o.Color==variant.Color);
                    if(match==null || mapped.Any(l=>l.Variant==match.Id))return false;
                    mapped.Add(new(match.Id,match.Available!.Value));
                }
                levels.Add(key,new(item.Id,sourceVersion,draft.Revision,mapped.AsReadOnly()));
            }
            foreach(var pair in levels)inventory[pair.Key]=pair.Value;
            versions[item.Id]=sourceVersion;
            return true;
        });
    }

    public StockSnapshot? Stock(StoreScope current,string channel,Guid product)
    {
        lock(gate)
        {
            var key=(channel,product);
            if(current!=scope || !inventory.TryGetValue(key,out var value) ||
                drafts[key].Revision!=value.ListingRevision)return null;
            return value;
        }
    }
}
