using System.Net;
using System.Net.Http.Json;
using Merchora.Application;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Merchora.Tests;

public sealed class PurchaseCostTests
{
    private static SavePurchase Sample() => new(Guid.NewGuid(),1,1,1,0,"THB","120.00","90","89.95");

    [Theory]
    [InlineData("THB","8","7.99","0.01","0.13")]
    [InlineData("USD","0.30","0.10","0.20","66.67")]
    [InlineData("JPY","123","123","0","0.00")]
    [InlineData("VND","100000","75000","25000","25.00")]
    [InlineData("SGD","999999999999.99","0","999999999999.99","100.00")]
    public void ExactDiscount(string currency,string retail,string discounted,string amount,string percent)
    {
        var data = Sample() with { Currency=currency,Retail=retail,Discounted=discounted,Cost="0" };
        var info = data.Parse()!.Display(1);
        Assert.Equal(amount,info.DiscountAmount);
        Assert.Equal(percent,info.DiscountPercent);
    }

    [Fact]
    public void RejectsInvalidAndAmbiguousPrices()
    {
        var input=Sample();
        foreach (var text in new[] { "", "-1", "+1", "1e2", "1,00", "1.", " 1", "3\n", "0.001", "1000000000000" })
            Assert.Null((input with { Cost=text }).Parse());
        Assert.Null((input with { Currency="JPY" }).Parse());
        Assert.Null((input with { Currency="VND",Retail="100",Cost="10.00" }).Parse());
        Assert.Null((input with { Currency="XYZ" }).Parse());
        Assert.Null((input with { Retail="0",Discounted="0" }).Parse());
        Assert.Null((input with { Discounted="120.01" }).Parse());
    }

    [Fact]
    public async Task CurrentSourceAndEditorRequiredAndCurrencyCannotDrift()
    {
        await using var factory = new ApiFactory { SeedStore=true };
        using var client=factory.CreateClient();
        var root=$"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/drafts";
        var draft=root+"/"+Guid.NewGuid();
        var source=draft+"/sourcing";
        var path=source+"/purchase";
        var input=Sample();
        var shop=new SaveShop(input.ShopId,0,"Shop","","TH","THB");
        var link=new SaveSource(input.ShopId,1,1,0,"","Private");
        async Task<HttpStatusCode> Post(string url,object payload) => (await client.PostAsJsonAsync(url,payload)).StatusCode;
        async Task<PurchaseInfo?> Current() => (await client.GetFromJsonAsync<PurchaseView>(path))!.Purchase;

        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,await Post(path,input));
        client.DefaultRequestHeaders.Add("X-Test-Identity","member");
        (await client.PutAsJsonAsync(draft,new SaveDraft(0,"Mug",true,false,new byte[256*256*3],
            [new("brand","Orchard",true)]))).EnsureSuccessStatusCode();
        var before=await client.GetStringAsync(draft);
        Assert.Equal(HttpStatusCode.NotFound,await Post(path,input));
        Assert.Equal(HttpStatusCode.OK,await Post(source+"/shops",shop));
        Assert.Equal(HttpStatusCode.OK,await Post(source,link));
        Assert.Null(await Current());
        Assert.Equal(HttpStatusCode.BadRequest,await Post(path,input with { Cost="-1" }));
        Assert.Equal(HttpStatusCode.BadRequest,await Post(path,new { input.ShopId,input.ShopRevision,input.SourceRevision,
            input.DraftRevision,input.ExpectedRevision,input.Retail,input.Discounted,input.Cost,input.Currency,DiscountAmount="99" }));
        foreach(var stale in new[]{input with { ShopRevision=2 },input with { SourceRevision=2 },
            input with { DraftRevision=2 },input with { ShopId=Guid.NewGuid() }})
            Assert.Equal(HttpStatusCode.Conflict,await Post(path,stale));
        var saved=await client.PostAsJsonAsync(path,input);
        saved.EnsureSuccessStatusCode();
        Assert.True(saved.Headers.CacheControl!.NoStore);
        var first=new PurchaseInfo(1,"THB","120.00","90.00","89.95","30.00","25.00");
        Assert.Equal(first,await saved.Content.ReadFromJsonAsync<PurchaseInfo>());
        Assert.Equal(first,await Current());
        Assert.True((await client.GetAsync(path)).Headers.CacheControl!.NoStore);
        Assert.Equal(HttpStatusCode.Conflict,await Post(path,input));
        Assert.DoesNotContain("89.95",await client.GetStringAsync(source));
        Assert.Equal(before,await client.GetStringAsync(draft));
        Assert.Equal(HttpStatusCode.OK,await Post(source+"/shops",shop with { ExpectedRevision=1,Currency="JPY" }));
        Assert.Equal(first,await Current());
        Assert.Equal(HttpStatusCode.Conflict,await Post(path,input with { ExpectedRevision=1 }));
        var second=Guid.NewGuid();
        Assert.Equal(HttpStatusCode.OK,await Post(source+"/shops",shop with { Id=second,Name="Other" }));
        Assert.Equal(HttpStatusCode.OK,await Post(source,link with { ExpectedRevision=1,ShopId=second }));
        Assert.Null(await Current());
        Assert.Equal(HttpStatusCode.Conflict,await Post(path,input with { ExpectedRevision=1,ShopRevision=2 }));
        Assert.Equal(HttpStatusCode.OK,await Post(source,link with { ExpectedRevision=2,ShopRevision=2 }));
        Assert.Equal(first,await Current());
        Assert.Equal(HttpStatusCode.OK,await Post(path,input with { ExpectedRevision=1,ShopRevision=2,SourceRevision=3,
            Currency="JPY",Retail="1200",Discounted="980",Cost="991" }));
        Assert.Equal(new PurchaseInfo(2,"JPY","1200","980","991","220","18.33"),await Current());
        foreach(var key in new[]{ApiFactory.Tenant,ApiFactory.Store})
        {
            var foreign=path.Replace(key.ToString(),Guid.NewGuid().ToString());
            Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(foreign)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,await Post(foreign,input));
        }
        using var scope=factory.Services.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        (await db.StoreMembers.SingleAsync()).CanEditProducts=false;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,await Post(path,input));
    }
}
