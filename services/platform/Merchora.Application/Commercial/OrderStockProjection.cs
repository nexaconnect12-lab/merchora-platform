namespace Merchora.Application.Rehearsal;

public sealed record InventoryProjection(ShopItem Item,int Version);

public sealed partial class OrderSandbox
{
    // Project the full variant set in one snapshot. Held units have already been deducted.
    public InventoryProjection? Project(StoreScope current,IdentityKey actor,Guid product)
    {
        if(actor!=seller||current!=scope)return null;
        lock(gate)
        {
            Expire(clock.GetUtcNow());
            var entries=catalog.Values.Where(v=>v.Product.Id==product).ToArray();
            if(entries.Length==0||entries[0].Product.Mode!="ready-stock")return null;
            var levels=entries.Select(v=>stock[v.Option.Id]).ToArray();
            var item=entries[0].Product with
            {
                Options=entries.Select((v,i)=>v.Option with {Available=levels[i].Available}).ToArray()
            };
            return new(item,1+levels.Sum(l=>l.Revision-1));
        }
    }
}
