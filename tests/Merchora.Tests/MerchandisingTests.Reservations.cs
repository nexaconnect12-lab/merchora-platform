using Merchora.Application;
using Merchora.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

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
    }
}
