using Merchora.Application;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed partial class Studio
{
    private async Task<ShopItem?> Offer(IdentityKey actor,Guid tenant,Guid store,Guid draft,CancellationToken ct,Guid? exclude=null)
    {
        var view=await LoadWorkspace(actor,tenant,store,draft,ct);
        if(view?.Conversion.Product is not {Archived:false} p || !view.Conversion.Matches(view.DraftRevision) ||
            view.Listings?.Channels.SingleOrDefault(c=>c.Channel=="store") is not
            {Status:"Approved privately",Stale:false,Blocker:null} listing) return null;
        var preview=listing.Preview;
        var variants=view.Variants.Where(v=>!v.Archived).ToArray();
        if(preview.Photo<=0 || variants.Length==0 || variants.Length!=preview.Options.Length) return null;
        var held=preview.Mode=="ready-stock"?await Allocated(tenant,store,ct,exclude):new Dictionary<(Guid,Guid),int>();
        var options=variants.Select((v,index)=>new ShopOption(v.Id,v.Size,v.Color,preview.Options[index].Price,
            preview.Options[index].Currency,preview.Mode=="ready-stock"?Math.Max(0,v.VerifiedQuantity-held.GetValueOrDefault((draft,v.Id))):null)
        {
            Campaign=v.Stock?.Campaign is {} campaign && campaign.Active(listing.Revision,InventoryNow()) ? campaign:null
        }).ToArray();
        string Fact(string key)=>p.Snapshot.Attributes.GetValueOrDefault(key,"");
        return new(p.Id,draft,p.Revision,listing.Revision,preview.Title,preview.Description,
            Fact("brand"),Fact("category"),Fact("model"),preview.Mode,preview.Photo,options);
    }

    public async Task<ShopWindow?> PreviewShop(IdentityKey actor,Guid tenant,Guid store,ShopQuery input,CancellationToken ct)
    {
        if(!input.Valid()) return null;
        await using var tx=db.Database.IsNpgsql()
            ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct)
            : await db.Database.BeginTransactionAsync(ct);
        var editors=Editors(actor,tenant,store);
        var shop=await db.Stores.Where(s=>s.TenantId==tenant && s.Id==store && editors.Any())
            .Select(s=>new {s.Name,s.Slug}).SingleOrDefaultAsync(ct);
        if(shop==null) return null;
        const int size=12;
        var query=Masters(tenant,store).AsNoTracking().Where(p=>!p.Archived && p.HasPhoto && p.Listings!=null);
        if(input.Product is {} product) query=query.Where(p=>p.Id==product);
        var sorted=input.Sort=="asc"?query.OrderBy(p=>p.Name):query.OrderByDescending(p=>p.Name);
        var candidates=new List<Guid>();
        var skip=(input.Page-1)*size;
        await foreach(var row in sorted.ThenBy(p=>p.Id).Select(p=>new {p.DraftId,p.Listings,p.Snapshot})
            .AsAsyncEnumerable().WithCancellation(ct))
        {
            var listing=row.Listings?.SingleOrDefault(l=>l.Channel=="store" && l.Status=="Approved privately");
            if(listing==null || input.Mode!="" && listing.Preview.Mode!=input.Mode) continue;
            var facts=row.Snapshot.Attributes;
            var category=facts.GetValueOrDefault("category","");
            if(input.Category!="" && !category.Equals(input.Category,StringComparison.OrdinalIgnoreCase)) continue;
            if(input.Search!="" && !new[]{listing.Preview.Title,category,facts.GetValueOrDefault("brand",""),
                facts.GetValueOrDefault("model","")}.Any(v=>v.Contains(input.Search,StringComparison.OrdinalIgnoreCase))) continue;
            if(skip-- > 0) continue;
            candidates.Add(row.DraftId);
            if(candidates.Count>size) break;
        }
        var items=new List<ShopItem>();
        foreach(var id in candidates.Take(size))
            if(await Offer(actor,tenant,store,id,ct) is {} item) items.Add(item);
        return new(shop.Name,shop.Slug,items.ToArray(),candidates.Count>size);
    }
}
