using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Merchora.Infrastructure;
using Xunit;

namespace Merchora.Tests;

public sealed partial class MerchandisingTests
{
    [Fact]
    public Task ActivityReadIsScopedAndMonotonic()=>VerifyActivity(null);

    internal static async Task VerifyActivity(Live.LiveStack? stack)
    {
        using var key=RSA.Create(2048);
        await using var f=Shopping(key,stack:stack,split:true);
        await SeedSecond(f);
        await using var g=new Fixture(f.Factory,SecondShop);
        await PrepareRequest(f);
        await PrepareRequest(g);
        using var buyer=Shopper(f,key,"alice");
        using var other=Shopper(f,key,"bob");
        const string root="/api/customer",activity=root+"/activity";
        var catalog=await buyer.GetFromJsonAsync<System.Text.Json.JsonElement>(root+"/split/catalog");
        var stores=catalog.EnumerateArray().Select(s=>{
            var v=s.GetProperty("products")[0].GetProperty("options")[0];
            return new[]{new {id=v.GetProperty("id").GetString(),quantity=1,cents=v.GetProperty("cents").GetInt64()}};
        }).ToArray();
        var purchase=new {id=Guid.NewGuid(),address="Demo home",stores,confirmed=true};
        (await buyer.PostAsJsonAsync(root+"/split",purchase)).EnsureSuccessStatusCode();
        (await buyer.PostAsJsonAsync(root+"/split",purchase)).EnsureSuccessStatusCode();
        var alerts=$"/api/commerce/simulation/{FirstShop.Tenant}/stores/{FirstShop.Store}/alerts";
        async Task<OrderActivity[]> Read(HttpClient client,string path=activity)=>
            (await client.GetFromJsonAsync<Feed>(path))!.Notices;
        var list=await Read(buyer);
        Assert.Equal(2,list.Length);
        Assert.Empty(await Read(other));
        var item=list.Single(n=>n.StoreNumber==1);
        var seller=Assert.Single(await Read(f.Client,alerts));
        Assert.NotEqual(item.Key,seller.Key);
        Assert.Equal(HttpStatusCode.NotFound,(await g.Client.GetAsync(alerts)).StatusCode);
        var ack=new {item.Key,item.OrderId,item.StoreNumber,item.Revision,confirmed=true};
        Assert.Equal(HttpStatusCode.NotFound,(await other.PostAsJsonAsync(activity+"/read",ack)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await buyer.PostAsJsonAsync(activity+"/read",ack with {Revision=2})).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,await f.Post(alerts,ack));
        Assert.Equal(HttpStatusCode.OK,await f.Post(alerts,ack with {Key=seller.Key}));
        Assert.True(Assert.Single(await Read(f.Client,alerts)).Seen);
        Assert.All(await Read(buyer),n=>Assert.False(n.Seen));
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Root+"/catalog/rehearsals/decision",
            new Merchora.Application.OrderDecision(item.OrderId,1,"reserve",true)));
        (await buyer.PostAsJsonAsync(activity+"/read",ack)).EnsureSuccessStatusCode();
        var detail=await buyer.GetFromJsonAsync<OrderActivity>(activity+"/"+item.Key);
        Assert.Equal(1,detail!.Unread);
        Assert.Equal(2,detail.Events!.Length);
        Assert.Equal("Accepted",detail.Status);
        Assert.Equal(HttpStatusCode.NotFound,(await other.GetAsync(activity+"/"+item.Key)).StatusCode);
        (await buyer.PostAsJsonAsync(activity+"/read",ack with {Revision=2})).EnsureSuccessStatusCode();
        (await buyer.PostAsJsonAsync(activity+"/read",ack)).EnsureSuccessStatusCode();
        Assert.True((await Read(buyer)).Single(n=>n.Key==item.Key).Seen);
        Assert.Equal(1,Assert.Single(await Read(f.Client,alerts)).Unread);
    }

    private sealed record Feed(OrderActivity[] Notices);
}
