using System.Text.Json;
using System.Text.Json.Serialization;
using Merchora.Application;
using Merchora.Application.Rehearsal;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StageProduct(Guid Draft,string Channel,string Binding);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SyncProduct(Guid Draft,int Version);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record OrderStep(Guid Order,int Revision,int PaymentRevision,TestPaymentAction Action);
public sealed record StatementStep(Guid Order,int Revision,int PaymentRevision,int FeeBasisPoints);
public sealed record StoreHistory(CommercialReceipt[] History,ChannelDraft[] Listings,StockSnapshot[] Stocks,
    TestPayment[] Payments,Statement[] Statements);

public sealed partial class Studio
{
    internal async Task<MerchandisingView?> CommercialProduct(PlatformDbContext expected,IdentityKey actor,
        StoreScope scope,Guid draft,CancellationToken ct)
    {
        if(!ReferenceEquals(expected,db) || db.Database.CurrentTransaction==null)return null;
        await LockSkuDirectory(scope.Tenant,scope.Store,ct);
        return await LoadWorkspace(actor,scope.Tenant,scope.Store,draft,ct);
    }
    internal Task<ShopItem?> CommercialOffer(IdentityKey actor,StoreScope scope,Guid draft,CancellationToken ct)=>
        Offer(actor,scope.Tenant,scope.Store,draft,ct);
}

public sealed partial class CommercialJournal
{
    // Only the authoritative projection needed to reproduce the transition is retained.
    private sealed record Evidence(string Request,Guid Resource,ListingView? Listing=null,ShopItem? Item=null,PreviewReceipt? Order=null);
    private static string Original(CommercialEvent row)=>row.Store==null?row.Payload:Read<Evidence>(row).Request;

    private static bool Reduce(CommercialSandbox box,StoreScope key,Guid op,string kind,Evidence data)
    {
        T Input<T>()=>JsonSerializer.Deserialize<T>(data.Request)!;
        switch(kind)
        {
            case "stage.v1":
                return box.Stage(key,op,data.Resource,data.Listing!,Input<StageProduct>().Binding)!=null;
            case "sync.v1":
                return box.Synchronize(key,op,data.Item!,Input<SyncProduct>().Version)!=null;
            case "payment.v1":
                var step=Input<OrderStep>();
                var order=data.Order!;
                return box.Process(key,op,order,step.Action,step.PaymentRevision,order.Quote??order.Total,order.Currency)!=null;
            case "statement.v1":
                var statement=Input<StatementStep>();
                return box.Reconcile(key,op,data.Order!,statement.PaymentRevision,statement.FeeBasisPoints)!=null;
            default:return false;
        }
    }

    private async Task<(CommercialSandbox Box,CommercialEvent[] Events)> StoreState(StoreScope key,CancellationToken ct)
    {
        var box=new CommercialSandbox(key);
        var events=await Rows(key.Tenant).Where(e=>e.Store==key.Store).OrderBy(e=>e.Sequence).ToArrayAsync(ct);
        foreach(var e in events)
            if(!Reduce(box,key,e.Operation,e.Kind,Read<Evidence>(e)))throw new InvalidOperationException("Inconsistent store history.");
        return (box,events);
    }

    public async Task<StoreHistory?> History(IdentityKey actor,StoreScope key,CancellationToken ct=default)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(await Authorize(actor,key.Tenant,key.Store,ct)==null)return null;
        var (box,events)=await StoreState(key,ct);
        var evidence=events.Select(Read<Evidence>).ToArray();
        var channels=evidence.Where(e=>e.Listing!=null).Select(e=>(e.Resource,e.Listing!.Channel)).Distinct().ToArray();
        return new(events.Select(Receipt).ToArray(),
            channels.Select(k=>box.Draft(key,k.Channel,k.Resource)!).ToArray(),
            channels.Select(k=>box.Stock(key,k.Channel,k.Resource)).OfType<StockSnapshot>().ToArray(),
            evidence.Where(e=>e.Order!=null).Select(e=>e.Resource).Distinct().Select(id=>box.Payment(key,id)!).ToArray(),
            evidence.Where(e=>e.Order!=null).Select(e=>e.Order!.Currency).Distinct().Select(c=>box.Report(key,c)!).ToArray());
    }

    public Task<CommercialReceipt?> Stage(IdentityKey actor,StoreScope key,Guid op,StageProduct input,CancellationToken ct=default)=>
        Product(actor,key,op,"stage.v1",input.Draft,input,ct);
    public Task<CommercialReceipt?> Sync(IdentityKey actor,StoreScope key,Guid op,SyncProduct input,CancellationToken ct=default)=>
        Product(actor,key,op,"sync.v1",input.Draft,input,ct);

    private Task<CommercialReceipt?> Product(IdentityKey actor,StoreScope key,Guid op,string kind,Guid draft,object input,CancellationToken ct)=>
        Append(actor,key.Tenant,key.Store,op,kind,input,async (row,book)=>{
            if(studio==null || book.Access(key.Tenant)?.Plan?.Marketplace!=true)return null;
            var view=await studio.CommercialProduct(db,actor,key,draft,ct);
            if(view?.Conversion.Product is not {Archived:false} product || view.Listings is not {CanApprove:true} panel)return null;
            var (box,_)=await StoreState(key,ct);
            Evidence data;
            if(input is StageProduct stage)
            {
                var listing=panel.Channels.SingleOrDefault(l=>l.Channel==stage.Channel);
                if(listing==null)return null;
                data=new(row.Payload,product.Id,Listing:listing);
            }
            else
            {
                foreach(var channel in panel.Channels)
                    if(box.Draft(key,channel.Channel,product.Id) is {} staged &&
                        (channel.Stale || channel.Blocker!=null || channel.Status!="Approved privately" ||
                        staged.Revision!=channel.Revision))return null;
                var item=await studio.CommercialOffer(actor,key,draft,ct);
                if(item==null || item.Id!=product.Id)return null;
                data=new(row.Payload,product.Id,Item:item);
            }
            return Reduce(box,key,op,kind,data)?JsonSerializer.Serialize(data):null;
        },ct);

    public Task<CommercialReceipt?> Payment(IdentityKey actor,StoreScope key,Guid op,OrderStep input,CancellationToken ct=default)=>
        Order(actor,key,op,"payment.v1",input.Order,input.Revision,input,ct);
    public Task<CommercialReceipt?> Statement(IdentityKey actor,StoreScope key,Guid op,StatementStep input,CancellationToken ct=default)=>
        Order(actor,key,op,"statement.v1",input.Order,input.Revision,input,ct);

    private Task<CommercialReceipt?> Order(IdentityKey actor,StoreScope key,Guid op,string kind,Guid id,int revision,object input,CancellationToken ct)=>
        Append(actor,key.Tenant,key.Store,op,kind,input,async (row,_)=>{
            if(db.Database.IsNpgsql())
                await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Stores\" WHERE \"TenantId\"={key.Tenant} AND \"Id\"={key.Store} FOR NO KEY UPDATE",ct);
            var source=await db.Set<PreviewOrder>().AsNoTracking().SingleOrDefaultAsync(o=>
                o.TenantId==key.Tenant && o.StoreId==key.Store && o.Id==id && o.Revision==revision,ct);
            if(source==null || Studio.IsSplit(source))return null;
            var receipt=Studio.Effective(source.Read(),clock.GetUtcNow()) with {Lines=[],History=[],Tracking="",Address=""};
            if(receipt.Status=="Expired")return null;
            var data=new Evidence(row.Payload,id,Order:receipt);
            var (box,events)=await StoreState(key,ct);
            return Reduce(box,key,op,kind,data)?JsonSerializer.Serialize(data):null;
        },ct);
}
