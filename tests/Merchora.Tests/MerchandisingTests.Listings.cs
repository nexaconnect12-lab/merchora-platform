using System.Net.Http.Json;
using Merchora.Application;
using Merchora.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Text.Json;
using Xunit;

namespace Merchora.Tests;

public sealed partial class MerchandisingTests
{
    [Fact]
    public async Task ListingRequiresCurrentPhotoPriceStockAndApprovalPermission()
    {
        await using var f=new Fixture();
        await f.Start();
        async Task<ShopWindow> Preview(ShopQuery? query=null)=>(await (await f.Client.PostAsJsonAsync(f.Root+"/catalog/preview",query??new ShopQuery(1)))
            .Content.ReadFromJsonAsync<ShopWindow>())!;
        Assert.Empty((await Preview()).Items);
        var price=await PriceDraft(f);
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Draft+"/versions",new CreatePhotoVersion(Guid.NewGuid(),1,0,"preview",
            new PhotoEdit(0,0,256,256,0,256,"png"))));
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Draft+"/photo-approvals",new ApprovePhoto(Guid.NewGuid(),1,1,1,true)));
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/convert",Convert(await f.View())));
        var url=f.Path+"/listing";
        async Task<ListingView> Listing() => (await f.View()).Listings!.Channels.Single(c=>c.Channel=="store");
        static ListingCommand Command(ListingView c,string action) => new(1,1,c.Channel,c.Revision,c.Binding,action,"Bag","Cotton",true);
        var empty=await Listing();
        Assert.NotNull(empty.Blocker);
        Assert.Equal(HttpStatusCode.BadRequest,await f.Post(url,Command(empty,"publish")));
        Assert.Equal(HttpStatusCode.OK,await f.Post(url,Command(empty,"save")));
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(url,Command(await Listing(),"submit")));
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/quote",new SaveQuote(price.Id,1,1,0,"store","THB","1","")));
        var count=new CountStock(price.Id,1,1,0,3,true,(await f.View()).Verification);
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/stock",count));
        var fresh=await Listing();
        Assert.True(fresh.Stale);
        Assert.Null(fresh.Blocker);
        Assert.Equal(HttpStatusCode.OK,await f.Post(url,Command(fresh,"save")));
        Assert.Equal(HttpStatusCode.OK,await f.Post(url,Command(await Listing(),"submit")));
        var pending=await Listing();
        var approval=Command(pending,"approve");
        Assert.Equal(HttpStatusCode.BadRequest,await f.Post(url,approval with {Confirmed=false}));
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(url,approval with {Title="Changed"}));
        using var scope=f.Factory.Services.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var member=await db.StoreMembers.SingleAsync();
        member.CanApproveProducts=false;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound,await f.Post(url,approval));
        member.CanApproveProducts=true;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.OK,await f.Post(url,approval));
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(url,approval));
        Assert.Equal("Approved privately",(await Listing()).Status);
        var offer=Assert.Single((await Preview()).Items);
        Assert.Equal(3,Assert.Single(offer.Options).Available);
        Assert.Single((await Preview(new(1,"bAg",offer.Category,"ready-stock","desc",offer.Id))).Items);
        Assert.Empty((await Preview(new(1,Mode:"pre-order"))).Items);
        Assert.Empty((await Preview(new(1,Product:Guid.NewGuid()))).Items);
        Assert.Empty((await Preview(new(1,Search:"missing"))).Items);
        Assert.DoesNotContain("Cost",JsonSerializer.Serialize(offer));
        Assert.DoesNotContain("Profit",JsonSerializer.Serialize((await Listing()).Preview));
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/stock",count with {ExpectedRevision=1,Quantity=0}));
        Assert.Empty((await Preview()).Items);
        var stale=await Listing();
        Assert.Equal("Needs review",stale.Status);
        Assert.Contains("Out of stock",stale.Blocker!);
        Assert.Equal(HttpStatusCode.OK,await f.Post(url,Command(stale,"archive")));
        Assert.Equal("Archived",(await Listing()).Status);
    }
}
