using System.Net;
using Merchora.Application;
using Xunit;

namespace Merchora.Tests;

public sealed partial class MerchandisingTests
{
    [Fact]
    public async Task PrivateChannelPricesUseExplicitRatesAndIndependentRevisions()
    {
        await using var f=new Fixture();
        await f.Start();
        var price=await PriceDraft(f);
        var url=f.Path+"/quote";
        var quote=new SaveQuote(f.Variant.Id,1,1,0,"store","JPY","4.005","");
        Assert.Equal(HttpStatusCode.BadRequest,await f.Post(url,quote with {Rate="1.123456789"}));
        Assert.Equal(HttpStatusCode.BadRequest,await f.Post(url,quote with {Rate="0"}));
        Assert.Equal(HttpStatusCode.BadRequest,await f.Post(url,quote with {Channel="public"}));
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(url,quote with {Currency="THB"}));
        Assert.Equal(HttpStatusCode.OK,await f.Post(url,quote));
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(url,quote));
        Assert.Equal(HttpStatusCode.OK,await f.Post(url,quote with {Channel="shopee",Currency="USD",Rate="0.03",Override="3.95"}));
        var item=(await f.View()).Variants.Single();
        Assert.Equal("401",item.Quotes.Single(q=>q.Channel=="store").Selling);
        Assert.Equal("1.45",item.Quotes.Single(q=>q.Channel=="shopee").Profit);
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/price",price with {ExpectedRevision=1}));
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(url,quote with {ExpectedRevision=1}));
        await f.Revoke();
        Assert.Equal(HttpStatusCode.NotFound,await f.Post(url,quote));
    }
}
