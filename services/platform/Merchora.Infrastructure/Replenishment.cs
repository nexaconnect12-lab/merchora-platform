using Merchora.Application;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed partial class Studio
{
    public async Task<SourceResult> Supply(IdentityKey actor,Guid tenant,Guid store,Guid draft,SupplyCommand input,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var revision=await LockSourcing(actor,tenant,store,draft,ct);
        if(revision==null)return SourceResult.Missing;
        var member=await Editors(actor,tenant,store).SingleAsync(ct);
        var row=await Options(tenant,store,draft).AsTracking().SingleOrDefaultAsync(v=>v.Id==input.Id,ct);
        if(row==null)return SourceResult.Missing;
        if(!input.Valid() || row.Archived || revision!=input.DraftRevision || row.Revision!=input.VariantRevision ||
            row.Stock is not {} stock || stock.Revision!=input.ExpectedRevision || stock.VariantRevision!=row.Revision)
            return SourceResult.Conflict;

        var next=stock with {Revision=stock.Revision+1,CountRevision=stock.CountRevision??stock.Revision};
        switch(input.Action)
        {
            case "threshold":
                next=next with {ReorderAt=input.Units};
                break;
            default:return SourceResult.Conflict;
        }
        row.Stock=next with {Movements=[..stock.Movements,new(next.Revision,InventoryNow(),member.UserProfileId,
            row.Sku,null,input.Action,input.Units,stock.Quantity,next.Quantity,0)]};
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return SourceResult.Saved;
    }
}
