using System.Globalization;
using System.Text.Json;
using Merchora.Application;
using Microsoft.EntityFrameworkCore;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Merchora.Tests")]

namespace Merchora.Infrastructure;

internal sealed class PreviewOrder
{
    public Guid TenantId {get;init;}
    public Guid StoreId {get;init;}
    public Guid Id {get;init;}
    public Guid Creator {get;init;}
    public int Revision {get;set;}
    public required string RequestJson {get;init;}
    public required string ReceiptJson {get;set;}
    public PreviewReceipt Read()=>JsonSerializer.Deserialize<PreviewReceipt>(ReceiptJson)!;
}

public sealed partial class Studio : IPreviewOrders
{
    private DateTimeOffset InventoryNow()=>(clock??TimeProvider.System).GetUtcNow();

    internal static PreviewReceipt Effective(PreviewReceipt receipt,DateTimeOffset now)=>
        receipt.HoldUntil is {} deadline && deadline<=now && receipt.Status is "Requested" or "Accepted"
            ?receipt with {Status="Expired",Revision=receipt.Revision+1,HoldUntil=null,
                History=[..receipt.History,new("Expired",deadline)]}
            :receipt;

    private IQueryable<PreviewOrder> Orders(Guid tenant,Guid store)=>
        db.Set<PreviewOrder>().Where(o=>o.TenantId==tenant && o.StoreId==store);

    public Task<OrderDesk?> Desk(IdentityKey actor,Guid tenant,Guid store,CancellationToken ct) =>
        DeskCore(actor,tenant,store,null,ct);

    internal async Task<OrderDesk?> DeskCore(IdentityKey actor,Guid tenant,Guid store,Guid? requester,CancellationToken ct)
    {
        var member=await Editors(actor,tenant,store).SingleOrDefaultAsync(ct);
        if(member==null) return null;
        var canConfirm=requester==null && member.CanApproveProducts;
        var owner=requester??member.UserProfileId;
        var rows=await Orders(tenant,store).AsNoTracking()
            .Where(o=>canConfirm || o.Creator==owner).ToArrayAsync(ct);
        var now=InventoryNow();
        return new(canConfirm,rows.Select(o=>Effective(o.Read(),now) with {Mine=o.Creator==owner,SplitPayment=IsSplit(o)})
            .OrderByDescending(r=>r.History.Last().At).ToArray());
    }

    private async Task<PreviewReceipt?> CheckRequest(IdentityKey actor,Guid tenant,Guid store,PreviewRequest request,CancellationToken ct,Guid? exclude=null,bool split=false)
    {
        var offers=new Dictionary<Guid,ShopItem>();
        foreach(var draft in request.Lines.Select(l=>l.Draft).Distinct().Order())
        {
            if(await LockSourcing(actor,tenant,store,draft,ct)==null ||
                await Offer(actor,tenant,store,draft,ct,exclude) is not {} item) return null;
            offers.Add(draft,item);
        }
        if(offers.Values.Select(o=>o.Mode).Distinct().Count()!=1) return null;
        var lines=new List<PreviewLine>();
        decimal total=0;
        foreach(var line in request.Lines)
        {
            var item=offers[line.Draft];
            var v=item.Options.SingleOrDefault(o=>o.Id==line.Variant);
            if(item.Id!=line.Product || item.Revision!=line.Revision || item.ListingRevision!=line.Listing ||
                v==null || v.Price!=(line.RegularPrice??line.Price) || v.Currency!=line.Currency || v.Available<line.Quantity ||
                !decimal.TryParse(line.Price,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var price) || price<=0)
                return null;
            // A held order keeps its reviewed price. Only new checkouts use current campaigns.
            var regular=line with {Price=v.Price,Discount=null,RegularPrice=null};
            var expected=regular;
            if(exclude!=null && line.Discount!=null)expected=regular.Discounted(line.Discount);
            else if(split && v.Campaign is {} deal && (deal.Coupon=="" || line.Discount!=null))
                expected=regular.Discounted(deal);
            if(line!=expected)return null;
            total+=price*line.Quantity;
            lines.Add(new(line,item.Title,v.Size,v.Color));
        }
        return new(request.Id,1,request.Address,offers.Values.First().Mode,"Requested",lines.ToArray(),total,
            request.Lines[0].Currency,[new("Requested",(clock??TimeProvider.System).GetUtcNow())]);
    }

    public Task<SourceResult> Request(IdentityKey actor,Guid tenant,Guid store,PreviewRequest request,CancellationToken ct) =>
        RequestCore(actor,tenant,store,request,null,ct);

    internal async Task<SourceResult> RequestCore(IdentityKey actor,Guid tenant,Guid store,PreviewRequest request,Guid? requester,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var result=await StageRequest(actor,tenant,store,request,requester,null,ct);
        if(result==SourceResult.Saved)
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        return result;
    }

    private async Task<SourceResult> StageRequest(IdentityKey actor,Guid tenant,Guid store,PreviewRequest request,
        Guid? requester,string? group,CancellationToken ct)
    {
        if(!request.Valid() || !await LockEditor(actor,tenant,store,ct)) return SourceResult.Missing;
        await LockSkuDirectory(tenant,store,ct);
        var editor=await Editors(actor,tenant,store).SingleAsync(ct);
        var orders=Orders(tenant,store);
        var json=group==null?JsonSerializer.Serialize(request):JsonSerializer.Serialize(new SplitInput(group,request));
        var previous=await orders.AsTracking().SingleOrDefaultAsync(o=>o.Id==request.Id,ct);
        if(previous!=null) return previous.Creator==(requester??editor.UserProfileId) && previous.RequestJson==json
            ? SourceResult.Saved : SourceResult.Conflict;
        if(await orders.CountAsync(ct)>=100 || await CheckRequest(actor,tenant,store,request,ct,split:group!=null) is not {} receipt)
            return SourceResult.Conflict;
        if(group!=null && receipt.Mode!="ready-stock")return SourceResult.Conflict;
        if(requester!=null && receipt.Mode=="ready-stock")
            receipt=receipt with {ReservedCheckout=true,HoldUntil=receipt.History[0].At.AddMinutes(15)};
        await RecordExpiries(tenant,store,InventoryNow(),ct);
        db.Add(new PreviewOrder{TenantId=tenant,StoreId=store,Creator=(requester??editor.UserProfileId),Id=request.Id,
            Revision=1,RequestJson=json,ReceiptJson=JsonSerializer.Serialize(receipt)});
        return SourceResult.Saved;
    }

    // The store row is already locked. Reads use the same deadline projection
    // without writing. The next successful order write records each expiry once.
    private async Task RecordExpiries(Guid tenant,Guid store,DateTimeOffset now,CancellationToken ct)
    {
        foreach(var order in await Orders(tenant,store).AsTracking().ToArrayAsync(ct))
        {
            var prior=order.Read();
            var current=Effective(prior,now);
            if(ReferenceEquals(prior,current))continue;
            order.Revision=current.Revision;
            order.ReceiptJson=JsonSerializer.Serialize(current);
        }
    }

    private async Task<Dictionary<(Guid Draft,Guid Variant),int>> Allocated(Guid tenant,Guid store,CancellationToken ct,Guid? exclude)
    {
        var all=await Orders(tenant,store).AsNoTracking().ToArrayAsync(ct);
        var now=InventoryNow();
        return AllocationTotals(all.Where(o=>o.Id!=exclude).Select(o=>Effective(o.Read(),now)));
    }

    private static Dictionary<(Guid Draft,Guid Variant),int> AllocationTotals(IEnumerable<PreviewReceipt> orders)
    {
        return orders.Where(r=>r.Mode=="ready-stock" &&
            (r.HoldUntil!=null ||
            r.Status is "Paid (mock)" or "Accepted" or "Packing" ||
             (!r.ReservedCheckout && r.Status is "Shipped" or "Delivered")))
            .SelectMany(r=>r.Lines).GroupBy(l=>(l.Input.Draft,l.Input.Variant)).ToDictionary(g=>g.Key,g=>g.Sum(l=>l.Input.Quantity));
    }

    private async Task<bool> CheckHeldStock(IdentityKey actor,Guid tenant,Guid store,PreviewReceipt receipt,
        bool dispatch,CancellationToken ct)
    {
        var allocated=await Allocated(tenant,store,ct,null);
        var changes=new List<(ProductVariant Row,InventoryItem Next)>();
        foreach(var group in receipt.Lines.GroupBy(l=>l.Input.Draft).OrderBy(g=>g.Key))
        {
            if(await LockSourcing(actor,tenant,store,group.Key,ct)==null||
                await LoadWorkspace(actor,tenant,store,group.Key,ct) is not {} view)return false;
            foreach(var line in group.Select(l=>l.Input))
            {
                var item=view.Variants.SingleOrDefault(v=>v.Id==line.Variant);
                if(item?.Stock is not {} stock||item.VerifiedQuantity<line.Quantity||
                    item.VerifiedQuantity<allocated.GetValueOrDefault((line.Draft,line.Variant)))return false;
                if(!dispatch)continue;
                if(stock.Revision==int.MaxValue)return false;
                var row=await Options(tenant,store,group.Key).AsTracking().SingleAsync(v=>v.Id==line.Variant,ct);
                if(row.Stock?.Revision!=stock.Revision)return false;
                var member=await Editors(actor,tenant,store).SingleAsync(ct);
                changes.Add((row,stock with {CountRevision=stock.CountRevision??stock.Revision,
                    Revision=stock.Revision+1,Quantity=stock.Quantity-line.Quantity,
                    Dispatched=stock.Dispatched+line.Quantity,
                    Movements=[..stock.Movements,new(stock.Revision+1,InventoryNow(),member.UserProfileId,row.Sku,
                        receipt.Id,"dispatch",line.Quantity,stock.Quantity,stock.Quantity-line.Quantity,0)]}));
            }
        }
        foreach(var (row,next) in changes)row.Stock=next;
        return true;
    }

    public Task<SourceResult> Decide(IdentityKey actor,Guid tenant,Guid store,OrderDecision decision,CancellationToken ct) =>
        DecideCore(actor,tenant,store,decision,null,ct);

    internal async Task<SourceResult> DecideCore(IdentityKey actor,Guid tenant,Guid store,OrderDecision decision,Guid? requester,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(!decision.Valid() || !await LockEditor(actor,tenant,store,ct)) return SourceResult.Missing;
        await LockSkuDirectory(tenant,store,ct);
        var member=await Editors(actor,tenant,store).SingleAsync(ct);
        var row=await Orders(tenant,store).AsTracking().SingleOrDefaultAsync(o=>o.Id==decision.Id,ct);
        if(row==null || (decision.Action is "accept" or "cancel" or "return" ? row.Creator!=(requester??member.UserProfileId) : requester!=null || !member.CanApproveProducts))
            return SourceResult.Missing;
        if(decision.Action=="return" && (requester==null || !IsSplit(row)))return SourceResult.Missing;
        if(decision.Action=="return" && row.Read().ReturnRevision==decision.Revision)return SourceResult.Saved;
        if(row.Revision!=decision.Revision) return SourceResult.Conflict;
        var receipt=Effective(row.Read(),InventoryNow());
        if(receipt.Status=="Expired")return SourceResult.Conflict;
        if(decision.Action is ("pay" or "refund") && ReadInput(row.RequestJson).Group!=null)
            return SourceResult.Conflict;
        var ready=receipt.Mode=="ready-stock";
        var quote=receipt.Quote;
        string? status=decision.Action switch
        {
            "reserve" when ready && receipt.Status=="Requested"=>"Accepted",
            "quote" when !ready && receipt.Status=="Requested"=>"Quoted",
            "accept" when receipt.Status=="Quoted"=>"Accepted",
            "cancel" when receipt.Status is "Requested" or "Quoted" or "Accepted"=>"Cancelled",
            "decline" when receipt.Status is "Requested" or "Quoted"=>"Declined",
            "pay" when receipt.Status=="Accepted"=>"Paid (mock)",
            "refund" when receipt.Status is "Paid (mock)" or "Packing"=>"Refunded (mock)",
            "pack" when receipt.Status=="Paid (mock)"=>"Packing",
            "ship" when receipt.Status=="Packing"=>"Shipped",
            "transit" when receipt.Status=="Shipped" && receipt.Payment!=null=>"In transit",
            "deliver" when receipt.Status is "Shipped" or "In transit"=>"Delivered",
            _=>null
        };
        if(decision.Action is "return" or "approve-return" or "decline-return" or "receive-return")
        {
            if(receipt.Status!="Delivered" || receipt.Payment is not {Settled:false} payment ||
                payment.Refunded>=payment.Captured || !IsolatedPayments.Matches(payment,receipt.Total))
                return SourceResult.Conflict;
            var next=(decision.Action,receipt.ReturnState) switch
            {
                ("return",null)=>"Requested",
                ("approve-return","Requested")=>"Approved",
                ("decline-return","Requested")=>"Declined",
                ("receive-return","Approved")=>"Received",
                _=>null
            };
            if(next==null)return SourceResult.Conflict;
            receipt=receipt with {ReturnState=next,ReturnRevision=receipt.ReturnRevision??decision.Revision};
            status=receipt.Status;
        }
        if(status==null) return SourceResult.Conflict;
        if(decision.Action=="quote")
        {
            quote=Pricing.Parse(decision.Amount,Pricing.Digits(receipt.Currency));
            if(quote is not >0) return SourceResult.Conflict;
        }
        if(status is "Accepted" or "Quoted")
        {
            var request=ReadInput(row.RequestJson).Request;
            if(await CheckRequest(actor,tenant,store,request,ct,row.Id)==null) return SourceResult.Conflict;
        }
        if(ready && status is ("Paid (mock)" or "Packing" or "Shipped") &&
            !await CheckHeldStock(actor,tenant,store,receipt,status=="Shipped"&&receipt.ReservedCheckout,ct))
            return SourceResult.Conflict;
        var now=InventoryNow();
        if(receipt.HoldUntil<=now)return SourceResult.Conflict;
        await RecordExpiries(tenant,store,now,ct);
        row.Revision++;
        row.ReceiptJson=JsonSerializer.Serialize(receipt with {Revision=row.Revision,Status=status,Quote=quote,
            HoldUntil=status=="Accepted"?receipt.HoldUntil:null,
            Tracking=decision.Action=="ship"?decision.Tracking:receipt.Tracking,
            History=[..receipt.History,new(receipt.ReturnState==null?status:"Return "+receipt.ReturnState,now)]});
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return SourceResult.Saved;
    }
}
