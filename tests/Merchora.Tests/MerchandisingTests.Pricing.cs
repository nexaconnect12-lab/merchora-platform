using System.Net;
using Merchora.Application;
using Xunit;

namespace Merchora.Tests;

public sealed partial class MerchandisingTests
{
    private static readonly PriceInputs Expenses=new("5","2","1","1","1","10","margin","20","");

    [Fact]
    public void PricesHandleMarginMarkupPrecisionAndLoss()
    {
        var price=Pricing.Calculate("USD","60",Expenses)!;
        Assert.Equal(("70.00","100.00","10.00","20.00","20.00"),(price.UnitCost,price.Selling,price.Fee,price.Profit,price.MarginPercent));
        Assert.Equal("93.34",Pricing.Calculate("USD","60",Expenses with {Basis="markup"})!.Suggested);
        Assert.Equal("94",Pricing.Calculate("JPY","60",Expenses with {Basis="markup"})!.Selling);
        Assert.Equal("-61.00",Pricing.Calculate("USD","60",Expenses with {Override="10"})!.Profit);
        Assert.Null(Pricing.Calculate("JPY","60",Expenses with {Tax="1.01"}));
        Assert.Null(Pricing.Calculate("USD","60",Expenses with {FeePercent="80"}));
        Assert.Null(Pricing.Calculate("USD","60",Expenses with {Promotion="-1"}));
    }

    private static async Task<SavePrice> PriceDraft(Fixture f)
    {
        var source=await Source(f);
        var cost=new SavePurchase(source.ShopId,1,1,1,0,"THB","90","60","60");
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Draft+"/sourcing/purchase",cost));
        var view=await f.View();
        var command=new SavePrice(f.Variant.Id,1,1,0,view.Cost!,Expenses);
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/price",command));
        return command;
    }

    [Fact]
    public async Task CostsCannotBeForgedAndPriceBecomesStaleAfterChange()
    {
        await using var f=new Fixture();
        await f.Start();
        var input=await PriceDraft(f);
        var item=(await f.View()).Variants.Single();
        Assert.True(item.PriceCurrent);
        Assert.Equal("100.00",item.Price!.Result.Selling);
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(f.Path+"/price",input));
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(f.Path+"/price",input with {ExpectedRevision=1,Pin=input.Pin with {Cost="1"}}));
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Draft+"/sourcing/purchase",new SavePurchase(input.Pin.ShopId,1,1,1,1,"THB","95","75","75")));
        Assert.False((await f.View()).Variants.Single().PriceCurrent);
        await f.Revoke();
        Assert.Equal(HttpStatusCode.NotFound,await f.Post(f.Path+"/price",input));
    }
}
