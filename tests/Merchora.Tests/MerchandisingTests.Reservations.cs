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
}
