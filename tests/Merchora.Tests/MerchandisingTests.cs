using System.Net;
using System.Net.Http.Json;
using Merchora.Application;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Merchora.Tests;

public sealed partial class MerchandisingTests
{
    private sealed class Fixture : IAsyncDisposable
    {
        public readonly ApiFactory Factory;
        private readonly string subject="member";
        private readonly bool shared;
        public Fixture(ApiFactory factory,CustomerStore shop)
        {
            shared=true;
            Factory=factory;
            Client=factory.CreateClient();
            Root=$"/api/tenants/{shop.Tenant}/stores/{shop.Store}/studio/drafts";
            subject=shop.Sponsor.Subject;
        }
        public readonly HttpClient Client;
        public readonly string Root=$"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/drafts";
        public readonly Guid Id=Guid.NewGuid();
        public string Draft=>Root+"/"+Id;
        public string Path=>Draft+"/merchandising";
        public readonly SaveVariant Variant=new(Guid.NewGuid(),1,0,"M","Navy","NV-M",false);
        public Fixture(Action<Microsoft.AspNetCore.Hosting.IWebHostBuilder>? shopping=null,string? path=null,Live.LiveStack? stack=null,Microsoft.IdentityModel.Tokens.SecurityKey? signer=null)
        {
            Factory=new() {SeedStore=true,ValidateJwt=signer!=null,ShoppingSigner=signer};
            Factory.Shopping=shopping;
            Factory.ShoppingDatabase=path;
            Factory.ShoppingStack=stack;
            Client=Factory.CreateClient();
        }
        public async ValueTask DisposeAsync(){ Client.Dispose();if(!shared)await Factory.DisposeAsync(); }
        public async Task<HttpStatusCode> Post(string url,object input) => (await Client.PostAsJsonAsync(url,input)).StatusCode;
        public async Task<MerchandisingView> View() => (await Client.GetFromJsonAsync<MerchandisingView>(Path))!;
        public async Task Start()
        {
            Client.DefaultRequestHeaders.Add("X-Test-Identity",subject);
            (await Client.PutAsJsonAsync(Draft,new SaveDraft(0,"Canvas bag",true,false,new byte[256*256*3],
                [new("sellerSku","BAG",true),new("category","Bag",true),new("brand","Demo",true),
                new("model","M1",true),new("description","Cotton",true)]))).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.OK,await Post(Path+"/variant",Variant));
        }
        public async Task Revoke()
        {
            using var scope=Factory.Services.CreateScope();
            var db=scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            (await db.StoreMembers.SingleAsync()).CanEditProducts=false;
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task VariantsEnforceStoreSkuAndCombinationUniquenessAcrossDrafts()
    {
        await using var f=new Fixture();
        var route=f.Path+"/variant";
        var v=f.Variant;
        Assert.Equal(HttpStatusCode.Unauthorized,await f.Post(route,v));
        await f.Start();
        var before=await f.Client.GetStringAsync(f.Draft);
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(route,v));
        Assert.Equal(HttpStatusCode.BadRequest,await f.Post(route,v with {Sku="bad sku"}));
        var other=v with {Id=Guid.NewGuid(),Sku="OTHER",Color="navy",Size="m"};
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(route,other));
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(route,other with {Color="Rose",Sku="bag"}));
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(route,other with {Color="Rose",Sku="nv-m"}));
        Assert.Equal(HttpStatusCode.OK,await f.Post(route,other with {Color="Rose"}));
        var b=f.Root+"/"+Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Conflict,(await f.Client.PutAsJsonAsync(b,new SaveDraft(0,"Other",false,false,null,
            [new("sellerSku","nv-M",true)]))).StatusCode);
        (await f.Client.PutAsJsonAsync(b,new SaveDraft(0,"Other",false,false,null))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(b+"/merchandising/variant",v));
        Assert.Equal(HttpStatusCode.OK,await f.Post(route,v with {ExpectedRevision=1,Archived=true}));
        Assert.True((await f.View()).Variants.Single(item=>item.Id==v.Id).Archived);
        Assert.Equal(before,await f.Client.GetStringAsync(f.Draft));
        Assert.Equal(HttpStatusCode.NotFound,await f.Post(route.Replace(ApiFactory.Store.ToString(),Guid.NewGuid().ToString()),v));
        await f.Revoke();
        Assert.Equal(HttpStatusCode.NotFound,(await f.Client.GetAsync(f.Path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,await f.Post(route,v));
    }
}
