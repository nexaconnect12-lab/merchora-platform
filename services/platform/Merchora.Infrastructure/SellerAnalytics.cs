using Merchora.Application;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed record InventoryMetric(string Title,string Sku,string Size,string Color,int Verified,int Held,bool Current)
{
    public int ReorderAt {get;init;}=2;
    public long Incoming {get;init;}
    public long Dispatched {get;init;}
    public int WindowDays {get;init;}=30;
    public long? DaysOfCover=>Current && Dispatched>0?(long)Available*WindowDays/Dispatched:null;
    public long? Suggested=>Current?Math.Max(0L,ReorderAt+1L+Held-Verified-Incoming):null;
    public int Damaged {get;init;}
    public int Available=>Math.Max(0,Verified-Held);
    public int Shortage=>Math.Max(0,Held-Verified);
    public string Status=>Shortage>0?"Shortage":!Current?"Verify stock":Available==0?"Out of stock":
        Available<=ReorderAt?"Low":"In stock";
}

public sealed record StoreAnalytics(DateTimeOffset AsOf,CommerceReport Sales,InventoryMetric[] Inventory,
    int OpenReturns,int AwaitingDispatch,int InTransit,int Unsettled);

public sealed partial class Studio
{
    public async Task<StoreAnalytics?> Analytics(IdentityKey actor,Guid tenant,Guid store,int days,CancellationToken ct)
    {
        if(days is not (7 or 30))return null;
        await using var tx=db.Database.IsNpgsql()
            ?await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct)
            :await db.Database.BeginTransactionAsync(ct);
        if(!await Editors(actor,tenant,store).AnyAsync(m=>m.CanApproveProducts,ct))return null;
        var now=InventoryNow();
        var rows=await Orders(tenant,store).AsNoTracking().OrderBy(o=>o.Id).ToArrayAsync(ct);
        var orders=rows.Select(o=>Effective(o.Read(),now)).ToArray();
        var sales=CommerceReport.Build(orders,now,days);
        if(sales==null)return null;
        var held=AllocationTotals(orders);
        var drafts=Scoped(actor,tenant,store).AsNoTracking();
        var checks=await (from d in drafts
            join link in db.Set<SourceLink>() on new {d.TenantId,d.StoreId,DraftId=d.Id}
                equals new {link.TenantId,link.StoreId,link.DraftId}
            join shop in db.Set<SourceShop>() on new {link.TenantId,link.StoreId,link.ShopId}
                equals new {shop.TenantId,shop.StoreId,ShopId=shop.Id}
            join a in db.Set<SourcingAvailability>() on new {link.TenantId,link.StoreId,link.DraftId,link.ShopId}
                equals new {a.TenantId,a.StoreId,a.DraftId,a.ShopId}
            select new {d.Id,d.Revision,link.ShopId,Shop=shop.Revision,Link=link.Revision,Check=a})
            .AsNoTracking().ToDictionaryAsync(x=>x.Id,ct);
        var variants=await (from d in drafts
            join v in db.Set<ProductVariant>() on new {d.TenantId,d.StoreId,DraftId=d.Id}
                equals new {v.TenantId,v.StoreId,v.DraftId}
            orderby v.SkuKey,v.Id
            select new {d.Name,v.Id,v.DraftId,v.Sku,v.Size,v.Color,v.Revision,v.Stock,v.Archived}).ToArrayAsync(ct);
        var stock=new List<InventoryMetric>();
        foreach(var v in variants)
        {
            var allocated=held.GetValueOrDefault((v.DraftId,v.Id));
            if(v.Archived && allocated==0)continue;
            var current=!v.Archived && v.Stock is {} count && count.VariantRevision==v.Revision &&
                checks.TryGetValue(v.DraftId,out var c) && count.Pin==new StockPin(c.ShopId,c.Link,c.Check.Revision) &&
                c.Check.Describe(c.Revision,c.Shop,c.Link,now.ToUnixTimeSeconds()).EligibleForInventoryReview;
            stock.Add(new(v.Name,v.Sku,v.Size,v.Color,current?v.Stock!.Quantity:0,allocated,current)
            {
                Damaged=v.Stock?.Damaged??0,ReorderAt=v.Stock?.ReorderAt??2,WindowDays=days,
                Incoming=v.Stock?.Purchases.Sum(p=>(long)p.Outstanding)??0,
                Dispatched=v.Stock?.Movements.Where(m=>m.Action=="dispatch" && m.At>now.AddDays(-days) && m.At<=now)
                    .Sum(m=>(long)m.Units)??0
            });
        }
        return new(now,sales,stock.OrderByDescending(s=>s.Shortage).ThenBy(s=>s.Available).ToArray(),
            orders.Count(o=>o.ReturnState is "Requested" or "Approved" or "Received"),
            orders.Count(o=>o.Payment!=null && o.Status is "Paid (mock)" or "Packing"),
            orders.Count(o=>o.Payment!=null && o.Status is "Shipped" or "In transit"),
            orders.Count(o=>o.Payment is {Settled:false} p && p.Captured>p.Refunded));
    }
}
