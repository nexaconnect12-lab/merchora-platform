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
        var lot=stock.Purchases.SingleOrDefault(p=>string.Equals(p.Reference,input.Reference,StringComparison.OrdinalIgnoreCase));
        switch(input.Action)
        {
            case "increase" or "decrease" when member.CanApproveProducts:
                if(stock.Pin==null || Verification(await ReadAvailability(actor,tenant,store,draft,ct))!=stock.Pin)
                    return SourceResult.Conflict;
                var quantity=stock.Quantity+(input.Action=="increase"?input.Units:-input.Units);
                if(quantity is <0 or >1000000 || (input.Action=="decrease" &&
                    quantity<(await Allocated(tenant,store,ct,null)).GetValueOrDefault((draft,row.Id))))
                    return SourceResult.Conflict;
                next=next with {Quantity=quantity};
                break;
            case "threshold":
                next=next with {ReorderAt=input.Units};
                break;
            case "order" when lot==null:
                var source=await ReadAvailability(actor,tenant,store,draft,ct);
                if(source==null || Verification(source)!=input.Pin)return SourceResult.Conflict;
                next=next with {Purchases=[..stock.Purchases,new(input.Reference,source.Shop.Id,source.Shop.Name,input.Units)]};
                break;
            case "receive" when lot!=null && lot.Outstanding>=input.Units && member.CanApproveProducts:
                if(stock.Pin==null || stock.Pin.ShopId!=lot.Supplier || stock.Quantity>1000000-input.Units ||
                    Verification(await ReadAvailability(actor,tenant,store,draft,ct))!=stock.Pin ||
                    lot.Receipts.Any(x=>string.Equals(x.Reference,input.Delivery,StringComparison.OrdinalIgnoreCase)))
                    return SourceResult.Conflict;
                var received=lot with {Received=lot.Received+input.Units,
                    Receipts=[..lot.Receipts,new(input.Delivery,input.Units)]};
                next=next with {Quantity=stock.Quantity+input.Units,
                    Purchases=stock.Purchases.Select(p=>p==lot?received:p).ToArray()};
                break;
            case "cancel" when lot is {Outstanding:>0}:
                next=next with {Purchases=stock.Purchases.Select(p=>p==lot?p with {Closed=true}:p).ToArray()};
                break;
            default:return SourceResult.Conflict;
        }
        row.Stock=next with {Movements=[..stock.Movements,new(next.Revision,InventoryNow(),member.UserProfileId,
            row.Sku,null,input.Action,input.Units,stock.Quantity,next.Quantity,0,Note:input.Action=="receive"?input.Reference+" / "+input.Delivery:input.Reference)]};
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return SourceResult.Saved;
    }
}
