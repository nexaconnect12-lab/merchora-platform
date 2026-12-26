using Merchora.Application;
using Merchora.Domain;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

internal sealed class CatalogProduct
{
    public Guid TenantId { get; init; }
    public Guid StoreId { get; init; }
    public Guid DraftId { get; init; }
    public Guid Id { get; init; }=Guid.NewGuid();
    public int Revision { get; set; }
    public string Name { get; set; }="";
    public required ProductSnapshot Snapshot { get; set; }
    public string SearchKey { get; set; }="";
    public bool HasPhoto { get; set; }
    public StoreListing[]? Listings { get; set; }
    public bool Archived { get; set; }
}

public sealed partial class Studio
{
    private IQueryable<CatalogProduct> Masters(Guid tenant,Guid store) =>
        db.Set<CatalogProduct>().Where(p=>p.TenantId==tenant && p.StoreId==store);

    private async Task<ConversionView> Conversion(IdentityKey actor,Guid tenant,Guid store,Guid draft,
        VariantInfo[] variants,CancellationToken ct)
    {
        var summary=await Summaries(Scoped(actor,tenant,store).Where(d=>d.Id==draft))
            .Select(d=>new {d.Ready,d.ApprovedPhoto}).SingleAsync(ct);
        var product=await Masters(tenant,store).AsNoTracking().SingleOrDefaultAsync(p=>p.DraftId==draft,ct);
        return new(summary.Ready && variants.Any(v=>!v.Archived),variants.Sum(v=>(long)v.Revision),
            summary.ApprovedPhoto,product==null?null:new(product.Id,product.Name,product.Revision,product.Snapshot,product.Archived));
    }

    public async Task<SourceResult> ConvertDraft(IdentityKey actor,Guid tenant,Guid store,Guid draft,ConvertProduct input,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var revision=await LockSourcing(actor,tenant,store,draft,ct);
        if(revision==null) return SourceResult.Missing;
        var view=await LoadWorkspace(actor,tenant,store,draft,ct);
        if(!input.Valid() || view==null || revision!=input.DraftRevision || !view.Conversion.Ready ||
            view.Conversion.VariantRevision!=input.VariantRevision || view.Conversion.ApprovedPhoto!=input.ApprovedPhoto ||
            (view.Conversion.Product?.Revision??0)!=input.ExpectedRevision) return SourceResult.Conflict;
        var facts=await db.Set<StudioFact>().AsNoTracking().Where(f=>f.TenantId==tenant && f.StoreId==store &&
            f.DraftId==draft && f.Source==Provenance.UserConfirmed).ToDictionaryAsync(f=>f.Field,f=>f.Value,ct);
        var snapshot=new ProductSnapshot(input.DraftRevision,input.VariantRevision,input.ApprovedPhoto,facts,
            view.Variants.Where(v=>!v.Archived).Select(v=>new CatalogVariant(v.Id,v.Revision,v.Sku,v.Size,v.Color)).ToArray());
        var row=await Masters(tenant,store).AsTracking().SingleOrDefaultAsync(p=>p.DraftId==draft,ct);
        if(row==null)
        {
            row=new CatalogProduct {TenantId=tenant,StoreId=store,DraftId=draft,Snapshot=snapshot};
            db.Add(row);
        }
        if(row.Archived) return SourceResult.Conflict;
        row.SearchKey=string.Join("\n",new[]{view.Name}.Concat(snapshot.Variants.Select(v=>v.Sku))).ToUpperInvariant();
        row.HasPhoto=snapshot.ApprovedPhoto>0;
        row.Name=view.Name;
        row.Snapshot=snapshot;
        row.Revision++;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return SourceResult.Saved;
    }
}
