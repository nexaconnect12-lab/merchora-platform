using Merchora.Application;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

internal sealed class ActivityRead
{
    public Guid TenantId {get;init;}
    public Guid StoreId {get;init;}
    public Guid OrderId {get;init;}
    public Guid Recipient {get;init;}
    public bool Seller {get;init;}
    public int Through {get;set;}
}

public sealed record OrderActivity(string Key,Guid OrderId,int StoreNumber,int Revision,string Status,
    DateTimeOffset Updated,string Tracking,bool Seen,int Unread,OrderEvent[]? Events);

public sealed partial class Studio
{
    // Committed receipt history is the durable event log. Reads never advance the recipient checkpoint.
    private static string ActivityKey(Guid tenant,Guid store,Guid id,Guid recipient,bool seller)=>
        Convert.ToHexString(Digest(new {domain="order-activity-v1",tenant,store,id,recipient,seller}));

    public async Task<OrderActivity[]?> Activity(CustomerStore shop,IdentityKey? buyer,int number,string? key,CancellationToken ct)
    {
        var member=await Editors(shop.Sponsor,shop.Tenant,shop.Store).SingleOrDefaultAsync(ct);
        var seller=buyer==null;
        if(member==null || seller && !member.CanApproveProducts)return null;
        var recipient=buyer==null?member.UserProfileId:shop.Owner(buyer);
        var rows=await Orders(shop.Tenant,shop.Store).AsNoTracking()
            .Where(o=>seller || o.Creator==recipient).ToArrayAsync(ct);
        var positions=await db.Set<ActivityRead>().AsNoTracking().Where(r=>r.TenantId==shop.Tenant &&
            r.StoreId==shop.Store && r.Recipient==recipient && r.Seller==seller).ToDictionaryAsync(r=>r.OrderId,ct);
        var now=InventoryNow();
        var result=new List<OrderActivity>();
        foreach(var row in rows)
        {
            var handle=ActivityKey(shop.Tenant,shop.Store,row.Id,recipient,seller);
            if(key!=null && key!=handle)continue;
            var order=Effective(row.Read(),now);
            var through=positions.GetValueOrDefault(row.Id)?.Through??0;
            var last=order.History[^1];
            var unread=Math.Max(0,order.History.Length-through);
            result.Add(new(handle,order.Id,number,order.History.Length,last.Status,last.At,order.Tracking,
                unread==0,unread,key==null?null:order.History));
        }
        return result.OrderByDescending(a=>a.Updated).ThenBy(a=>a.Key,StringComparer.Ordinal).ToArray();
    }

    public async Task<bool> Acknowledge(CustomerStore shop,IdentityKey? buyer,Guid orderId,string key,int revision,CancellationToken ct)
    {
        if(revision<=0 || orderId==Guid.Empty)return false;
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(!await LockEditor(shop.Sponsor,shop.Tenant,shop.Store,ct))return false;
        await LockSkuDirectory(shop.Tenant,shop.Store,ct);
        var member=await Editors(shop.Sponsor,shop.Tenant,shop.Store).SingleOrDefaultAsync(ct);
        var seller=buyer==null;
        if(member==null || seller && !member.CanApproveProducts)return false;
        var recipient=buyer==null?member.UserProfileId:shop.Owner(buyer);
        if(key!=ActivityKey(shop.Tenant,shop.Store,orderId,recipient,seller))return false;
        var row=await Orders(shop.Tenant,shop.Store).AsNoTracking().SingleOrDefaultAsync(o=>o.Id==orderId,ct);
        if(row==null || !seller && row.Creator!=recipient || revision>Effective(row.Read(),InventoryNow()).History.Length)
            return false;
        var reads=db.Set<ActivityRead>();
        var prior=await reads.AsTracking().SingleOrDefaultAsync(r=>r.TenantId==shop.Tenant && r.StoreId==shop.Store &&
            r.OrderId==orderId && r.Seller==seller && r.Recipient==recipient,ct);
        if(prior==null)reads.Add(new(){TenantId=shop.Tenant,StoreId=shop.Store,OrderId=orderId,
            Recipient=recipient,Seller=seller,Through=revision});
        else if(revision>prior.Through)prior.Through=revision;
        else return true;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }
}
