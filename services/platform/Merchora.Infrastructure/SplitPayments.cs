using System.Text.Json;
using Merchora.Application;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed partial class Studio
{
    internal static bool IsSplit(PreviewOrder row)=>ReadInput(row.RequestJson).Group!=null;

    private static void RecordPayment(PreviewOrder row,PreviewReceipt order,SellerPayment payment,string status,DateTimeOffset now)
    {
        row.Revision++;
        row.ReceiptJson=JsonSerializer.Serialize(order with {Payment=payment,Revision=row.Revision,
            Status=status,HoldUntil=null,History=[..order.History,new(payment.Entries[^1].Action switch {"refund"=>"Refund issued","settle"=>"Settled",_=>status},now)]});
    }

    public async Task<SourceResult> ChargeSplit(IdentityKey buyer,Guid id,CustomerStore[] shops,SplitCharge charge,CancellationToken ct)
    {
        if(id==Guid.Empty || shops.Length is <2 or >5 || !IsolatedPayments.Valid(charge))return SourceResult.Missing;
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var active=new List<(CustomerStore Shop,PreviewOrder Row,PreviewReceipt Order,ChargePart Part)>();
        string? group=null;
        foreach(var shop in shops.OrderBy(s=>s.Tenant).ThenBy(s=>s.Store))
        {
            if(!await LockEditor(shop.Sponsor,shop.Tenant,shop.Store,ct))return SourceResult.Missing;
            await LockSkuDirectory(shop.Tenant,shop.Store,ct);
            var child=ChildId(id,shop,buyer);
            var owner=shop.Owner(buyer);
            var row=await Orders(shop.Tenant,shop.Store).AsTracking()
                .SingleOrDefaultAsync(o=>o.Id==child && o.Creator==owner,ct);
            if(row==null || ReadInput(row.RequestJson).Group is not {} binding ||
                !binding.StartsWith(shops.Length+"-",StringComparison.Ordinal) ||
                (group!=null && group!=binding))return SourceResult.Missing;
            group=binding;
            var order=Effective(row.Read(),InventoryNow());
            if(order.Status is "Cancelled" or "Declined" or "Expired")continue;
            var part=charge.Parts.SingleOrDefault(p=>p.Child==child);
            if(part==null || order.Currency!="THB" || order.Total*100!=part.Cents)return SourceResult.Conflict;
            active.Add((shop,row,order,part));
        }
        if(active.Count!=charge.Parts.Length)return SourceResult.Conflict;
        var fingerprint=Convert.ToHexString(Digest(new {group,charge}));
        if(active.Any(a=>a.Order.Payment!=null))
            return active.All(a=>a.Order.Payment is {} prior && IsolatedPayments.Matches(prior,a.Order.Total) &&
                prior.Entries[0] is {} entry &&
                entry.Operation==charge.Operation && entry.Binding==fingerprint)?SourceResult.Saved:SourceResult.Conflict;
        foreach(var (shop,_,order,part) in active)
            if(order.Status!="Accepted" || order.Revision!=part.Revision || !order.ReservedCheckout ||
                !await CheckHeldStock(shop.Sponsor,shop.Tenant,shop.Store,order,false,ct))return SourceResult.Conflict;
        var now=InventoryNow();
        if(active.Any(a=>a.Order.HoldUntil==null || a.Order.HoldUntil<=now))return SourceResult.Conflict;
        foreach(var (_,row,order,part) in active)
            RecordPayment(row,order,IsolatedPayments.Capture(charge.Operation,fingerprint,part.Cents,now),"Paid (mock)",now);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return SourceResult.Saved;
    }

    public async Task<SourceResult> AdjustSplit(IdentityKey actor,Guid tenant,Guid store,SellerAdjustment input,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(!input.Confirmed || !await LockEditor(actor,tenant,store,ct))return SourceResult.Missing;
        await LockSkuDirectory(tenant,store,ct);
        var member=await Editors(actor,tenant,store).SingleOrDefaultAsync(ct);
        if(member?.CanApproveProducts!=true)return SourceResult.Missing;
        var row=await Orders(tenant,store).AsTracking().SingleOrDefaultAsync(o=>o.Id==input.Child,ct);
        if(row==null || !IsSplit(row))return SourceResult.Missing;
        var order=row.Read();
        if(order.Payment is not {} prior || !IsolatedPayments.Matches(prior,order.Total))return SourceResult.Conflict;
        var fingerprint=Convert.ToHexString(Digest(new {tenant,store,member.UserProfileId,input}));
        if(prior.Entries.SingleOrDefault(e=>e.Operation==input.Operation) is {} original)
            return original.Binding==fingerprint?SourceResult.Saved:SourceResult.Conflict;
        if(input.Revision!=row.Revision || order.ReturnState is "Requested" or "Approved" ||
            (order.ReturnState=="Received" && (input.Action!="refund" || input.Cents!=prior.Captured-prior.Refunded)))
            return SourceResult.Conflict;
        var now=InventoryNow();
        var next=IsolatedPayments.Apply(prior,order.Status,input,fingerprint,now);
        if(next==null)return SourceResult.Conflict;
        var status=next.Refunded==next.Captured && order.Status!="Delivered"?"Refunded (mock)":order.Status;
        if(order.ReturnState=="Received")order=order with {ReturnState="Refunded"};
        RecordPayment(row,order,next,status,now);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return SourceResult.Saved;
    }
}
