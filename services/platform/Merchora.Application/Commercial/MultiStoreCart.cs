namespace Merchora.Application.Rehearsal;

public sealed record DemoStore(StoreScope Scope,IdentityKey Seller,string Name,ShopItem[] Products);
public sealed record CartPick(StoreScope Scope,Guid Variant,int Units);
public sealed record ReviewedPick(RequestedLine Line,string Title,string Size,string Color,int? Available,int? StockRevision);
public sealed record SellerGroup(StoreScope Scope,string Store,string Mode,IReadOnlyList<ReviewedPick> Items,decimal Subtotal);
public sealed record CheckoutReview(Guid Id,string Address,IReadOnlyList<SellerGroup> Groups,decimal Total,string Currency)
{
    public bool Estimated=>Groups.Any(g=>g.Mode=="pre-order");
}

public sealed partial class OrderSandbox
{
    // Only the enclosing rehearsal can supply a store. A review does not materialize expirations.
    internal (string Mode,ReviewedPick Item)? Inspect(CartPick pick,DateTimeOffset now)
    {
        if(pick.Scope!=scope||pick.Units is <1 or >99||!catalog.TryGetValue(pick.Variant,out var row))return null;
        var (product,option)=row;
        int? available=null,revision=null;
        if(stock.TryGetValue(pick.Variant,out var level))
        {
            var released=orders.Values.Where(o=>o.Deadline<=now)
                .SelectMany(o=>o.Receipt.Lines).Where(l=>l.Input.Variant==pick.Variant).ToArray();
            available=Math.Max(0,level.OnHand-level.Held+released.Sum(l=>l.Input.Quantity));
            revision=level.Revision+released.Length;
            if(available<pick.Units)return null;
        }
        var line=new RequestedLine(product.Id,product.DraftId,option.Id,product.Revision,
            product.ListingRevision,pick.Units,option.Price,option.Currency);
        return (product.Mode,new ReviewedPick(line,product.Title,option.Size,option.Color,available,revision));
    }
}

// The coordinator owns all books. No independently writable store escapes its lock.
public sealed partial class MultiStoreCheckout
{
    private sealed record Store(string Name,OrderSandbox Book);
    private sealed record Pending(IdentityKey Buyer,CheckoutReview Review);
    private readonly Dictionary<StoreScope,Store> stores=[];
    private readonly HashSet<IdentityKey> buyers;
    private readonly Dictionary<Guid,Pending> reviews=[];
    private readonly object gate=new();
    private readonly TimeProvider clock;

    public MultiStoreCheckout(IEnumerable<DemoStore> seed,IEnumerable<IdentityKey> customers,TimeProvider? clock=null)
    {
        this.clock=clock??TimeProvider.System;
        buyers=customers.ToHashSet();
        foreach(var s in seed)
        {
            if(string.IsNullOrWhiteSpace(s.Name))throw new ArgumentException("Expected a demo store name.");
            stores.Add(s.Scope,new(s.Name,new OrderSandbox(s.Scope,s.Seller,buyers,s.Products,this.clock)));
        }
    }

    public CheckoutReview? Review(IdentityKey buyer,string address,CartPick[] picks)
    {
        if(!buyers.Contains(buyer)||address is not ("Demo home" or "Demo office")||
           picks is not {Length:>=1 and <=10})return null;
        var cart=picks.ToArray();
        if(cart.Any(p=>p==null)||cart.DistinctBy(p=>(p.Scope,p.Variant)).Count()!=cart.Length)return null;
        lock(gate)
        {
            if(reviews.Count>=1000)return null;
            var now=clock.GetUtcNow();
            var lines=new List<(StoreScope Scope,string Mode,ReviewedPick Item)>();
            foreach(var pick in cart)
            {
                if(!stores.TryGetValue(pick.Scope,out var store)||store.Book.Inspect(pick,now) is not {} row)return null;
                lines.Add((pick.Scope,row.Mode,row.Item));
            }
            var currency=lines[0].Item.Line.Currency;
            if(lines.Any(l=>l.Item.Line.Currency!=currency))return null;
            var groups=lines.GroupBy(l=>(l.Scope,l.Mode)).Select(g=>new SellerGroup(g.Key.Scope,
                stores[g.Key.Scope].Name,g.Key.Mode,g.Select(l=>l.Item).ToList().AsReadOnly(),
                g.Sum(l=>l.Item.Line.Quantity*Pricing.Parse(l.Item.Line.Price,Pricing.Digits(currency))!.Value)))
                .ToList().AsReadOnly();
            var result=new CheckoutReview(Guid.NewGuid(),address,groups,groups.Sum(g=>g.Subtotal),currency);
            reviews.Add(result.Id,new(buyer,result));
            return result;
        }
    }

    public StockReview? Stock(StoreScope scope,IdentityKey seller,Guid variant)
    {
        lock(gate)return stores.GetValueOrDefault(scope)?.Book.ReviewStock(scope,seller,variant);
    }
}
