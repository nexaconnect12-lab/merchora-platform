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

    [Fact]
    public Task SplitApiProtectsOwnership()=>VerifySplit(null);

    internal static async Task VerifySplit(Live.LiveStack? stack)
    {
        using var key=RSA.Create(2048);
        await using var f=Shopping(key,stack:stack,split:true);
        await SeedSecond(f);
        await using var g=new Fixture(f.Factory,SecondShop);
        await PrepareRequest(f);
        await PrepareRequest(g);
        using var alice=Shopper(f,key,"alice");
        using var bob=Shopper(f,key,"bob");
        const string route="/api/customer/split";
        Assert.Equal(HttpStatusCode.Unauthorized,(await f.Factory.CreateClient().GetAsync(route+"/catalog")).StatusCode);
        var shops=await alice.GetFromJsonAsync<JsonElement>(route+"/catalog");
        Assert.Equal(2,shops.GetArrayLength());
        var picks=shops.EnumerateArray().Select(s=>{
            var option=s.GetProperty("products")[0].GetProperty("options")[0];
            return new[]{new {id=option.GetProperty("id").GetString(),cents=option.GetProperty("cents").GetInt64(),quantity=2}};
        }).ToArray();
        var id=Guid.NewGuid();
        var basket=new {id,address="Demo home",stores=picks,confirmed=true};
        Assert.Equal(HttpStatusCode.BadRequest,(await alice.PostAsJsonAsync(route,basket with {confirmed=false})).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await alice.PostAsJsonAsync(route,basket with {stores=picks.Reverse().ToArray()})).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await bob.PostAsJsonAsync(route,basket)).StatusCode);
        var response=await alice.PostAsJsonAsync(route,basket);
        response.EnsureSuccessStatusCode();
        var path=route+"/"+id;
        Assert.Equal(HttpStatusCode.NotFound,(await bob.GetAsync(path)).StatusCode);
        var receipt=await alice.GetFromJsonAsync<JsonElement>(path);
        var children=receipt.GetProperty("orders");
        Assert.Equal(2,children.GetArrayLength());
        Assert.NotEqual(children[0].GetProperty("id").GetGuid(),children[1].GetProperty("id").GetGuid());
        Assert.DoesNotContain(SecondShop.Tenant.ToString(),receipt.ToString());
        Assert.Equal(HttpStatusCode.OK,(await alice.PostAsJsonAsync(route,basket)).StatusCode);
        Assert.Equal(1,(await g.View()).Variants.Single().Available);
    }
}
