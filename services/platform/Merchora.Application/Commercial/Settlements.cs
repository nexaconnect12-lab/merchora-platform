using Merchora.Application;

namespace Merchora.Application.Rehearsal;

public sealed record SettlementLine(Guid Order,string Currency,decimal Gross,decimal Fee,decimal Net,int FeeBasisPoints);
public sealed record Statement(string Currency,decimal Gross,decimal Fee,decimal Net,IReadOnlyList<SettlementLine> Lines);

public sealed partial class CommercialSandbox
{
    private readonly Dictionary<Guid,SettlementLine> settlements=[];
    public CommandReceipt? Reconcile(StoreScope current,Guid operation,PreviewReceipt order,int paymentRevision,int feeBasisPoints)
    {
        if(order.Status!="Delivered" || feeBasisPoints is <0 or >10000)return null;
        return Apply(current,operation,"reconcile",order.Id,
            new {order.Revision,order.Currency,order.Total,order.Quote,paymentRevision,feeBasisPoints},()=>{
            if(settlements.ContainsKey(order.Id) || payments.GetValueOrDefault(order.Id) is not {Status:"Captured"} p ||
                order.Revision<=p.OrderRevision || p.Revision!=paymentRevision ||
                p.Currency!=order.Currency || p.Amount!=(order.Quote??order.Total))return false;
            var fee=decimal.Round(p.Amount*feeBasisPoints/10000m,Pricing.Digits(p.Currency),MidpointRounding.AwayFromZero);
            settlements.Add(order.Id,new(order.Id,p.Currency,p.Amount,fee,p.Amount-fee,feeBasisPoints));
            return true;
        });
    }

    public Statement? Report(StoreScope current,string currency)
    {
        if(current!=scope)return null;
        lock(gate)
        {
            var lines=settlements.Values.Where(l=>l.Currency==currency).OrderBy(l=>l.Order).ToArray();
            return new(currency,lines.Sum(l=>l.Gross),lines.Sum(l=>l.Fee),lines.Sum(l=>l.Net),Array.AsReadOnly(lines));
        }
    }
}
