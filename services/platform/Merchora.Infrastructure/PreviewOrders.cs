using System.Globalization;
using System.Text.Json;
using Merchora.Application;
using Microsoft.EntityFrameworkCore;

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
    private IQueryable<PreviewOrder> Orders(Guid tenant,Guid store)=>
        db.Set<PreviewOrder>().Where(o=>o.TenantId==tenant && o.StoreId==store);

    public async Task<OrderDesk?> Desk(IdentityKey actor,Guid tenant,Guid store,CancellationToken ct)
    {
        var member=await Editors(actor,tenant,store).SingleOrDefaultAsync(ct);
        if(member==null) return null;
        var rows=await Orders(tenant,store).AsNoTracking()
            .Where(o=>member.CanApproveProducts || o.Creator==member.UserProfileId).ToArrayAsync(ct);
        return new(member.CanApproveProducts,rows.Select(o=>o.Read() with {Mine=o.Creator==member.UserProfileId})
            .OrderByDescending(r=>r.History.Last().At).ToArray());
    }

    private async Task<PreviewReceipt?> CheckRequest(IdentityKey actor,Guid tenant,Guid store,PreviewRequest request,CancellationToken ct)
    {
        var offers=new Dictionary<Guid,ShopItem>();
        foreach(var draft in request.Lines.Select(l=>l.Draft).Distinct().Order())
        {
            if(await LockSourcing(actor,tenant,store,draft,ct)==null ||
                await Offer(actor,tenant,store,draft,ct) is not {} item) return null;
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
                v==null || v.Price!=line.Price || v.Currency!=line.Currency || v.Available<line.Quantity ||
                !decimal.TryParse(v.Price,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var price) || price<=0)
                return null;
            total+=price*line.Quantity;
            lines.Add(new(line,item.Title,v.Size,v.Color));
        }
        return new(request.Id,1,request.Address,offers.Values.First().Mode,"Requested",lines.ToArray(),total,
            request.Lines[0].Currency,[new("Requested",(clock??TimeProvider.System).GetUtcNow())]);
    }

    public async Task<SourceResult> Request(IdentityKey actor,Guid tenant,Guid store,PreviewRequest request,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(!request.Valid() || !await LockEditor(actor,tenant,store,ct)) return SourceResult.Missing;
        await LockSkuDirectory(tenant,store,ct);
        var editor=await Editors(actor,tenant,store).SingleAsync(ct);
        var orders=Orders(tenant,store);
        var json=JsonSerializer.Serialize(request);
        var previous=await orders.SingleOrDefaultAsync(o=>o.Id==request.Id,ct);
        if(previous!=null) return previous.Creator==editor.UserProfileId && previous.RequestJson==json
            ? SourceResult.Saved : SourceResult.Conflict;
        if(await orders.CountAsync(ct)>=100 || await CheckRequest(actor,tenant,store,request,ct) is not {} receipt)
            return SourceResult.Conflict;
        db.Add(new PreviewOrder{TenantId=tenant,StoreId=store,Creator=editor.UserProfileId,Id=request.Id,
            Revision=1,RequestJson=json,ReceiptJson=JsonSerializer.Serialize(receipt)});
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return SourceResult.Saved;
    }
}
