using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Merchora.Application;
using Merchora.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Merchora.Tests;

public sealed partial class MerchandisingTests
{
    [Fact]
    public Task CapturePersistsExactSellerShares()=>VerifyPayments(null);

    internal static async Task VerifyPayments(Live.LiveStack? stack)
    {
        using var key=RSA.Create(2048);
        await using var f=Shopping(key,stack:stack,split:true);
        await SeedSecond(f);
        await using var g=new Fixture(f.Factory,SecondShop);
        var left=await PrepareRequest(f);
        var right=(await PrepareRequest(g)) with {Id=left.Id};
        right=right with {Lines=[right.Lines[0] with {Quantity=1}]};
        IdentityKey buyer=new(CustomerAuthenticationTests.Issuer,"alice");
        using(var scope=f.Factory.Services.CreateScope())
        {
            var studio=Assert.IsType<Studio>(scope.ServiceProvider.GetRequiredService<IPreviewOrders>());
            Assert.Equal(SourceResult.Saved,await studio.Checkout(buyer,left.Id,[(FirstShop,left),(SecondShop,right)],default));
        }
        using var alice=Shopper(f,key,"alice");
        using var bob=Shopper(f,key,"bob");
        var route="/api/customer/split/"+left.Id;
        var a=Studio.ChildId(left.Id,FirstShop,buyer);
        var b=Studio.ChildId(left.Id,SecondShop,buyer);
        Task<HttpStatusCode> Step(Fixture seller,Guid child,int revision,string action)=>
            seller.Post(seller.Root+"/catalog/rehearsals/decision",
                new OrderDecision(child,revision,action,true,Tracking:action=="ship"?"TEST-5":""));
        var charge=new SplitCharge(Guid.NewGuid(),[new(a,2,20000),new(b,2,10000)],30000,true);
        async Task<HttpStatusCode> Pay(HttpClient client,SplitCharge command)=>
            (await client.PostAsJsonAsync(route+"/charge",command)).StatusCode;
        Assert.Equal(HttpStatusCode.OK,await Step(f,a,1,"reserve"));
        Assert.Equal(HttpStatusCode.Conflict,await Pay(alice,charge));
        Assert.Equal(HttpStatusCode.OK,await Step(g,b,1,"reserve"));
        Assert.Equal(HttpStatusCode.Conflict,await Step(f,a,2,"pay"));
        Assert.Equal(HttpStatusCode.NotFound,await Pay(bob,charge));
        Assert.Equal(HttpStatusCode.BadRequest,await Pay(alice,charge with {Confirmed=false}));
        Assert.Equal(HttpStatusCode.Conflict,await Pay(alice,charge with {Parts=[new(a,2,10000),new(b,2,20000)]}));
        Assert.Equal(HttpStatusCode.OK,await Pay(alice,charge));
        Assert.Equal(HttpStatusCode.OK,await Pay(alice,charge));
        Assert.Equal(HttpStatusCode.Conflict,await Pay(alice,charge with {Operation=Guid.NewGuid()}));
        Assert.Equal(HttpStatusCode.Conflict,await Step(g,b,3,"refund"));
        var rows=(await alice.GetFromJsonAsync<JsonElement>(route)).GetProperty("orders");
        Assert.Equal(20000,rows[0].GetProperty("captured").GetInt64());
        Assert.Equal(10000,rows[1].GetProperty("captured").GetInt64());
        Assert.Equal("Paid (mock)",rows[1].GetProperty("status").GetString());
    }
}
