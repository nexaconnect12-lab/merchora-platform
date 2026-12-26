using Merchora.Application;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed partial class Studio
{
    private async Task<ShopItem?> Offer(IdentityKey actor,Guid tenant,Guid store,Guid draft,CancellationToken ct)
    {
        var view=await LoadWorkspace(actor,tenant,store,draft,ct);
        if(view?.Conversion.Product is not {Archived:false} p || !view.Conversion.Matches(view.DraftRevision) ||
            view.Listings?.Channels.SingleOrDefault(c=>c.Channel=="store") is not
            {Status:"Approved privately",Stale:false,Blocker:null} listing) return null;
        var preview=listing.Preview;
        var variants=view.Variants.Where(v=>!v.Archived).ToArray();
        if(preview.Photo<=0 || variants.Length==0 || variants.Length!=preview.Options.Length) return null;
        var options=variants.Select((v,index)=>new ShopOption(v.Id,v.Size,v.Color,preview.Options[index].Price,
            preview.Options[index].Currency,preview.Mode=="ready-stock"?v.VerifiedQuantity:null)).ToArray();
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
        var candidates=await Masters(tenant,store).AsNoTracking().Where(p=>!p.Archived && p.HasPhoto && p.Listings!=null)
            .OrderBy(p=>p.Name).ThenBy(p=>p.Id).Select(p=>p.DraftId)
            .Skip((input.Page-1)*size).Take(size+1).ToArrayAsync(ct);
        var items=new List<ShopItem>();
        foreach(var id in candidates.Take(size))
            if(await Offer(actor,tenant,store,id,ct) is {} item) items.Add(item);
        return new(shop.Name,shop.Slug,items.ToArray(),candidates.Length>size);
    }
}
