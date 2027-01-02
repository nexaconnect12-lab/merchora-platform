using Merchora.Application;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

internal sealed class ProductVariant
{
    public Guid TenantId { get; init; }
    public Guid StoreId { get; init; }
    public Guid DraftId { get; init; }
    public Guid Id { get; init; }
    public int Revision { get; set; }
    public string Size { get; set; } = "";
    public string Color { get; set; } = "";
    public string Sku { get; set; } = "";
    public string SizeKey { get; set; } = "";
    public string ColorKey { get; set; } = "";
    public string SkuKey { get; set; } = "";
    public bool Archived { get; set; }
    public ChannelPrice[]? Quotes { get; set; }
    public VariantPrice? Price { get; set; }
    public InventoryItem? Stock { get; set; }
}

public sealed partial class Studio : IMerchandising
{
    private IQueryable<ProductVariant> Options(Guid tenant,Guid store,Guid draft) =>
        db.Set<ProductVariant>().Where(v => v.TenantId == tenant && v.StoreId == store && v.DraftId == draft);

    private async Task LockSkuDirectory(Guid tenant,Guid store,CancellationToken ct)
    {
        if (db.Database.IsNpgsql())
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Stores\" WHERE \"TenantId\"={tenant} AND \"Id\"={store} FOR NO KEY UPDATE",ct);
    }

    private static StockPin? Verification(AvailabilityView? source) =>
        source?.Configuration is { EligibleForInventoryReview:true } check
            ? new(source.Shop.Id,source.SourceRevision,check.Revision) : null;

    public async Task<MerchandisingView?> Workspace(IdentityKey actor,Guid tenant,Guid store,Guid draft,CancellationToken ct)
    {
        await using var snapshot=db.Database.IsNpgsql()
            ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct)
            : await db.Database.BeginTransactionAsync(ct);
        var view=await LoadWorkspace(actor,tenant,store,draft,ct);
        if(view==null)return null;
        var allocated=await Allocated(tenant,store,ct,null);
        var returns=(await Orders(tenant,store).AsNoTracking().ToArrayAsync(ct))
            .Where(IsSplit).Select(o=>o.Read()).Where(IsReceived).ToArray();
        var approve=await Editors(actor,tenant,store).AnyAsync(m=>m.CanApproveProducts,ct);
        return view with {CanApproveStock=approve,Variants=view.Variants.Select(v=>v with {
            Returns=v.Stock is {} stock ? returns.SelectMany(o=>o.Lines
                .Where(l=>l.Input.Draft==draft && l.Input.Variant==v.Id)
                .Select(l=>Lot(stock,o.Id,l.Input.Quantity,v.Revision,approve))).ToArray() : [],
            Allocated=allocated.GetValueOrDefault((draft,v.Id))
        }).ToArray()};
    }

    private async Task<MerchandisingView?> LoadWorkspace(IdentityKey actor,Guid tenant,Guid store,Guid draft,CancellationToken ct)
    {
        var product=await Scoped(actor,tenant,store).Where(d=>d.Id==draft)
            .Select(d=>new {d.Name,d.Revision}).SingleOrDefaultAsync(ct);
        if(product==null) return null;
        var rows=await Options(tenant,store,draft).AsNoTracking().OrderBy(v=>v.Archived).ThenBy(v=>v.SkuKey).ToArrayAsync(ct);
        var source=await ReadAvailability(actor,tenant,store,draft,ct);
        var pin=Verification(source);
        var cost=await CostBasis(actor,tenant,store,draft,ct);
        var variants=rows.Select(v=>new VariantInfo(v.Id,v.Revision,v.Size,v.Color,v.Sku,v.Archived,v.Stock,
            !v.Archived && pin!=null && v.Stock is {} stock && stock.Pin==pin && stock.VariantRevision==v.Revision
                ? stock.Quantity : 0,v.Price,!v.Archived && v.Price is {} price && price.Pin==cost &&
                price.VariantRevision==v.Revision && price.DraftRevision==product.Revision,v.Quotes??[])).ToArray();
        var conversion=await Conversion(actor,tenant,store,draft,variants,ct);
        var listings=await ListingOptions(actor,tenant,store,draft,product.Revision,conversion,source,variants,ct);
        return new(product.Name,product.Revision,variants,pin,source?.Configuration?.ExpiresAt,cost,conversion,listings){Supplier=source?.Shop};
    }

    public async Task<SourceResult> RecordStock(IdentityKey actor,Guid tenant,Guid store,Guid draft,CountStock input,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var revision=await LockSourcing(actor,tenant,store,draft,ct);
        if(revision==null) return SourceResult.Missing;
        var row=await Options(tenant,store,draft).AsTracking().SingleOrDefaultAsync(v=>v.Id==input.Id,ct);
        if(row==null) return SourceResult.Missing;
        if(!input.Valid() || revision!=input.DraftRevision || row.Archived || row.Revision!=input.VariantRevision ||
            (row.Stock?.Revision??0)!=input.ExpectedRevision) return SourceResult.Conflict;
        var pin=Verification(await ReadAvailability(actor,tenant,store,draft,ct));
        if(input.Quantity>0 && (pin==null || input.Pin!=pin)) return SourceResult.Conflict;
        var member=await Editors(actor,tenant,store).SingleAsync(ct);
        // A legacy approval can only be verified against the count it was issued for.
        // Upgrade it under the same lock before replacing that count. Never refresh stale content.
        var master=await Masters(tenant,store).AsTracking().SingleOrDefaultAsync(p=>p.DraftId==draft,ct);
        if(master?.Listings?.SingleOrDefault(l=>l.Channel=="store") is {} saved)
        {
            var workspace=await LoadWorkspace(actor,tenant,store,draft,ct);
            var listing=workspace?.Listings?.Channels.Single(c=>c.Channel=="store");
            if(listing is {Stale:false} && listing.Binding!=saved.Binding)
                master.Listings=master.Listings.Select(l=>l.Channel=="store" ? l with {Binding=listing.Binding} : l).ToArray();
        }
        var prior=row.Stock;
        row.Stock=new(input.ExpectedRevision+1,input.Quantity,AvailabilityTime(),row.Revision,pin)
        {
            Campaign=prior?.VariantRevision==row.Revision?prior.Campaign:null,
            Purchases=prior?.Purchases??[],
            ReorderAt=prior?.ReorderAt,
            Movements=[..prior?.Movements??[],new(input.ExpectedRevision+1,InventoryNow(),member.UserProfileId,
                row.Sku,null,"count",input.Quantity,prior?.Quantity??0,input.Quantity,0)]
        };
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return SourceResult.Saved;
    }

    public async Task<SourceResult> ChangeVariant(IdentityKey actor,Guid tenant,Guid store,Guid draft,SaveVariant input,CancellationToken ct)
    {
        if (!input.Valid()) throw new ArgumentException(nameof(input));
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var revision = await LockSourcing(actor,tenant,store,draft,ct);
        if (revision == null) return SourceResult.Missing;
        if (revision != input.DraftRevision) return SourceResult.Conflict;
        var options = Options(tenant,store,draft);
        var row = await options.AsTracking().SingleOrDefaultAsync(v => v.Id == input.Id,ct);
        if ((row?.Revision ?? 0) != input.ExpectedRevision) return SourceResult.Conflict;
        var size=input.Size.Normalize().ToUpperInvariant();
        var color=input.Color.Normalize().ToUpperInvariant();
        var sku=input.Sku.ToUpperInvariant();
        if (await options.AnyAsync(v => v.Id != input.Id && v.SizeKey == size && v.ColorKey == color,ct) ||
            await db.Set<ProductVariant>().AnyAsync(v => v.TenantId == tenant && v.StoreId == store &&
                (v.DraftId != draft || v.Id != input.Id) && v.SkuKey == sku,ct) ||
            await db.Set<StudioFact>().AnyAsync(f => f.TenantId == tenant && f.StoreId == store &&
                f.Field == "sellerSku" && EF.Property<string>(f,"SkuKey") == sku,ct)) return SourceResult.Conflict;
        if (row == null)
        {
            if (await options.CountAsync(ct) >= 100) return SourceResult.Conflict;
            row = new ProductVariant { TenantId=tenant,StoreId=store,DraftId=draft,Id=input.Id };
            db.Add(row);
        }
        if(row.Stock?.Purchases.Any(p=>p.Outstanding>0)==true)return SourceResult.Conflict;
        row.Size=input.Size;
        row.Color=input.Color;
        row.Sku=input.Sku;
        row.SizeKey=size;
        row.ColorKey=color;
        row.SkuKey=sku;
        row.Archived=input.Archived;
        row.Revision++;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return SourceResult.Saved;
    }
}
