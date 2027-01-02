using Merchora.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Merchora.Application;
using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace Merchora.Tests;

public sealed partial class MerchandisingTests
{
    private static async Task<PreviewRequest> PrepareRequest(Fixture f,string mode="ready-stock",int units=3)
    {
        await f.Start();
        var price=await PriceDraft(f);
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Draft+"/versions",new CreatePhotoVersion(Guid.NewGuid(),1,0,"preview",
            new PhotoEdit(0,0,256,256,0,256,"png"))));
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Draft+"/photo-approvals",new ApprovePhoto(Guid.NewGuid(),1,1,1,true)));
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/convert",Convert(await f.View())));
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/quote",new SaveQuote(price.Id,1,1,0,"store","THB","1","")));
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/stock",new CountStock(price.Id,1,1,0,units,true,(await f.View()).Verification)));
        if(mode!="ready-stock") Assert.Equal(HttpStatusCode.OK,await f.Post(f.Draft+"/sourcing/availability",
            new SaveAvailability(price.Pin.ShopId,1,1,1,1,mode,"not-purchased","available",false,true)));
        foreach(var action in new[]{"save","submit","approve"})
        {
            var c=(await f.View()).Listings!.Channels.Single(l=>l.Channel=="store");
            Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/listing",new ListingCommand(1,1,"store",c.Revision,c.Binding,action,"Bag","Cotton",true)));
        }
        var response=await f.Client.PostAsJsonAsync(f.Root+"/catalog/preview",new ShopQuery(1));
        var offer=Assert.Single((await response.Content.ReadFromJsonAsync<ShopWindow>())!.Items);
        var v=Assert.Single(offer.Options);
        return new(Guid.NewGuid(),"Demo home",[new(offer.Id,offer.DraftId,v.Id,1,3,2,v.Price,v.Currency)],true);
    }

    [Fact]
    public async Task LinkedCustomersCannotActForSellerOrOtherCustomers()
    {
        await using var f=new Fixture();
        var request=await PrepareRequest(f);
        using var scope=f.Factory.Services.CreateScope();
        var studio=Assert.IsType<Studio>(scope.ServiceProvider.GetRequiredService<IPreviewOrders>());
        IdentityKey actor=new("test-issuer","member");
        var tenant=ApiFactory.Tenant;
        var store=ApiFactory.Store;
        var alice=Guid.NewGuid();
        var bob=Guid.NewGuid();
        Task<SourceResult> Buy(Guid id)=>studio.RequestCore(actor,tenant,store,request,id,default);
        Task<SourceResult> Move(Guid? id,string action,int revision)=>
            studio.DecideCore(actor,tenant,store,new(request.Id,revision,action,true),id,default);
        Assert.Equal(SourceResult.Saved,await Buy(alice));
        Assert.Equal(SourceResult.Saved,await Buy(alice));
        Assert.Equal(SourceResult.Conflict,await Buy(bob));
        Assert.Empty((await studio.DeskCore(actor,tenant,store,bob,default))!.Orders);
        Assert.Equal(SourceResult.Missing,await Move(bob,"cancel",1));
        Assert.Equal(SourceResult.Missing,await Move(alice,"reserve",1));
        Assert.Equal(SourceResult.Saved,await Move(null,"reserve",1));
        var desk=await studio.DeskCore(actor,tenant,store,alice,default);
        Assert.False(desk!.CanConfirm);
        Assert.Equal("Accepted",Assert.Single(desk.Orders).Status);
        Assert.Equal(SourceResult.Conflict,await Move(alice,"cancel",1));
        Assert.Equal(SourceResult.Saved,await Move(alice,"cancel",2));
        await f.Revoke();
        Assert.Null(await studio.DeskCore(actor,tenant,store,alice,default));
        Assert.Equal(SourceResult.Missing,await Buy(alice));
    }

    [Fact]
    public async Task PrivateRequestsUseCurrentListingAndExactReplay()
    {
        await using var f=new Fixture();
        var route=f.Root+"/catalog/rehearsals";
        Assert.Equal(HttpStatusCode.Unauthorized,(await f.Client.GetAsync(route)).StatusCode);
        var request=await PrepareRequest(f);
        var line=request.Lines[0];
        Assert.Equal(HttpStatusCode.BadRequest,await f.Post(route,request with {Confirmed=false}));
        Assert.Equal(HttpStatusCode.BadRequest,await f.Post(route,request with {Address="real address"}));
        Assert.Equal(HttpStatusCode.BadRequest,await f.Post(route,request with {Lines=[line,line]}));
        foreach(var bad in new[]{line with {Price="0.01"},line with {Quantity=4},line with {Listing=2},line with {Draft=Guid.NewGuid()}})
            Assert.Equal(HttpStatusCode.Conflict,await f.Post(route,request with {Lines=[bad]}));
        Assert.Equal(HttpStatusCode.OK,await f.Post(route,request));
        Assert.Equal(HttpStatusCode.OK,await f.Post(route,request));
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(route,request with {Address="Demo office"}));
        var receipt=Assert.Single((await f.Client.GetFromJsonAsync<OrderDesk>(route))!.Orders);
        Assert.Equal("Requested",receipt.Status);
        Assert.True(receipt.Mine);
        await f.Revoke();
        Assert.Equal(HttpStatusCode.NotFound,await f.Post(route,request));
        Assert.Equal(HttpStatusCode.NotFound,(await f.Client.GetAsync(route)).StatusCode);
    }

    [Fact]
    public async Task AcceptanceReservesOnceAndCancellationReleases()
    {
        await using var f=new Fixture();
        var route=f.Root+"/catalog/rehearsals";
        var a=await PrepareRequest(f);
        var b=a with {Id=Guid.NewGuid()};
        Assert.Equal(HttpStatusCode.OK,await f.Post(route,a));
        Assert.Equal(HttpStatusCode.OK,await f.Post(route,b));
        var path=route+"/decision";
        var accept=new OrderDecision(a.Id,1,"reserve",true);
        Assert.Equal(HttpStatusCode.OK,await f.Post(path,accept));
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(path,accept));
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(path,accept with {Id=b.Id}));
        Assert.Equal(HttpStatusCode.OK,await f.Post(path,new OrderDecision(a.Id,2,"cancel",true)));
        Assert.Equal(HttpStatusCode.OK,await f.Post(path,accept with {Id=b.Id}));
        Assert.Equal(3,(await f.View()).Variants.Single().VerifiedQuantity);
    }

    [Theory]
    [InlineData("pre-order")]
    [InlineData("personal-shopper")]
    public async Task SourcedOrdersRequireFinalQuoteAndExplicitAcceptance(string mode)
    {
        await using var f=new Fixture();
        var route=f.Root+"/catalog/rehearsals";
        var a=await PrepareRequest(f,mode);
        Assert.Equal(HttpStatusCode.OK,await f.Post(route,a));
        var path=route+"/decision";
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(path,new OrderDecision(a.Id,1,"reserve",true)));
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(path,new OrderDecision(a.Id,1,"accept",true)));
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(path,new OrderDecision(a.Id,1,"quote",true,"0")));
        Assert.Equal(HttpStatusCode.OK,await f.Post(path,new OrderDecision(a.Id,1,"quote",true,"120.50")));
        Assert.Equal(HttpStatusCode.OK,await f.Post(path,new OrderDecision(a.Id,2,"accept",true)));
        Assert.Equal(120.50m,Assert.Single((await f.Client.GetFromJsonAsync<OrderDesk>(route))!.Orders).Quote);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SimulatedFulfilmentIsOrderedAndRefundReleasesOnlyBeforeShipment(bool refund)
    {
        await using var f=new Fixture();
        var route=f.Root+"/catalog/rehearsals";
        var request=await PrepareRequest(f);
        Assert.Equal(HttpStatusCode.OK,await f.Post(route,request));
        Task<HttpStatusCode> Step(int rev,string action,string tracking="")=>
            f.Post(route+"/decision",new OrderDecision(request.Id,rev,action,true,Tracking:tracking));
        Assert.Equal(HttpStatusCode.Conflict,await Step(1,"pay"));
        Assert.Equal(HttpStatusCode.OK,await Step(1,"reserve"));
        Assert.Equal(HttpStatusCode.OK,await Step(2,"pay"));
        Assert.Equal(HttpStatusCode.Conflict,await Step(3,"cancel"));
        Assert.Equal(HttpStatusCode.OK,await Step(3,"pack"));
        Assert.Equal(HttpStatusCode.BadRequest,await Step(4,"ship","actual"));
        if(refund) Assert.Equal(HttpStatusCode.OK,await Step(4,"refund"));
        else
        {
            Assert.Equal(HttpStatusCode.OK,await Step(4,"ship","TEST-123"));
            Assert.Equal(HttpStatusCode.Conflict,await Step(5,"refund"));
            Assert.Equal(HttpStatusCode.OK,await Step(5,"deliver"));
        }
        var receipt=Assert.Single((await f.Client.GetFromJsonAsync<OrderDesk>(route))!.Orders);
        Assert.Equal(refund?"Refunded (mock)":"Delivered",receipt.Status);
        Assert.Equal(refund?5:6,receipt.History.Length);
        Assert.Equal(refund?"":"TEST-123",receipt.Tracking);
        Assert.Equal(refund?HttpStatusCode.OK:HttpStatusCode.Conflict,await f.Post(route,request with {Id=Guid.NewGuid()}));
    }
}
