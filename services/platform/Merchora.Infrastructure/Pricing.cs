using Merchora.Application;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed partial class Studio
{
    private async Task<CostPin?> CostBasis(IdentityKey actor,Guid tenant,Guid store,Guid draft,CancellationToken ct)
    {
        var source=await ReadPurchase(actor,tenant,store,draft,ct);
        return source?.Purchase is {} cost
            ? new(source.Shop.Id,source.Shop.Revision,source.SourceRevision,cost.Revision,cost.Currency,cost.Cost) : null;
    }

    public async Task<SourceResult> RecordPrice(IdentityKey actor,Guid tenant,Guid store,Guid draft,SavePrice input,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var revision=await LockSourcing(actor,tenant,store,draft,ct);
        if(revision==null) return SourceResult.Missing;
        var row=await Options(tenant,store,draft).AsTracking().SingleOrDefaultAsync(v=>v.Id==input.Id,ct);
        if(row==null) return SourceResult.Missing;
        var cost=await CostBasis(actor,tenant,store,draft,ct);
        if(cost==null || cost!=input.Pin || row.Archived || revision!=input.DraftRevision ||
            row.Revision!=input.VariantRevision || (row.Price?.Revision??0)!=input.ExpectedRevision || !input.Valid())
            return SourceResult.Conflict;
        var result=Pricing.Calculate(cost.Currency,cost.Cost,input.Inputs)!;
        row.Price=new(input.ExpectedRevision+1,input.DraftRevision,row.Revision,cost,input.Inputs,result);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return SourceResult.Saved;
    }
}
