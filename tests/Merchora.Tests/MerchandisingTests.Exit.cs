using System.Net;
using System.Net.Http.Json;
using Merchora.Application;
using Xunit;

namespace Merchora.Tests;

public sealed partial class MerchandisingTests
{
    [Fact]
    public async Task CatalogSelectionAcrossPagesRechecksEveryRevision()
    {
        await using var f=new Fixture();
        await f.Start();
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/convert",Convert(await f.View())));
        for(int i=1;i<=12;i++)
        {
            var path=f.Root+"/"+Guid.NewGuid();
            (await f.Client.PutAsJsonAsync(path,new SaveDraft(0,$"Sample {i:00}",true,false,null,
                [new("sellerSku","SAMPLE-"+i,true),new("brand","Demo",true),new("category","Bags",true),
                 new("model","B",true),new("description","Sample",true)]))).EnsureSuccessStatusCode();
            var product=path+"/merchandising";
            Assert.Equal(HttpStatusCode.OK,await f.Post(product+"/variant",
                f.Variant with {Id=Guid.NewGuid(),Sku="SKU-"+i}));
            Assert.Equal(HttpStatusCode.OK,await f.Post(product+"/convert",new ConvertProduct(1,1,0,0,true)));
        }
        async Task<CatalogPage> Search(int page,string status="active") =>
            (await (await f.Client.PostAsJsonAsync(f.Root+"/catalog/search",new CatalogQuery(page,"",status,"all","asc")))
                .Content.ReadFromJsonAsync<CatalogPage>())!;
        var first=await Search(1);
        Assert.Equal(13,first.Total);
        Assert.Equal(12,first.Items.Length);
        var last=Assert.Single((await Search(2)).Items);
        Assert.Equal("Sample 12",last.Name);
        var a=new CatalogRef(first.Items[0].Id,1);
        var b=new CatalogRef(last.Id,1);
        var url=f.Root+"/catalog/batch";
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(url,new CatalogBatch([a,b with {Revision=2}],true,true)));
        Assert.Equal(13,(await Search(1)).Total);
        Assert.Equal(HttpStatusCode.OK,await f.Post(url,new CatalogBatch([a,b],true,true)));
        Assert.Equal(11,(await Search(1)).Total);
        Assert.Equal(2,(await Search(1,"archived")).Total);
        Assert.Equal(HttpStatusCode.OK,await f.Post(url,new CatalogBatch([a with {Revision=2},b with {Revision=2}],false,true)));
        Assert.Equal(13,(await Search(1)).Total);
    }
}
