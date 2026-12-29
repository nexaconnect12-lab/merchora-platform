using System.Globalization;

namespace Merchora.Application;

public sealed record CommerceDay(DateOnly Date,int Payments,long Gross,int RefundCount,long Refunds,long Fees,long Settled)
{
    public long Net=>Gross-Refunds;
}

public sealed record ProductSales(Guid Product,string Title,int Units,long Gross);
public sealed record StoreBalance(long Captured,long Refunded,long Fees,long Settled,long Pending);
public sealed record CommerceReport(CommerceDay[] Days,ProductSales[] Products,StoreBalance Balance)
{
    public int Payments=>Days.Sum(d=>d.Payments);
    public long Gross=>Days.Sum(d=>d.Gross);
    public long Refunds=>Days.Sum(d=>d.Refunds);
    public int RefundCount=>Days.Sum(d=>d.RefundCount);
    public long Net=>Gross-Refunds;
    public long Fees=>Days.Sum(d=>d.Fees);
    public long Settled=>Days.Sum(d=>d.Settled);

    // Read immutable capture prices. Refunds are order-level and have no SKU attribution.
    public static CommerceReport? Build(IEnumerable<PreviewReceipt> source,DateTimeOffset now,int days)
    {
        if(days is not (7 or 30))return null;
        var start=DateOnly.FromDateTime(now.UtcDateTime).AddDays(1-days);
        var series=Enumerable.Range(0,days).Select(i=>new CommerceDay(start.AddDays(i),0,0,0,0,0,0)).ToArray();
        var products=new Dictionary<Guid,ProductSales>();
        var orders=new HashSet<Guid>();
        long gross=0,refunds=0,fees=0,settled=0;
        foreach(var order in source)
        {
            if(order.Payment is not {} p)continue;
            if(!orders.Add(order.Id) || order.Currency!="THB" || !IsolatedPayments.Matches(p,order.Total))return null;
            gross+=p.Captured;
            refunds+=p.Refunded;
            fees+=p.Fee;
            settled+=p.Net;
            foreach(var e in p.Entries)
            {
                var index=DateOnly.FromDateTime(e.At.UtcDateTime).DayNumber-start.DayNumber;
                if(e.At>now)return null;
                if(index<0)continue;
                var day=series[index];
                switch(e.Action)
                {
                    case "capture":
                        long total=0;
                        foreach(var line in order.Lines)
                        {
                            var input=line.Input;
                            if(input.Currency!="THB" || input.Quantity is <1 or >99 ||
                                !decimal.TryParse(input.Price,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var price)
                                || price<=0 || price>999999999999.99m || decimal.Round(price,2)!=price)return null;
                            var cents=(long)(price*100)*input.Quantity;
                            total+=cents;
                            var prior=products.GetValueOrDefault(input.Product)??new(input.Product,line.Title,0,0);
                            products[input.Product]=prior with {Units=prior.Units+input.Quantity,Gross=prior.Gross+cents};
                        }
                        if(total!=e.Cents)return null;
                        series[index]=day with {Payments=day.Payments+1,Gross=day.Gross+e.Cents};
                        break;
                    case "refund":
                        series[index]=day with {RefundCount=day.RefundCount+1,Refunds=day.Refunds+e.Cents};
                        break;
                    case "settle":
                        series[index]=day with {Fees=day.Fees+p.Fee,Settled=day.Settled+e.Cents};
                        break;
                    default:return null;
                }
            }
        }
        // JSON consumers must be able to represent every minor unit exactly.
        if(gross>9007199254740991L)return null;
        return new(series,products.Values.OrderByDescending(p=>p.Gross).ThenBy(p=>p.Product).ToArray(),
            new(gross,refunds,fees,settled,gross-refunds-fees-settled));
    }
}
