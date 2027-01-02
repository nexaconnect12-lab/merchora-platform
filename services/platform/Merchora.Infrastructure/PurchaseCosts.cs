using Merchora.Application;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

internal sealed class PurchaseCost
{
    public Guid TenantId { get; init; }
    public Guid StoreId { get; init; }
    public Guid DraftId { get; init; }
    public Guid ShopId { get; init; }
    public int Revision { get; set; }
    public string Currency { get; set; } = "";
    public decimal Retail { get; set; }
    public decimal Discounted { get; set; }
    public decimal Cost { get; set; }
}

public sealed partial class Studio : IPurchaseCosts
{
    public async Task<PurchaseView?> ReadPurchase(IdentityKey actor, Guid tenant, Guid store, Guid draft, CancellationToken ct)
    {
        var result = await (from d in Scoped(actor,tenant,store).AsNoTracking()
            where d.Id == draft
            join l in db.Set<SourceLink>() on new { d.TenantId,d.StoreId,DraftId=d.Id }
                equals new { l.TenantId,l.StoreId,l.DraftId }
            join s in db.Set<SourceShop>() on new { l.TenantId,l.StoreId,l.ShopId }
                equals new { s.TenantId,s.StoreId,ShopId=s.Id }
            join cost in db.Set<PurchaseCost>() on new { l.TenantId,l.StoreId,l.DraftId,l.ShopId }
                equals new { cost.TenantId,cost.StoreId,cost.DraftId,cost.ShopId } into prices
            from price in prices.DefaultIfEmpty()
            select new { d.Name,d.Revision,SourceRevision=l.Revision,
                Shop=new ShopInfo(s.Id,s.Revision,s.Name,s.Branch,s.Country,s.Currency), Price=price })
            .SingleOrDefaultAsync(ct);
        if (result == null) return null;
        var p = result.Price;
        return new(result.Name,result.Revision,result.SourceRevision,result.Shop,p == null ? null :
            new PurchaseAmounts(p.Currency,p.Retail,p.Discounted,p.Cost).Display(p.Revision));
    }

    public async Task<(SourceResult Status, PurchaseInfo? Purchase)> SavePurchase(IdentityKey actor, Guid tenant,
        Guid store, Guid draft, SavePurchase input, CancellationToken ct)
    {
        var amounts = input.Parse() ?? throw new ArgumentException("Invalid purchase.",nameof(input));
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await LockSourcing(actor,tenant,store,draft,ct) == null) return (SourceResult.Missing,null);
        var current = await ReadPurchase(actor,tenant,store,draft,ct);
        if (current == null) return (SourceResult.Missing,null);
        if (current.Shop.Id != input.ShopId || current.Shop.Revision != input.ShopRevision ||
            current.DraftRevision != input.DraftRevision || current.SourceRevision != input.SourceRevision ||
            (current.Purchase?.Revision ?? 0) != input.ExpectedRevision) return (SourceResult.Conflict,null);

        var row = await db.Set<PurchaseCost>().AsTracking().SingleOrDefaultAsync(p => p.TenantId == tenant &&
            p.StoreId == store && p.DraftId == draft && p.ShopId == input.ShopId,ct);
        if (row == null)
        {
            row = new PurchaseCost { TenantId=tenant,StoreId=store,DraftId=draft,ShopId=input.ShopId };
            db.Add(row);
        }
        row.Revision++;
        row.Currency=amounts.Currency;
        row.Retail=amounts.Retail;
        row.Discounted=amounts.Discounted;
        row.Cost=amounts.Cost;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return (SourceResult.Saved,amounts.Display(row.Revision));
    }
}
