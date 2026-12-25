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

    public Task<MerchandisingView?> Workspace(IdentityKey actor,Guid tenant,Guid store,Guid draft,CancellationToken ct) =>
        Scoped(actor,tenant,store).AsNoTracking().Where(d => d.Id == draft)
            .Select(d => new MerchandisingView(d.Name,d.Revision,db.Set<ProductVariant>()
                .Where(v => v.TenantId == d.TenantId && v.StoreId == d.StoreId && v.DraftId == d.Id)
                .OrderBy(v => v.Archived).ThenBy(v => v.SkuKey)
                .Select(v => new VariantInfo(v.Id,v.Revision,v.Size,v.Color,v.Sku,v.Archived)).ToArray()))
            .SingleOrDefaultAsync(ct);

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
