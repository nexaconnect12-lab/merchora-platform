using System.Text.Json;
using Merchora.Application;
using Merchora.Application.Rehearsal;
using Merchora.Domain;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed record PlanPurchase(int Revision,TestPlan Plan,bool Paid);
public sealed record CreditHold(Guid Invoice,int Units);
public sealed record CreditCompletion(Guid Request,AiUsage Usage);
public sealed record CommercialReceipt(Guid Operation,int Sequence,string Kind,DateTimeOffset At);
public sealed record BillingView(int Revision,bool Cancelled,TestPlan? Plan,int Available,TestInvoice[] Invoices,CreditEntry[] Usage);

public sealed partial class CommercialJournal(PlatformDbContext db,TimeProvider clock,Studio? studio=null)
{
    private sealed class ReplayClock:TimeProvider
    {
        public DateTimeOffset At {get;set;}
        public override DateTimeOffset GetUtcNow()=>At;
    }

    private async Task<Guid?> Authorize(IdentityKey actor,Guid tenant,Guid? store,CancellationToken ct)
    {
        var id=await db.UserProfiles.Where(p=>p.Issuer==actor.Issuer && p.Subject==actor.Subject)
            .Select(p=>(Guid?)p.Id).SingleOrDefaultAsync(ct);
        if(id==null)return null;
        if(db.Database.IsNpgsql())
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"TenantMembers\" WHERE \"TenantId\"={tenant} AND \"UserProfileId\"={id} FOR SHARE",ct);
            if(store.HasValue)
                await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"StoreMembers\" WHERE \"TenantId\"={tenant} AND \"StoreId\"={store} AND \"UserProfileId\"={id} FOR SHARE",ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Tenants\" WHERE \"Id\"={tenant} FOR NO KEY UPDATE",ct);
        }
        if(!await db.TenantMembers.AnyAsync(m=>m.TenantId==tenant && m.UserProfileId==id && m.Role==TenantRole.Owner,ct))return null;
        if(store.HasValue && !await StoreAuthorization.ScopedMembers(db,actor,tenant,store.Value)
            .AnyAsync(m=>m.CanApproveProducts && m.CanEditProducts,ct))return null;
        return id;
    }

    private IQueryable<CommercialEvent> Rows(Guid tenant)=>db.Set<CommercialEvent>().AsNoTracking().Where(e=>e.Tenant==tenant);
    private static CommercialReceipt Receipt(CommercialEvent row)=>new(row.Operation,row.Sequence,row.Kind,row.At);
    private static T Read<T>(CommercialEvent e)=>JsonSerializer.Deserialize<T>(e.Payload)!;
    private static bool Apply(BillingSandbox book,CommercialEvent row)
    {
        var t=row.Tenant;
        var op=row.Operation;
        switch(row.Kind)
        {
            case "plan.v1":
                var purchase=Read<PlanPurchase>(row);
                return book.Bill(t,op,purchase.Revision,purchase.Plan,purchase.Paid)!=null;
            case "cancel.v1":return book.CancelRenewal(t,op,Read<int>(row));
            case "hold.v1":
                var hold=Read<CreditHold>(row);
                return book.Hold(t,hold.Invoice,op,hold.Units)!=null;
            case "usage.v1":
                var finish=Read<CreditCompletion>(row);
                return book.Usage(t).Any(c=>c.Request==finish.Request && c.Status=="Held") &&
                    book.Finish(t,finish.Request,finish.Usage)!=null;
            default:return false;
        }
    }

    private async Task<BillingSandbox> Load(Guid tenant,DateTimeOffset now,CancellationToken ct)
    {
        var time=new ReplayClock();
        var book=new BillingSandbox(tenant,time);
        await foreach(var row in Rows(tenant).Where(e=>e.Store==null).OrderBy(e=>e.Sequence).AsAsyncEnumerable().WithCancellation(ct))
        {
            time.At=row.At;
            if(!Apply(book,row))throw new InvalidOperationException("Commercial history is inconsistent.");
        }
        time.At=now;
        return book;
    }

    public async Task<BillingView?> Billing(IdentityKey actor,Guid tenant,CancellationToken ct=default)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(await Authorize(actor,tenant,null,ct)==null)return null;
        var book=await Load(tenant,clock.GetUtcNow(),ct);
        var access=book.Access(tenant)!.Value;
        return new(access.Revision,access.Cancelled,access.Plan,book.Available(tenant),book.Invoices(tenant),book.Usage(tenant));
    }

    public Task<CommercialReceipt?> Bill(IdentityKey actor,Guid tenant,Guid op,PlanPurchase input,CancellationToken ct=default)=>
        Append(actor,tenant,null,op,"plan.v1",input,null,ct);
    public Task<CommercialReceipt?> Cancel(IdentityKey actor,Guid tenant,Guid op,int revision,CancellationToken ct=default)=>
        Append(actor,tenant,null,op,"cancel.v1",revision,null,ct);
    public Task<CommercialReceipt?> Hold(IdentityKey actor,Guid tenant,Guid op,CreditHold input,CancellationToken ct=default)=>
        Append(actor,tenant,null,op,"hold.v1",input,null,ct);
    public Task<CommercialReceipt?> Finish(IdentityKey actor,Guid tenant,Guid op,CreditCompletion input,CancellationToken ct=default)=>
        Append(actor,tenant,null,op,"usage.v1",input,null,ct);

    private async Task<CommercialReceipt?> Append(IdentityKey actor,Guid tenant,Guid? store,Guid op,string kind,object input,
        Func<CommercialEvent,BillingSandbox,Task<string?>>? prepare,CancellationToken ct)
    {
        if(op==Guid.Empty || input==null)return null;
        var payload=JsonSerializer.Serialize(input);
        if(payload.Length>65536)return null;
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if(await Authorize(actor,tenant,store,ct) is not {} owner)return null;
        var rows=Rows(tenant);
        var prior=await rows.SingleOrDefaultAsync(e=>e.Operation==op,ct);
        if(prior!=null)return prior.Actor==owner && prior.Store==store && prior.Kind==kind && Original(prior)==payload?Receipt(prior):null;
        var next=(await rows.MaxAsync(e=>(int?)e.Sequence,ct)??0)+1;
        var at=clock.GetUtcNow();
        var row=new CommercialEvent{Tenant=tenant,Store=store,Actor=owner,Operation=op,Sequence=next,
            At=at.AddTicks(-(at.Ticks%10)),Kind=kind,Payload=payload};
        var book=await Load(tenant,row.At,ct);
        if(prepare==null)
        {
            if(!Apply(book,row))return null;
        }
        else
        {
            var snapshot=await prepare(row,book);
            if(snapshot==null || snapshot.Length>65536)return null;
            row.Payload=snapshot;
        }
        db.Add(row);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Receipt(row);
    }
}
