using Merchora.Application;
using System.Net;
using Xunit;

namespace Merchora.Tests;

public sealed partial class MerchandisingTests
{
    private static ConvertProduct Convert(MerchandisingView v) =>
        new(v.DraftRevision,v.Conversion.VariantRevision,v.Conversion.ApprovedPhoto,v.Conversion.Product?.Revision??0,true);

    [Fact]
    public async Task ExplicitConversionKeepsMasterIndependentFromEdits()
    {
        await using var f=new Fixture();
        await f.Start();
        var before=await f.Client.GetStringAsync(f.Draft);
        var input=Convert(await f.View());
        var url=f.Path+"/convert";
        Assert.Equal(HttpStatusCode.BadRequest,await f.Post(url,input with {Confirmed=false}));
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(url,input with {ApprovedPhoto=1}));
        Assert.Equal(HttpStatusCode.OK,await f.Post(url,input));
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(url,input));
        var first=(await f.View()).Conversion.Product!;
        Assert.Equal("Demo",first.Snapshot.Attributes["brand"]);
        Assert.Equal("NV-M",Assert.Single(first.Snapshot.Variants).Sku);
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/variant",f.Variant with {ExpectedRevision=1,Sku="NEW"}));
        var stale=await f.View();
        Assert.False(stale.Conversion.Matches(1));
        Assert.Equal("NV-M",stale.Conversion.Product!.Snapshot.Variants.Single().Sku);
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(url,input with {ExpectedRevision=1}));
        Assert.Equal(HttpStatusCode.OK,await f.Post(url,Convert(stale)));
        var refreshed=(await f.View()).Conversion.Product!;
        Assert.Equal(first.Id,refreshed.Id);
        Assert.Equal(2,refreshed.Revision);
        Assert.Equal("NEW",refreshed.Snapshot.Variants.Single().Sku);
        Assert.Equal(before,await f.Client.GetStringAsync(f.Draft));
        await f.Revoke();
        Assert.Equal(HttpStatusCode.NotFound,await f.Post(url,Convert(stale)));
    }
}
