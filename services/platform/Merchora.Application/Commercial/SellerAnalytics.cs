namespace Merchora.Application.Rehearsal;

public sealed record SalesDay(DateOnly Date,int Payments,decimal Gross,decimal Refunds)
{
    public decimal Net=>Gross-Refunds;
}

public sealed record ProductResult(Guid Product,string Title,int Sold=0,int Refunded=0,decimal Net=0);
public sealed record StockInsight(Guid Variant,string Title,string Size,string Color,int OnHand,int Held)
{
    public int Available=>Math.Max(0,OnHand-Held);
    public string Status=>Held>OnHand?"Shortage":Available==0?"Out of stock":Available<=2?"Low":"In stock";
}

public sealed record SellerDashboard(string Currency,IReadOnlyList<SalesDay> Days,
    IReadOnlyList<ProductResult> Products,IReadOnlyList<StockInsight> Inventory)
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
            var options=catalog.Values.Where(v=>v.Option.Currency==currency).ToArray();
            var results=options.DistinctBy(v=>v.Product.Id).ToDictionary(v=>v.Product.Id,
                v=>new ProductResult(v.Product.Id,v.Product.Title));
            var holds=new Dictionary<Guid,int>();
            foreach(var order in orders.Values)
            {
                var r=order.Receipt;
                if(r.Currency!=currency)continue;
                // Derive active holds without writing expiry events during a report.
                if(r.Mode=="ready-stock"&&(order.Deadline>now||r.Status is "Paid (mock)" or "Packing"))
                    foreach(var l in r.Lines)
                        holds[l.Input.Variant]=holds.GetValueOrDefault(l.Input.Variant)+l.Input.Quantity;
                foreach(var e in r.History)
                {
                    if(e.Status is not ("Paid (mock)" or "Refunded (mock)")||e.At>now)continue;
                    int i=DateOnly.FromDateTime(e.At.UtcDateTime).DayNumber-start.DayNumber;
                    if(i<0)continue;
                    var day=series[i];
                    var amount=r.Quote??r.Total;
                    var digits=Pricing.Digits(currency);
                    decimal cumulative=0,allocated=0;
                    foreach(var line in r.Lines.Select(l=>l.Input))
                    {
                        cumulative+=Pricing.Parse(line.Price,digits)!.Value*line.Quantity;
                        // Round cumulative shares so the final product absorbs any residual cents.
                        var target=cumulative==r.Total?amount:decimal.Round(cumulative/r.Total*amount,digits);
                        var share=target-allocated;
                        allocated=target;
                        var product=results[line.Product];
                        results[line.Product]=e.Status=="Paid (mock)"
                            ?product with {Sold=product.Sold+line.Quantity,Net=product.Net+share}
                            :product with {Refunded=product.Refunded+line.Quantity,Net=product.Net-share};
                    }
                    series[i]=e.Status=="Paid (mock)"
                        ?day with {Payments=day.Payments+1,Gross=day.Gross+amount}
                        :day with {Refunds=day.Refunds+amount};
                }
            }
            var inventory=options.Where(v=>v.Option.Available!=null).Select(v=>
                new StockInsight(v.Option.Id,v.Product.Title,v.Option.Size,v.Option.Color,
                    stock[v.Option.Id].OnHand,holds.GetValueOrDefault(v.Option.Id))).ToArray();
            return new(currency,Array.AsReadOnly(series),
                results.Values.OrderByDescending(p=>p.Net).ThenBy(p=>p.Title,StringComparer.Ordinal).ToArray(),inventory);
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
