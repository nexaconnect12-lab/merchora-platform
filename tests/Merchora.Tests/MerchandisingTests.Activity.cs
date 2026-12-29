using Microsoft.Extensions.DependencyInjection;
using Merchora.Application;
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
        if(stack!=null)
        {
            using var scope=f.Factory.Services.CreateScope();
            var db=scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            var studio=Assert.IsType<Studio>(scope.ServiceProvider.GetRequiredService<IPreviewOrders>());
            db.SavedChanges+=(_,_)=>throw new IOException("Read position uncommitted");
            await Assert.ThrowsAsync<IOException>(()=>studio.Acknowledge(FirstShop,
                new(CustomerAuthenticationTests.Issuer,"alice"),item.OrderId,item.Key,2,default));
            Assert.Equal(2,(await Read(buyer)).Single(n=>n.Key==item.Key).Unread);
        }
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
        if(stack!=null)
        {
            await using var reopened=Shopping(key,stack:stack,split:true);
            using var owner=Shopper(reopened,key,"alice");
            Assert.True((await Read(owner)).Single(n=>n.Key==item.Key).Seen);
            Assert.Equal(HttpStatusCode.Conflict,await f.Post(f.Root+"/catalog/rehearsals/decision",
                new OrderDecision(item.OrderId,2,"decline",true)));
            (await owner.PostAsJsonAsync(root+"/split/"+purchase.id+"/cancel",
                new {child=item.OrderId,revision=2,confirmed=true})).EnsureSuccessStatusCode();
            var race=await Task.WhenAll(owner.PostAsJsonAsync(activity+"/read",ack with {Revision=3}),
                buyer.PostAsJsonAsync(activity+"/read",ack with {Revision=2}));
            Assert.All(race,r=>r.EnsureSuccessStatusCode());
            var after=await Read(owner);
            Assert.True(after.Single(n=>n.Key==item.Key).Seen);
            Assert.Equal(1,after.Single(n=>n.StoreNumber==2).Unread);
            Assert.Equal(2,Assert.Single(await Read(f.Client,alerts)).Unread);
            using var scope=f.Factory.Services.CreateScope();
            var db=scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            db.StoreMembers.Single(m=>m.StoreId==FirstShop.Store).CanEditProducts=false;
            await db.SaveChangesAsync();
            Assert.Equal(HttpStatusCode.NotFound,(await owner.GetAsync(activity+"/"+item.Key)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,(await owner.PostAsJsonAsync(activity+"/read",ack)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,(await f.Client.GetAsync(alerts)).StatusCode);
        }
    }

    private sealed record Feed(OrderActivity[] Notices);
}
