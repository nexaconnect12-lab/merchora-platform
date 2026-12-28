namespace Merchora.Application.Rehearsal;

public sealed record UnitCancellation(Guid Id,int Revision,Guid Variant,int Units,bool Confirmed);
public sealed record CheckoutBalance(decimal Original,decimal Current,string Currency,bool Estimated);

public sealed partial class OrderSandbox
{
    internal CommandReceipt? Reduce(StoreScope current,IdentityKey actor,Guid operation,UnitCancellation change)
    {
        if(!change.Confirmed||change.Units<1)return null;
        return Apply(current,actor,operation,"reduce",change.Id,change,now=>{
            if(!orders.TryGetValue(change.Id,out var order)||order.Buyer!=actor)return false;
            var r=order.Receipt;
            if(r.Revision!=change.Revision||r.Mode!="ready-stock"||r.Status is not ("Requested" or "Accepted"))return false;
            var line=r.Lines.SingleOrDefault(l=>l.Input.Variant==change.Variant);
            if(line==null||line.Input.Quantity<change.Units)return false;
            var remaining=line.Input.Quantity-change.Units;
            // The last unit requires an explicit whole-order cancellation.
            if(remaining==0&&r.Lines.Length==1)return false;
            var price=Pricing.Parse(line.Input.Price,Pricing.Digits(r.Currency))!.Value;
            var updated=r with {
                Revision=r.Revision+1,Total=r.Total-price*change.Units,
                Lines=r.Lines.Select(l=>l==line?line with {Input=line.Input with {Quantity=remaining}}:l)
                    .Where(l=>l.Input.Quantity>0).ToArray(),
                History=[..r.History,new($"Cancelled {change.Units} × {line.Title} ({change.Variant})",now)]
            };
            Move(r with {Lines=[line with {Input=line.Input with {Quantity=change.Units}}]},-1);
            orders[r.Id]=order with {Receipt=updated};
            return true;
        });
    }
}

public sealed partial class MultiStoreCheckout
{
    private readonly Dictionary<Guid,StoreScope> changes=[];
    private CommandReceipt? Change(StoreScope scope,Guid operation,Func<OrderSandbox,CommandReceipt?> apply)
    {
        lock(gate)
        {
            if(!stores.TryGetValue(scope,out var store)||placed.ContainsKey(operation)||
                changes.TryGetValue(operation,out var prior)&&prior!=scope)return null;
            var result=apply(store.Book);
            if(result!=null)changes[operation]=scope;
            return result;
        }
    }

    public CommandReceipt? Decide(StoreScope scope,IdentityKey actor,Guid operation,OrderDecision decision)=>
        Change(scope,operation,b=>b.Decide(scope,actor,operation,decision));

    public CommandReceipt? CancelUnits(StoreScope scope,IdentityKey actor,Guid operation,UnitCancellation change)=>
        Change(scope,operation,b=>b.Reduce(scope,actor,operation,change));

    public CheckoutBalance? Balance(IdentityKey buyer,Guid checkout)
    {
        lock(gate)
        {
            var receipts=BuyerOrders(buyer,checkout);
            if(receipts==null)return null;
            var review=reviews[placed[checkout].Result.Review].Review;
            var active=receipts.Where(r=>r.Status is not ("Cancelled" or "Expired" or "Declined" or "Refunded (mock)")).ToArray();
            return new(review.Total,active.Sum(r=>r.Quote??r.Total),review.Currency,
                active.Any(r=>r.Mode=="pre-order"&&r.Status is "Requested" or "Quoted"));
        }
    }
}
