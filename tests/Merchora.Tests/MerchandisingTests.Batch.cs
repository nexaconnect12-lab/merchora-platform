using System.Net;
using System.Net.Http.Json;
using Merchora.Application;
using Xunit;

namespace Merchora.Tests;

public sealed partial class MerchandisingTests
{
    [Fact]
    public async Task CatalogSearchAndAtomicBatch()
    {
        await using var f=new Fixture();
        await f.Start();
        var root=f.Root+"/catalog/";
        await f.Post(f.Path+"/convert",Convert(await f.View()));
        var q=new CatalogQuery(1,"nv-m","active","without","asc");
        async Task<CatalogPage> Search(CatalogQuery input) =>
            (await (await f.Client.PostAsJsonAsync(root+"search",input)).Content.ReadFromJsonAsync<CatalogPage>())!;
        var card=Assert.Single((await Search(q)).Items);
        Assert.Empty((await Search(q with {Page=2})).Items);
        Assert.Empty((await Search(q with {Photo="with"})).Items);
        var item=new CatalogRef(card.Id,1);
        var batch=new CatalogBatch([item],true,true);
        var url=root+"batch";
        Assert.Equal(HttpStatusCode.BadRequest,await f.Post(url,batch with {Confirmed=false}));
        Assert.Equal(HttpStatusCode.BadRequest,await f.Post(url,batch with {Items=[item,item]}));
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(url,batch with {Items=[item,new(Guid.NewGuid(),1)]}));
        Assert.Single((await Search(q)).Items);
        Assert.Equal(HttpStatusCode.OK,await f.Post(url,batch));
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(url,batch));
        Assert.Empty((await Search(q)).Items);
        Assert.True(Assert.Single((await Search(q with {Status="archived",Search="canvas"})).Items).Archived);
        Assert.Equal(HttpStatusCode.OK,await f.Post(url,new CatalogBatch([new(card.Id,2)],false,true)));
        await f.Revoke();
        Assert.Equal(HttpStatusCode.NotFound,await f.Post(root+"search",q));
        Assert.Equal(HttpStatusCode.NotFound,await f.Post(url,batch));
    }
}
