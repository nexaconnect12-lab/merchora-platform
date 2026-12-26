using System.Net;
using Merchora.Application;
using Merchora.Application.Rehearsal;
using Merchora.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Merchora.Tests;

public sealed partial class MerchandisingTests
{
    [Fact]
    public async Task CommercialStoreRebuildsOffersStockPaymentsAndStatements()
    {
        await using var f=new Fixture();
        var request=await PrepareRequest(f);
        var key=new StoreScope(ApiFactory.Tenant,ApiFactory.Store);
        var actor=new IdentityKey("test-issuer","member");
        async Task<T> Run<T>(Func<CommercialJournal,Task<T>> work)
        {
            using var scope=f.Factory.Services.CreateScope();
            var sp=scope.ServiceProvider;
            return await work(new(sp.GetRequiredService<PlatformDbContext>(),TimeProvider.System,
                (Studio)sp.GetRequiredService<IMerchandising>()));
        }
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/quote",new SaveQuote(f.Variant.Id,1,1,0,"shopee","THB","1","")));
        async Task<ListingView> Read()=>(await f.View()).Listings!.Channels.Single(c=>c.Channel=="shopee");
        foreach(var action in new[]{"save","submit","approve"})
        {
            var c=await Read();
            Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/listing",
                new ListingCommand(1,1,"shopee",c.Revision,c.Binding,action,"Bag","Cotton",true)));
        }
        var stage=new StageProduct(f.Id,"shopee",(await Read()).Binding);
        var first=Guid.NewGuid();
        Assert.Null(await Run(j=>j.Stage(actor,key,first,stage)));
        Assert.NotNull(await Run(j=>j.Bill(actor,key.Tenant,Guid.NewGuid(),new(0,new("trial","THB",0,1,5,true,false),true))));
        var original=await Run(j=>j.Stage(actor,key,first,stage));
        Assert.NotNull(original);
        Assert.Equal(original,await Run(j=>j.Stage(actor,key,first,stage)));
        Assert.Null(await Run(j=>j.Stage(actor,key,first,stage with {Channel="tiktok"})));
        Assert.NotNull(await Run(j=>j.Sync(actor,key,Guid.NewGuid(),new(f.Id,1))));
        var route=f.Root+"/catalog/rehearsals";
        Assert.Equal(HttpStatusCode.OK,await f.Post(route,request));
        async Task Advance(int revision,string action)=>Assert.Equal(HttpStatusCode.OK,
            await f.Post(route+"/decision",new OrderDecision(request.Id,revision,action,true,Tracking:action=="ship"?"TEST-P9":"")));
        await Advance(1,"reserve");
        Assert.NotNull(await Run(j=>j.Sync(actor,key,Guid.NewGuid(),new(f.Id,2))));
        Assert.Null(await Run(j=>j.Payment(actor,key,Guid.NewGuid(),new(request.Id,1,0,TestPaymentAction.Authorize))));
        Assert.NotNull(await Run(j=>j.Payment(actor,key,Guid.NewGuid(),new(request.Id,2,0,TestPaymentAction.Authorize))));
        Assert.NotNull(await Run(j=>j.Payment(actor,key,Guid.NewGuid(),new(request.Id,2,1,TestPaymentAction.Capture))));
        await Advance(2,"pay");
        await Advance(3,"pack");
        await Advance(4,"ship");
        await Advance(5,"deliver");
        Assert.NotNull(await Run(j=>j.Statement(actor,key,Guid.NewGuid(),new(request.Id,6,2,200))));
        var history=await Run(j=>j.History(actor,key));
        Assert.Equal(6,history!.History.Length);
        Assert.Equal(1,Assert.Single(Assert.Single(history.Stocks).Levels).Available);
        Assert.Equal("Captured",Assert.Single(history.Payments).Status);
        Assert.Equal(history.Payments.Single().Amount,Assert.Single(history.Statements).Gross);
        Assert.Null(await Run(j=>j.History(actor,new(key.Tenant,Guid.NewGuid()))));
        await f.Revoke();
        Assert.Null(await Run(j=>j.Stage(actor,key,first,stage)));
        Assert.Null(await Run(j=>j.History(actor,key)));
    }
}
