using Merchora.Application;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed partial class Studio
{
    private static bool IsReceived(PreviewReceipt order)=>order.ReservedCheckout &&
        order.ReturnState is "Received" or "Refunded";

    private static ReturnLot Lot(InventoryItem stock,Guid order,int quantity,int variantRevision,bool approve)
    {
        var events=stock.Movements.Where(m=>m.Order==order).ToArray();
        var inspected=events.Where(m=>m.Action=="inspect").ToArray();
        // A physical count may already include the return. Never infer an increment from a legacy shipment.
        var sameCount=stock.VariantRevision==variantRevision && events.Any(m=>m.Action=="dispatch" &&
            m.Revision>(stock.CountRevision??stock.Revision) && m.Units==quantity);
        return new(order,quantity,quantity-inspected.Sum(m=>m.Units),
            inspected.Where(m=>m.Grade!="damaged").Sum(m=>m.Units)-
            events.Where(m=>m.Action is "restock" or "reconcile").Sum(m=>m.Units),
            events.Sum(m=>m.DamageDelta),sameCount,approve);
    }

    public async Task<SourceResult> InspectReturn(IdentityKey actor,Guid tenant,Guid store,Guid draft,ReturnAction input,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var revision=await LockSourcing(actor,tenant,store,draft,ct);
        if(revision==null)return SourceResult.Missing;
        var member=await Editors(actor,tenant,store).SingleAsync(ct);
        if(input.Action!="inspect" && !member.CanApproveProducts)return SourceResult.Missing;
        var row=await Options(tenant,store,draft).AsTracking().SingleOrDefaultAsync(v=>v.Id==input.Id,ct);
        var order=await Orders(tenant,store).AsNoTracking().SingleOrDefaultAsync(o=>o.Id==input.Order,ct);
        if(row==null || order==null || !IsSplit(order))return SourceResult.Missing;
        var receipt=order.Read();
        var line=receipt.Lines.SingleOrDefault(l=>l.Input.Draft==draft && l.Input.Variant==input.Id);
        if(line==null)return SourceResult.Missing;
        if(!input.Valid() || !IsReceived(receipt) || revision!=input.DraftRevision ||
            row.Revision!=input.VariantRevision || row.Stock is not {} stock || stock.Revision!=input.ExpectedRevision)
            return SourceResult.Conflict;

        var lot=Lot(stock,order.Id,line.Input.Quantity,row.Revision,member.CanApproveProducts);
        var add=0;
        var damage=0;
        switch(input.Action)
        {
            case "inspect" when input.Units<=lot.Uninspected:
                if(input.Grade=="damaged")damage=input.Units;
                break;
            case "write-off" when input.Units<=lot.Damaged:
                damage=-input.Units;
                break;
            case "reconcile" when !lot.SameCount && input.Units<=lot.Pending:
                break;
            case "restock" when lot.SameCount && input.Units<=lot.Pending && !row.Archived &&
                stock.Dispatched>=input.Units && stock.Pin!=null:
                if(Verification(await ReadAvailability(actor,tenant,store,draft,ct))!=stock.Pin)
                    return SourceResult.Conflict;
                add=input.Units;
                break;
            default:return SourceResult.Conflict;
        }

        row.Stock=stock with {
            Revision=stock.Revision+1,CountRevision=stock.CountRevision??stock.Revision,
            Quantity=stock.Quantity+add,Dispatched=stock.Dispatched-add,
            Movements=[..stock.Movements,new(stock.Revision+1,InventoryNow(),member.UserProfileId,row.Sku,
                order.Id,input.Action,input.Units,stock.Quantity,stock.Quantity+add,damage,input.Grade,input.Note.Trim())]
        };
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return SourceResult.Saved;
    }
}
