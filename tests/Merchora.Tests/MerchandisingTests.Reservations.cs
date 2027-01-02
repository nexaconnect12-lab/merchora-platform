using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Merchora.Application;
using Merchora.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using System.Net;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Tests;

public sealed partial class MerchandisingTests
{
    private sealed class InventoryClock:TimeProvider
    {
        public DateTimeOffset Now=DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow()=>Now;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CheckoutReservesImmediatelyAndReplayCannotExtendExpiry(bool accept)
    {
        await using var f=new Fixture();
        var a=await PrepareRequest(f);
        var b=a with {Id=Guid.NewGuid()};
        var clock=new InventoryClock();
        using var scope=f.Factory.Services.CreateScope();
        var sp=scope.ServiceProvider;
        var studio=ActivatorUtilities.CreateInstance<Studio>(sp,clock);
        var store=new CustomerStore(ApiFactory.Tenant,ApiFactory.Store,new("test-issuer","member"));
        IdentityKey alice=new("buyers","a"),bob=new("buyers","b");
        async Task<int?> Free()=>(await studio.PreviewShop(store.Sponsor,store.Tenant,store.Store,new(1),default))!
            .Items.Single().Options.Single().Available;
        async Task<PreviewReceipt> Read()=>Assert.Single((await store.History(studio,alice,default))!.Orders);
        Assert.Equal(SourceResult.Saved,await store.Submit(studio,alice,a,default));
        var deadline=clock.Now.AddMinutes(15);
        Assert.Equal(deadline,(await Read()).HoldUntil);
        Assert.Equal(1,await Free());
        Assert.Equal(SourceResult.Conflict,await store.Submit(studio,bob,b,default));
        clock.Now=deadline.AddSeconds(-1);
        Assert.Equal(SourceResult.Saved,await store.Submit(studio,alice,a,default));
        if(accept)Assert.Equal(SourceResult.Saved,await studio.Decide(store.Sponsor,store.Tenant,store.Store,
            new(a.Id,1,"reserve",true),default));
        Assert.Equal(deadline,(await Read()).HoldUntil);
        Assert.Equal(1,await Free());
        clock.Now=deadline;
        Assert.Equal("Expired",(await Read()).Status);
        Assert.Equal(3,await Free());
        Assert.Equal(SourceResult.Conflict,await studio.Decide(store.Sponsor,store.Tenant,store.Store,
            new(a.Id,accept?2:1,accept?"pay":"reserve",true),default));
        Assert.Equal(SourceResult.Saved,await store.Submit(studio,bob,b,default));
        Assert.Equal(1,await Free());
        Assert.Equal(SourceResult.Saved,await store.Submit(studio,alice,a,default));
        Assert.Equal("Expired",(await Read()).Status);
        var persisted=await sp.GetRequiredService<PlatformDbContext>().Set<PreviewOrder>().AsNoTracking()
            .SingleAsync(o=>o.Id==a.Id);
        Assert.Equal(accept?3:2,persisted.Revision);
        Assert.Equal(deadline,Assert.Single(persisted.Read().History,h=>h.Status=="Expired").At);
    }

    [Theory]
    [InlineData("cancel","Cancelled")]
    [InlineData("decline","Declined")]
    [InlineData("refund","Refunded (mock)")]
    public async Task TerminalReleaseSurvivesCheckoutReplay(string action,string expected)
    {
        await using var f=new Fixture();
        var request=await PrepareRequest(f);
        var clock=new InventoryClock();
        using var scope=f.Factory.Services.CreateScope();
        var studio=ActivatorUtilities.CreateInstance<Studio>(scope.ServiceProvider,clock);
        var store=new CustomerStore(ApiFactory.Tenant,ApiFactory.Store,new("test-issuer","member"));
        IdentityKey buyer=new("buyers","one");
        Task<SourceResult> Seller(int revision,string step)=>studio.Decide(store.Sponsor,store.Tenant,
            store.Store,new(request.Id,revision,step,true),default);
        async Task<PreviewReceipt> Read()=>Assert.Single((await store.History(studio,buyer,default))!.Orders);
        Assert.Equal(SourceResult.Saved,await store.Submit(studio,buyer,request,default));
        Assert.Equal(2,(await f.View()).Variants.Single().Allocated);
        if(action=="refund")
        {
            Assert.Equal(SourceResult.Saved,await Seller(1,"reserve"));
            Assert.Equal(SourceResult.Saved,await Seller(2,"pay"));
            clock.Now=clock.Now.AddMinutes(16);
            Assert.Null((await Read()).HoldUntil);
            Assert.Equal(SourceResult.Saved,await Seller(3,"pack"));
            Assert.Equal(2,(await f.View()).Variants.Single().Allocated);
        }
        var result=action=="cancel"
            ?await store.Change(studio,buyer,new(request.Id,1,action,true),default)
            :await Seller(action=="refund"?4:1,action);
        Assert.Equal(SourceResult.Saved,result);
        Assert.Equal(SourceResult.Conflict,await Seller(1,"reserve"));
        Assert.Equal(SourceResult.Saved,await store.Submit(studio,buyer,request,default));
        var receipt=await Read();
        Assert.Equal(expected,receipt.Status);
        Assert.Null(receipt.HoldUntil);
        Assert.Single(receipt.History,h=>h.Status==expected);
        var item=(await f.View()).Variants.Single();
        Assert.Equal(0,item.Allocated);
        Assert.Equal(3,item.Available);
        Assert.Equal(0,item.Stock!.Dispatched);
    }

    [Fact]
    public async Task ShortageStopsDispatchAndRecountCannotDoubleChargeShipment()
    {
        await using var f=new Fixture();
        var request=await PrepareRequest(f);
        using var services=f.Factory.Services.CreateScope();
        var studio=Assert.IsType<Studio>(services.ServiceProvider.GetRequiredService<IPreviewOrders>());
        var store=new CustomerStore(ApiFactory.Tenant,ApiFactory.Store,new("test-issuer","member"));
        Assert.Equal(SourceResult.Saved,await store.Submit(studio,new("buyer","one"),request,default));
        Task<HttpStatusCode> Step(int revision,string action)=>f.Post(f.Root+"/catalog/rehearsals/decision",
            new OrderDecision(request.Id,revision,action,true,Tracking:action=="ship"?"TEST-002":""));
        var pin=(await f.View()).Verification;
        Task<HttpStatusCode> Count(int rev,int quantity)=>f.Post(f.Path+"/stock",
            new CountStock(f.Variant.Id,1,1,rev,quantity,true,pin));
        Assert.Equal(HttpStatusCode.OK,await Step(1,"reserve"));
        Assert.Equal(1,(await f.View()).Variants.Single().Available);
        Assert.Equal(HttpStatusCode.OK,await Count(1,1));
        Assert.Equal(1,(await f.View()).Variants.Single().Shortage);
        Assert.Equal(HttpStatusCode.Conflict,await Step(2,"pay"));
        Assert.Equal(HttpStatusCode.OK,await Count(2,3));
        Assert.Equal(HttpStatusCode.OK,await Step(2,"pay"));
        Assert.Equal(HttpStatusCode.OK,await Step(3,"pack"));
        Assert.Equal(HttpStatusCode.OK,await Count(3,0));
        Assert.Equal(HttpStatusCode.Conflict,await Step(4,"ship"));
        Assert.Equal(HttpStatusCode.OK,await Count(4,3));
        Assert.Equal(HttpStatusCode.OK,await Step(4,"ship"));
        Assert.Equal(HttpStatusCode.Conflict,await Step(4,"ship"));
        Assert.Equal(HttpStatusCode.OK,await Step(5,"deliver"));
        var item=(await f.View()).Variants.Single();
        Assert.Equal(1,item.VerifiedQuantity);
        Assert.Equal(0,item.Allocated);
        Assert.Equal(1,item.Available);
        Assert.Equal(2,item.Stock!.Dispatched);
        Assert.Equal(6,item.Stock.Revision);
        Assert.Equal(HttpStatusCode.Conflict,await Count(5,3));
        Assert.Equal(HttpStatusCode.OK,await Count(6,4));
        var counted=(await f.View()).Variants.Single();
        Assert.Equal(4,counted.VerifiedQuantity);
        Assert.Equal(4,counted.Available);
        Assert.Equal(0,counted.Stock!.Dispatched);
    }

    internal static async Task VerifyReservationRace(Live.LiveStack stack)
    {
        using var key=RSA.Create(2048);
        await using var f=Shopping(key,stack:stack);
        await PrepareRequest(f);
        using var alice=Shopper(f,key,"alice");
        using var bob=Shopper(f,key,"bob");
        const string route="/api/customer/orders";
        async Task<JsonElement> Option(HttpClient user)=>
            (await user.GetFromJsonAsync<JsonElement>(CatalogRoute)).GetProperty("products")[0].GetProperty("options")[0];
        async Task<object> Buy(HttpClient user,Guid id)
        {
            var option=await Option(user);
            Assert.Equal(3,option.GetProperty("stock").GetInt32());
            return new {id,address="Demo home",confirmed=true,lines=new[]{new {
                id=option.GetProperty("id").GetString(),cents=option.GetProperty("cents").GetInt64(),quantity=2}}};
        }
        var buyers=new[]{alice,bob};
        var ids=new[]{Guid.NewGuid(),Guid.NewGuid()};
        var commands=new[]{await Buy(alice,ids[0]),await Buy(bob,ids[1])};
        var race=await Task.WhenAll(buyers.Select((buyer,i)=>buyer.PostAsJsonAsync(route,commands[i])));
        var winner=Array.FindIndex(race,r=>r.StatusCode==HttpStatusCode.OK);
        Assert.InRange(winner,0,1);
        Assert.Equal(HttpStatusCode.Conflict,race[1-winner].StatusCode);
        Assert.Equal(1,(await Option(bob)).GetProperty("stock").GetInt32());
        Assert.Empty((await buyers[1-winner].GetFromJsonAsync<JsonElement>(route)).GetProperty("orders").EnumerateArray());
        var path=f.Root+"/catalog/rehearsals/decision";
        var id=ids[winner];
        async Task Step(int revision,string action)=>
            Assert.Equal(HttpStatusCode.OK,await f.Post(path,new OrderDecision(id,revision,action,true)));
        await Step(1,"reserve");
        await Step(2,"pay");
        await Step(3,"pack");
        var ship=new OrderDecision(id,4,"ship",true,Tracking:"TEST-RACE");
        using(var services=f.Factory.Services.CreateScope())
        {
            var db=services.ServiceProvider.GetRequiredService<PlatformDbContext>();
            var studio=services.ServiceProvider.GetRequiredService<IPreviewOrders>();
            db.SavedChanges+=(_,_)=>throw new IOException("Injected after SQL before commit");
            await Assert.ThrowsAsync<IOException>(()=>studio.Decide(new("test-issuer","member"),
                ApiFactory.Tenant,ApiFactory.Store,ship,default));
        }
        var rollback=(await f.View()).Variants.Single();
        Assert.Equal(3,rollback.VerifiedQuantity);
        Assert.Equal(2,rollback.Allocated);
        Assert.Equal(0,rollback.Stock!.Dispatched);
        var owner=buyers[winner];
        var order=(await owner.GetFromJsonAsync<JsonElement>(route)).GetProperty("orders")[0];
        Assert.Equal("Packing",order.GetProperty("status").GetString());
        var shipped=await Task.WhenAll(f.Post(path,ship),f.Post(path,ship));
        Assert.Single(shipped,c=>c==HttpStatusCode.OK);
        Assert.Single(shipped,c=>c==HttpStatusCode.Conflict);
        await Step(5,"deliver");
        var final=(await f.View()).Variants.Single();
        Assert.Equal(1,final.VerifiedQuantity);
        Assert.Equal(1,final.Available);
        Assert.Equal(0,final.Allocated);
        Assert.Equal(2,final.Stock!.Dispatched);
        Assert.Equal(1,(await Option(owner)).GetProperty("stock").GetInt32());
    }
}
