namespace Merchora.Application.Rehearsal;

public sealed record ChildOrder(StoreScope Scope,Guid Id,string Mode);
public sealed record PlacedCheckout(Guid Id,Guid Review,IReadOnlyList<ChildOrder> Orders);

public sealed partial class OrderSandbox
{
    // Copy mutable collections while the sole owning coordinator holds its gate.
    // Receipt snapshots are replaced, never modified in place.
    private OrderSandbox(OrderSandbox source,TimeProvider time)
    {
        scope=source.scope;
        seller=source.seller;
        customers=source.customers;
        clock=time;
        catalog=source.catalog;
        stock=new(source.stock);
        orders=new(source.orders);
        operations=new(source.operations);
        counts=source.counts.ToDictionary(p=>p.Key,p=>p.Value.ToList());
    }
    internal OrderSandbox StageCopy(TimeProvider time)=>new(this,time);
}

public sealed partial class MultiStoreCheckout
{
    private sealed class BatchClock(TimeProvider source):TimeProvider
    {
        private DateTimeOffset? sampled=source.GetUtcNow();
        public override DateTimeOffset GetUtcNow()=>sampled??source.GetUtcNow();
        public void Resume()=>sampled=null;
    }

    private readonly Dictionary<Guid,(IdentityKey Buyer,PlacedCheckout Result)> placed=[];
    private readonly HashSet<Guid> consumed=[];

    public PlacedCheckout? Confirm(IdentityKey buyer,Guid reviewId,Guid operation,bool confirmed)
    {
        if(!confirmed||operation==Guid.Empty||!buyers.Contains(buyer))return null;
        lock(gate)
        {
            if(changes.ContainsKey(operation))return null;
            if(placed.TryGetValue(operation,out var prior))
                return prior.Buyer==buyer&&prior.Result.Review==reviewId?prior.Result:null;
            if(!reviews.TryGetValue(reviewId,out var pending)||pending.Buyer!=buyer||consumed.Contains(reviewId))
                return null;

            var time=new BatchClock(clock);
            var next=new Dictionary<StoreScope,Store>();
            var children=new List<ChildOrder>();
            foreach(var group in pending.Review.Groups)
            {
                if(!next.TryGetValue(group.Scope,out var store))
                {
                    var current=stores[group.Scope];
                    store=current with {Book=current.Book.StageCopy(time)};
                    next.Add(group.Scope,store);
                }
                foreach(var expected in group.Items)
                {
                    var line=expected.Line;
                    var actual=store.Book.Inspect(new(group.Scope,line.Variant,line.Quantity),time.GetUtcNow());
                    if(actual?.Mode!=group.Mode||actual.Value.Item!=expected)return null;
                }
                var id=Guid.NewGuid();
                var request=new PreviewRequest(id,pending.Review.Address,group.Items.Select(i=>i.Line).ToArray(),true);
                if(store.Book.Place(group.Scope,buyer,Guid.NewGuid(),request)==null)return null;
                children.Add(new(group.Scope,id,group.Mode));
            }
            var result=new PlacedCheckout(operation,reviewId,children.AsReadOnly());
            time.Resume();
            foreach(var entry in next)stores[entry.Key]=entry.Value;
            consumed.Add(reviewId);
            placed.Add(operation,(buyer,result));
            return result;
        }
    }

    public PreviewReceipt? SellerOrder(StoreScope scope,IdentityKey actor,Guid order)
    {
        lock(gate)
        {
            if(buyers.Contains(actor))return null;
            return stores.GetValueOrDefault(scope)?.Book.Read(scope,actor,order);
        }
    }

    public IReadOnlyList<PreviewReceipt>? BuyerOrders(IdentityKey buyer,Guid checkout)
    {
        lock(gate)
        {
            if(!placed.TryGetValue(checkout,out var entry)||entry.Buyer!=buyer)return null;
            return entry.Result.Orders.Select(o=>stores[o.Scope].Book.Read(o.Scope,buyer,o.Id)!).ToArray();
        }
    }
}
