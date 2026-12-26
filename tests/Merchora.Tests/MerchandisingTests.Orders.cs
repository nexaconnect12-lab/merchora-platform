using Merchora.Application;
using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace Merchora.Tests;

public sealed partial class MerchandisingTests
{
    private static async Task<PreviewRequest> PrepareRequest(Fixture f)
    {
        await f.Start();
        var price=await PriceDraft(f);
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Draft+"/versions",new CreatePhotoVersion(Guid.NewGuid(),1,0,"preview",
            new PhotoEdit(0,0,256,256,0,256,"png"))));
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Draft+"/photo-approvals",new ApprovePhoto(Guid.NewGuid(),1,1,1,true)));
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/convert",Convert(await f.View())));
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/quote",new SaveQuote(price.Id,1,1,0,"store","THB","1","")));
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/stock",new CountStock(price.Id,1,1,0,3,true,(await f.View()).Verification)));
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
}
