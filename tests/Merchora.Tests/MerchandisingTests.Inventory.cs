using System.Net;
using Merchora.Application;
using Xunit;

namespace Merchora.Tests;

public sealed partial class MerchandisingTests
{
    private static async Task<SaveAvailability> Source(Fixture f)
    {
        var shop=Guid.NewGuid();
        var url=f.Draft+"/sourcing";
        Assert.Equal(HttpStatusCode.OK,await f.Post(url+"/shops",new SaveShop(shop,0,"Shop","","TH","THB")));
        Assert.Equal(HttpStatusCode.OK,await f.Post(url,new SaveSource(shop,1,1,0,"","")));
        var command=new SaveAvailability(shop,1,1,1,0,"ready-stock","purchased","available",true,true);
        Assert.Equal(HttpStatusCode.OK,await f.Post(url+"/availability",command));
        return command;
    }

    [Fact]
    public async Task VerifiedInventoryCannotSurviveReverificationOrVariantEdits()
    {
        await using var f=new Fixture();
        await f.Start();
        var url=f.Path+"/stock";
        var count=new CountStock(f.Variant.Id,1,1,0,5,true,new StockPin(Guid.NewGuid(),1,1));
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(url,count));
        var check=await Source(f);
        count=count with {Pin=(await f.View()).Verification};
        Assert.Equal(HttpStatusCode.BadRequest,await f.Post(url,count with {Counted=false}));
        Assert.Equal(HttpStatusCode.BadRequest,await f.Post(url,count with {Quantity=-1}));
        Assert.Equal(HttpStatusCode.OK,await f.Post(url,count));
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(url,count));
        Assert.Equal(5,(await f.View()).Variants.Single().VerifiedQuantity);
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Draft+"/sourcing/availability",check with {ExpectedRevision=1}));
        Assert.Equal(0,(await f.View()).Variants.Single().VerifiedQuantity);
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(url,count with {ExpectedRevision=1}));
        Assert.Equal(HttpStatusCode.OK,await f.Post(url,count with {ExpectedRevision=1,Pin=(await f.View()).Verification}));
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/variant",f.Variant with {ExpectedRevision=1,Size="XL"}));
        Assert.Equal(0,(await f.View()).Variants.Single().VerifiedQuantity);
        await f.Revoke();
        Assert.Equal(HttpStatusCode.NotFound,await f.Post(url,count));
    }
}
