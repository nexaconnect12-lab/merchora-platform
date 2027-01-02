using System.Net;
using System.Net.Http.Json;
using Merchora.Application;
using Merchora.Application.Rehearsal;
using Merchora.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Merchora.Tests;

public sealed partial class MerchandisingTests
{
    [Fact]
    public async Task CommercialRehearsalUsesSellerAuthorityAndOrderReceipts()
    {
        await using var f=new Fixture();
        var request=await PrepareRequest(f);
        var line=request.Lines.Single();
        var key=new StoreScope(ApiFactory.Tenant,ApiFactory.Store);
        var actor=new IdentityKey("test-issuer","member");
        var billing=new BillingSandbox(key.Tenant,TimeProvider.System);
        var sandbox=new CommercialSandbox(key);
        var invoice=Guid.NewGuid();
        Assert.NotNull(billing.Bill(key.Tenant,invoice,0,new("business","SGD",10,2,5,true,false),true));
        var job=Guid.NewGuid();
        Assert.NotNull(billing.Hold(key.Tenant,invoice,job,1));
        var result=await new MockRecognitionProvider().RecognizeAsync(new(Guid.NewGuid(),key.Tenant,key.Store,
            "fixture","image/png",1,new string('0',64),null,1,DateTimeOffset.UnixEpoch),default);
        Assert.Equal("Consumed",billing.Finish(key.Tenant,job,result.Usage)!.Status);
        Assert.Equal(4,billing.Available(key.Tenant));

        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/quote",new SaveQuote(line.Variant,1,1,0,"shopee","THB","1","")));
        async Task<ListingView> Read()=>(await f.View()).Listings!.Channels.Single(c=>c.Channel=="shopee");
        foreach(var action in new[]{"save","submit","approve"})
        {
            var c=await Read();
            Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/listing",
                new ListingCommand(1,1,"shopee",c.Revision,c.Binding,action,"Bag","Cotton",true)));
        }
        async Task<CommandReceipt?> Run(int version,string binding="")
        {
            using var scope=f.Factory.Services.CreateScope();
            var service=new SellerRehearsal(key,billing,sandbox,scope.ServiceProvider.GetRequiredService<IMerchandising>(),
                scope.ServiceProvider.GetRequiredService<IPrivateCatalog>());
            return version==0?await service.StageAsync(actor,f.Id,"shopee",binding,job,default):
                await service.SyncAsync(actor,line.Product,version,Guid.NewGuid(),default);
        }
        var pin=(await Read()).Binding;
        Assert.Null(await Run(0,"stale"));
        Assert.NotNull(await Run(0,pin));
        Assert.NotNull(await Run(1));
        Assert.Equal(3,sandbox.Stock(key,"shopee",line.Product)!.Levels.Single().Available);
        var route=f.Root+"/catalog/rehearsals";
        Assert.Equal(HttpStatusCode.OK,await f.Post(route,request));
        async Task<PreviewReceipt> Advance(int revision,string action)
        {
            Assert.Equal(HttpStatusCode.OK,await f.Post(route+"/decision",new OrderDecision(request.Id,revision,action,true,
                Tracking:action=="ship"?"TEST-P8":"")));
            return Assert.Single((await f.Client.GetFromJsonAsync<OrderDesk>(route))!.Orders);
        }
        var accepted=await Advance(1,"reserve");
        Assert.NotNull(await Run(2));
        Assert.Equal(1,sandbox.Stock(key,"shopee",line.Product)!.Levels.Single().Available);
        Assert.NotNull(sandbox.Process(key,Guid.NewGuid(),accepted,TestPaymentAction.Authorize,0,accepted.Total,accepted.Currency));
        Assert.NotNull(sandbox.Process(key,Guid.NewGuid(),accepted,TestPaymentAction.Capture,1,accepted.Total,accepted.Currency));
        await Advance(2,"pay");
        await Advance(3,"pack");
        await Advance(4,"ship");
        var delivery=await Advance(5,"deliver");
        Assert.NotNull(sandbox.Reconcile(key,Guid.NewGuid(),delivery,2,200));
        var report=sandbox.Report(key,delivery.Currency)!;
        Assert.Equal(delivery.Total,report.Net+report.Fee);
        await f.Revoke();
        Assert.Null(await Run(0,pin));
        Assert.Null(await Run(3));
    }
}
