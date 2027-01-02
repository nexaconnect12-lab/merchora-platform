namespace Merchora.Application.Rehearsal;

public sealed record PhysicalCount(Guid Variant,int ExpectedRevision,int Units);
public sealed record CountEvent(Guid Operation,DateTimeOffset At,string Reason,int Before,int After,int Revision);
public sealed record StockReview(InventoryPosition Position,int Opening,long Adjustments,int Shipped,
    int Outstanding,IReadOnlyList<CountEvent> History)
{
    public bool Balanced=>Opening+Adjustments-Shipped==Position.OnHand&&Outstanding==Position.Held;
}

public sealed partial class OrderSandbox
{
    private readonly Dictionary<Guid,List<CountEvent>> counts=[];

    // Absolute physical counts. Holds are separately derived from open orders.
    public CommandReceipt? Reconcile(StoreScope current,IdentityKey actor,Guid operation,
        string reason,PhysicalCount[] values,bool confirmed)
    {
        if(actor!=seller||!confirmed||reason is not ("count" or "restock" or "damage")||
           values is not {Length:>=1 and <=100})return null;
        var batch=values.ToArray();
        if(batch.Any(c=>c==null||c.Units<0)||batch.DistinctBy(c=>c.Variant).Count()!=batch.Length)return null;
        return Apply(current,actor,operation,"reconcile",scope.Store,new {reason,batch},now=>{
            foreach(var count in batch)
            {
                if(!stock.TryGetValue(count.Variant,out var level)||count.ExpectedRevision!=level.Revision||
                    reason=="restock"&&count.Units<=level.OnHand||
                    reason=="damage"&&count.Units>=level.OnHand)return false;
            }
            foreach(var count in batch)
            {
                var level=stock[count.Variant];
                var next=level with {Revision=level.Revision+1,OnHand=count.Units};
                if(!counts.TryGetValue(count.Variant,out var history))counts.Add(count.Variant,history=[]);
                history.Add(new(operation,now,reason,level.OnHand,next.OnHand,next.Revision));
                stock[count.Variant]=next;
            }
            return true;
        });
    }

    public StockReview? ReviewStock(StoreScope current,IdentityKey actor,Guid variant)
    {
        if(current!=scope||actor!=seller)return null;
        lock(gate)
        {
            Expire(clock.GetUtcNow());
            if(!stock.TryGetValue(variant,out var level))return null;
            var opening=catalog[variant].Option.Available!.Value;
            var history=counts.TryGetValue(variant,out var log)?log.ToArray():[];
            var outstanding=0;
            var shipped=0;
            foreach(var order in orders.Values)
            {
                var units=order.Receipt.Lines.SingleOrDefault(l=>l.Input.Variant==variant)?.Input.Quantity??0;
                switch(order.Receipt.Status)
                {
                    case "Requested" or "Accepted" or "Paid (mock)" or "Packing": outstanding+=units; break;
                    case "Shipped" or "Delivered": shipped+=units; break;
                }
            }
            return new(level,opening,history.Sum(e=>(long)e.After-e.Before),shipped,outstanding,
                Array.AsReadOnly(history));
        }
    }
}
