using Merchora.Application;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

internal sealed class SourcingAvailability
{
    public Guid TenantId { get; init; }
    public Guid StoreId { get; init; }
    public Guid DraftId { get; init; }
    public Guid ShopId { get; init; }
    public int DraftRevision { get; set; }
    public int ShopRevision { get; set; }
    public int SourceRevision { get; set; }
    public int Revision { get; set; }
    public string Mode { get; set; } = "";
    public string PurchaseStatus { get; set; } = "";
    public string Availability { get; set; } = "";
    public long? LastCheckedAt { get; set; }

    public AvailabilityInfo Describe(int draft, int shop, int link, long now) =>
        AvailabilityInfo.Evaluate(Revision,Mode,PurchaseStatus,Availability,LastCheckedAt,
            draft != DraftRevision || shop != ShopRevision || link != SourceRevision,now);
}

public sealed partial class Studio : ISourcingAvailability
{
    private long AvailabilityTime() => (clock ?? TimeProvider.System).GetUtcNow().ToUnixTimeSeconds();

    public async Task<AvailabilityView?> ReadAvailability(IdentityKey actor, Guid tenant, Guid store, Guid draft, CancellationToken ct)
    {
        var view = await (from d in Scoped(actor,tenant,store).AsNoTracking()
            where d.Id == draft
            join l in db.Set<SourceLink>() on new { d.TenantId,d.StoreId,DraftId=d.Id }
                equals new { l.TenantId,l.StoreId,l.DraftId }
            join s in db.Set<SourceShop>() on new { l.TenantId,l.StoreId,l.ShopId }
                equals new { s.TenantId,s.StoreId,ShopId=s.Id }
            join a in db.Set<SourcingAvailability>() on new { l.TenantId,l.StoreId,l.DraftId,l.ShopId }
                equals new { a.TenantId,a.StoreId,a.DraftId,a.ShopId } into configurations
            from configuration in configurations.DefaultIfEmpty()
            select new { d.Name,d.Revision,SourceRevision=l.Revision,
                Shop=new ShopInfo(s.Id,s.Revision,s.Name,s.Branch,s.Country,s.Currency), Configuration=configuration })
            .SingleOrDefaultAsync(ct);
        if (view == null) return null;
        return new(view.Name,view.Revision,view.SourceRevision,view.Shop,
            view.Configuration?.Describe(view.Revision,view.Shop.Revision,view.SourceRevision,AvailabilityTime()));
    }

    public async Task<(SourceResult Status, AvailabilityInfo? Configuration)> SaveAvailability(IdentityKey actor,
        Guid tenant, Guid store, Guid draft, SaveAvailability input, CancellationToken ct)
    {
        if (!input.Valid()) throw new ArgumentException("Invalid availability configuration.",nameof(input));
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await LockSourcing(actor,tenant,store,draft,ct) == null) return (SourceResult.Missing,null);
        var current = await ReadAvailability(actor,tenant,store,draft,ct);
        if (current == null) return (SourceResult.Missing,null);
        if (input.DraftRevision != current.DraftRevision || input.SourceRevision != current.SourceRevision ||
            input.ShopId != current.Shop.Id || input.ShopRevision != current.Shop.Revision ||
            input.ExpectedRevision != (current.Configuration?.Revision ?? 0)) return (SourceResult.Conflict,null);

        var row = await db.Set<SourcingAvailability>().AsTracking().SingleOrDefaultAsync(a =>
            a.TenantId == tenant && a.StoreId == store && a.DraftId == draft && a.ShopId == input.ShopId,ct);
        if (row == null)
        {
            row = new SourcingAvailability {TenantId=tenant,StoreId=store,DraftId=draft,ShopId=input.ShopId};
            db.Add(row);
        }
        row.Revision++;
        row.DraftRevision=input.DraftRevision;
        row.ShopRevision=input.ShopRevision;
        row.SourceRevision=input.SourceRevision;
        row.Mode=input.Mode;
        row.PurchaseStatus=input.PurchaseStatus;
        row.Availability=input.Availability;
        if (input.CheckedNow) row.LastCheckedAt=AvailabilityTime();
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return (SourceResult.Saved,row.Describe(input.DraftRevision,input.ShopRevision,input.SourceRevision,AvailabilityTime()));
    }
}
