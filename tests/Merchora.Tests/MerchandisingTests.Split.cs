using Merchora.Application;
using Merchora.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Merchora.Tests;

public sealed partial class MerchandisingTests
{
    private static readonly CustomerStore FirstShop=new(ApiFactory.Tenant,ApiFactory.Store,new("test-issuer","member"));
    private static readonly CustomerStore SecondShop=new(Guid.Parse("ffffffff-ffff-ffff-ffff-fffffffffff1"),
        Guid.Parse("ffffffff-ffff-ffff-ffff-fffffffffff2"),new("test-issuer","second"));

    private static async Task SeedSecond(Fixture f)
    {
        using var scope=f.Factory.Services.CreateScope();
        await StoreTestData.Seed(scope.ServiceProvider.GetRequiredService<PlatformDbContext>(),SecondShop.Sponsor,
            tenantId:SecondShop.Tenant,storeId:SecondShop.Store);
    }

    [Fact]
    public async Task GroupRollsBackOnUnavailableSiblingAndBindsExactReplay()
    {
        await using var f=new Fixture();
        await SeedSecond(f);
        await using var g=new Fixture(f.Factory,SecondShop);
        var a=await PrepareRequest(f);
        var b=(await PrepareRequest(g)) with {Id=a.Id};
        using var scope=f.Factory.Services.CreateScope();
        var studio=scope.ServiceProvider.GetRequiredService<IPreviewOrders>() as Studio;
        IdentityKey buyer=new("buyers","one");
        Task<SourceResult> Buy(PreviewRequest next)=>studio!.Checkout(buyer,a.Id,[(SecondShop,next),(FirstShop,a)],default);
        Assert.Equal(SourceResult.Conflict,await Buy(b with {Lines=[b.Lines[0] with {Quantity=4}]}));
        Assert.Equal(3,(await f.View()).Variants.Single().Available);
        Assert.Equal(SourceResult.Saved,await Buy(b));
        Assert.Equal(SourceResult.Saved,await Buy(b));
        Assert.Equal(SourceResult.Conflict,await Buy(b with {Lines=[b.Lines[0] with {Quantity=1}]}));
        Assert.Equal(1,(await f.View()).Variants.Single().Available);
        Assert.Equal(1,(await g.View()).Variants.Single().Available);
        Assert.Empty((await SecondShop.History(studio!,new("buyers","two"),default))!.Orders);
    }
}
