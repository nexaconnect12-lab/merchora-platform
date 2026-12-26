using Merchora.Application;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed partial class Studio : IPrivateCatalog
{
    public async Task<CatalogPage?> SearchCatalog(IdentityKey actor,Guid tenant,Guid store,CatalogQuery input,CancellationToken ct)
    {
        const int size=12;
        var editors=Editors(actor,tenant,store);
        if(!await editors.AnyAsync(ct)) return null;
        var query=Masters(tenant,store).AsNoTracking().Where(p=>editors.Any());
        if(input.Status!="all") query=query.Where(p=>p.Archived==(input.Status=="archived"));
        if(input.Photo!="all") query=query.Where(p=>p.HasPhoto==(input.Photo=="with"));
        var search=input.Search.ToUpperInvariant();
        if(search.Length>0) query=query.Where(p=>p.SearchKey.Contains(search));
        var count=await query.CountAsync(ct);
        var ordered=input.Order=="asc"?query.OrderBy(p=>p.SearchKey):query.OrderByDescending(p=>p.SearchKey);
        var result=await ordered.ThenBy(p=>p.Id).Skip((input.Page-1)*size).Take(size).ToArrayAsync(ct);
        return new(result.Select(p=>new CatalogCard(p.Id,p.DraftId,p.Name,p.Revision,p.Archived,p.Snapshot.ApprovedPhoto,
            p.Snapshot.Variants.Select(v=>v.Sku).ToArray())).ToArray(),count,input.Page,size);
    }

    public async Task<SourceResult> BatchCatalog(IdentityKey actor,Guid tenant,Guid store,CatalogBatch input,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(!await LockEditor(actor,tenant,store,ct)) return SourceResult.Missing;
        await LockSkuDirectory(tenant,store,ct);
        var ids=input.Items.Select(r=>r.Id).ToArray();
        var rows=await Masters(tenant,store).AsTracking().Where(p=>ids.Contains(p.Id)).ToArrayAsync(ct);
        if(rows.Length!=ids.Length || rows.Any(p=>p.Archived==input.Archived ||
            !input.Items.Any(r=>r.Id==p.Id && r.Revision==p.Revision))) return SourceResult.Conflict;
        foreach(var product in rows)
        {
            product.Archived=input.Archived;
            product.Revision++;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return SourceResult.Saved;
    }
}
