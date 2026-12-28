namespace Merchora.Application.Rehearsal;

public sealed partial class OrderSandbox
{
    public CommandReceipt? Decide(StoreScope current,IdentityKey actor,Guid operation,OrderDecision decision)
    {
        if(!decision.Valid())return null;
        return Apply(current,actor,operation,decision.Action,decision.Id,decision,now=>{
            if(!orders.TryGetValue(decision.Id,out var order))return false;
            var r=order.Receipt;
            if(r.Revision!=decision.Revision)return false;
            var isBuyer=actor==order.Buyer;
            var isSeller=actor==seller;
            var ready=r.Mode=="ready-stock";
            var status=(decision.Action,r.Status) switch
            {
                ("reserve","Requested") when isSeller&&ready=>"Accepted",
                ("quote","Requested") when isSeller&&!ready=>"Quoted",
                ("accept","Quoted") when isBuyer=>"Accepted",
                ("decline","Requested" or "Quoted") when isSeller=>"Declined",
                ("cancel","Requested" or "Quoted" or "Accepted") when isBuyer=>"Cancelled",
                ("pay","Accepted") when isBuyer=>"Paid (mock)",
                ("pack","Paid (mock)") when isSeller=>"Packing",
                ("refund","Paid (mock)" or "Packing") when isSeller=>"Refunded (mock)",
                ("ship","Packing") when isSeller=>"Shipped",
                ("deliver","Shipped") when isSeller=>"Delivered",
                _=>null
            };
            if(status==null)return false;
            if(ready&&status is ("Accepted" or "Paid (mock)" or "Packing" or "Shipped")&&
                r.Lines.Any(l=>stock[l.Input.Variant].Shortage>0))return false;
            var quote=r.Quote;
            if(status=="Quoted")
            {
                quote=Pricing.Parse(decision.Amount,Pricing.Digits(r.Currency));
                if(quote is not >0)return false;
            }
            var updated=r with
            {
                Revision=r.Revision+1,Status=status,Quote=quote,
                Tracking=status=="Shipped"?decision.Tracking:r.Tracking,
                History=[..r.History,new(status,now)]
            };
            // The initial deadline covers both Seller confirmation and buyer mock payment.
            if(status is "Cancelled" or "Declined" or "Refunded (mock)")Move(r,-1);
            if(status=="Shipped")Move(r,-1,-1);
            orders[r.Id]=order with {Receipt=updated,Deadline=status=="Accepted"?order.Deadline:null};
            return true;
        });
    }
}
