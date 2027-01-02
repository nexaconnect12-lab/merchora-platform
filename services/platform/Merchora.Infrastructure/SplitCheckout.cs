using System.Security.Cryptography;
using System.Text.Json;
using Merchora.Application;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed partial class Studio
{
    private sealed record SplitInput(string? Group,PreviewRequest Request);

    private static SplitInput ReadInput(string json)
    {
        using var doc=JsonDocument.Parse(json);
        return doc.RootElement.TryGetProperty("Group",out _)
            ?doc.RootElement.Deserialize<SplitInput>()!
            :new(null,doc.RootElement.Deserialize<PreviewRequest>()!);
    }

    private static byte[] Digest(object value)=>SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value));

    public async Task<SourceResult> Checkout(IdentityKey buyer,Guid id,
        (CustomerStore Shop,PreviewRequest Request)[] parts,CancellationToken ct)
    {
        if(id==Guid.Empty || parts.Length is <2 or >5 ||
            parts.Select(p=>(p.Shop.Tenant,p.Shop.Store)).Distinct().Count()!=parts.Length ||
            parts.Any(p=>!p.Request.Valid() || p.Request.Id!=id || p.Request.Address!=parts[0].Request.Address ||
                p.Request.Lines.Any(l=>l.Currency!="THB")))return SourceResult.Missing;
        var sorted=parts.OrderBy(p=>p.Shop.Tenant).ThenBy(p=>p.Shop.Store).ToArray();
        var group=parts.Length+"-"+Convert.ToHexString(Digest(new {domain="split-v1",buyer,id,
            orders=sorted.Select(p=>new {p.Shop.Tenant,p.Shop.Store,p.Request})}));
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var pending=new List<PreviewOrder>();
        try
        {
            foreach(var (shop,input) in sorted)
            {
                var child=ChildId(id,shop,buyer);
                var result=await StageRequest(shop.Sponsor,shop.Tenant,shop.Store,input with {Id=child},
                    shop.Owner(buyer),group,ct);
                if(result!=SourceResult.Saved)return result;
                var entry=db.ChangeTracker.Entries<PreviewOrder>().Single(e=>e.Entity.TenantId==shop.Tenant &&
                    e.Entity.StoreId==shop.Store && e.Entity.Id==child);
                if(entry.State==EntityState.Added)pending.Add(entry.Entity);
            }
            // Never recreate a missing sibling from an incomplete prior group.
            if(pending.Count!=0 && (pending.Count!=parts.Length ||
                pending.Any(o=>o.Read().HoldUntil<=InventoryNow())))return SourceResult.Conflict;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return SourceResult.Saved;
        }
        finally
        {
            // Discard staged rows and expiry edits after any early return or rollback.
            foreach(var entry in db.ChangeTracker.Entries<PreviewOrder>().ToArray())entry.State=EntityState.Detached;
        }
    }

    public async Task<PreviewReceipt[]?> RecoverCheckout(IdentityKey buyer,Guid id,CustomerStore[] shops,CancellationToken ct)
    {
        if(id==Guid.Empty || shops.Length is <2 or >5)return null;
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
        var receipts=new List<PreviewReceipt>();
        string? group=null;
        var now=InventoryNow();
        foreach(var shop in shops)
        {
            if(!await Editors(shop.Sponsor,shop.Tenant,shop.Store).AnyAsync(ct))return null;
            var child=ChildId(id,shop,buyer);
            var owner=shop.Owner(buyer);
            var row=await Orders(shop.Tenant,shop.Store).AsNoTracking()
                .SingleOrDefaultAsync(o=>o.Id==child && o.Creator==owner,ct);
            if(row==null || ReadInput(row.RequestJson).Group is not {} binding ||
                !binding.StartsWith(shops.Length+"-",StringComparison.Ordinal) || (group!=null && binding!=group))return null;
            group=binding;
            receipts.Add(Effective(row.Read(),now));
        }
        await tx.CommitAsync(ct);
        return receipts.ToArray();
    }

    public static Guid ChildId(Guid id,CustomerStore shop,IdentityKey buyer)=>
        new(Digest(new {domain="split-child-v1",id,shop.Tenant,shop.Store,buyer}).AsSpan(0,16));
}
