namespace Merchora.Application.Rehearsal;

public sealed record SalesDay(DateOnly Date,int Payments,decimal Gross,decimal Refunds)
{
    public decimal Net=>Gross-Refunds;
}

public sealed record SellerDashboard(string Currency,IReadOnlyList<SalesDay> Days)
{
    public int Payments=>Days.Sum(d=>d.Payments);
    public decimal Gross=>Days.Sum(d=>d.Gross);
    public decimal Refunds=>Days.Sum(d=>d.Refunds);
    public decimal Net=>Gross-Refunds;
}

public sealed partial class OrderSandbox
{
    public SellerDashboard? Dashboard(StoreScope current,IdentityKey actor,string currency,int days)
    {
        if(current!=scope||actor!=seller||days is not (7 or 30))return null;
        lock(gate)
        {
            if(!catalog.Values.Any(v=>v.Option.Currency==currency))return null;
            var now=clock.GetUtcNow();
            var start=DateOnly.FromDateTime(now.UtcDateTime).AddDays(1-days);
            var series=Enumerable.Range(0,days).Select(i=>new SalesDay(start.AddDays(i),0,0,0)).ToArray();
            foreach(var order in orders.Values)
            {
                var r=order.Receipt;
                if(r.Currency!=currency)continue;
                foreach(var e in r.History)
                {
                    if(e.Status is not ("Paid (mock)" or "Refunded (mock)")||e.At>now)continue;
                    int i=DateOnly.FromDateTime(e.At.UtcDateTime).DayNumber-start.DayNumber;
                    if(i<0)continue;
                    var day=series[i];
                    var amount=r.Quote??r.Total;
                    series[i]=e.Status=="Paid (mock)"
                        ?day with {Payments=day.Payments+1,Gross=day.Gross+amount}
                        :day with {Refunds=day.Refunds+amount};
                }
            }
            return new(currency,Array.AsReadOnly(series));
        }
    }
}

public sealed partial class MultiStoreCheckout
{
    public SellerDashboard? Dashboard(StoreScope scope,IdentityKey actor,string currency,int days)
    {
        lock(gate)return stores.GetValueOrDefault(scope)?.Book.Dashboard(scope,actor,currency,days);
    }
}
