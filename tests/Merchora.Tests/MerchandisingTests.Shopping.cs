using System.Net;
using System.Net.Http.Json;
using Merchora.Application;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Merchora.Tests;

public sealed partial class MerchandisingTests
{
    private static Fixture Shopping(RSA key,string? path=null,Live.LiveStack? stack=null,bool split=false,SecurityKey? signer=null)=>new(b=>{
        if(split)
        {
            b.UseSetting("CustomerShopping:Partners:0:Tenant",SecondShop.Tenant.ToString());
            b.UseSetting("CustomerShopping:Partners:0:Store",SecondShop.Store.ToString());
            b.UseSetting("CustomerShopping:Partners:0:SellerIssuer",SecondShop.Sponsor.Issuer);
            b.UseSetting("CustomerShopping:Partners:0:SellerSubject",SecondShop.Sponsor.Subject);
        }
        b.UseSetting("CustomerIdentity:Issuer",CustomerAuthenticationTests.Issuer);
        b.UseSetting("CustomerShopping:Mode","Isolated");
        b.UseSetting("CustomerShopping:Tenant",ApiFactory.Tenant.ToString());
        b.UseSetting("CustomerShopping:Store",ApiFactory.Store.ToString());
        b.UseSetting("CustomerShopping:SellerIssuer","test-issuer");
        b.UseSetting("CustomerShopping:SellerSubject","member");
        b.UseSetting("CustomerShopping:Subjects:0","alice");
        b.UseSetting("CustomerShopping:Subjects:1","bob");
        b.ConfigureServices(s=>s.AddHttpClient("customer-metadata")
            .ConfigurePrimaryHttpMessageHandler(()=>new CustomerAuthenticationTests.Documents(key)));
    },path,stack,signer);

    private static HttpClient Shopper(Fixture f,RSA key,string subject)
    {
        var client=f.Factory.CreateClient();
        var token=new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor{
            Issuer=CustomerAuthenticationTests.Issuer,Audience="merchora-customer-api",
            Claims=new Dictionary<string,object>{{"sub",subject},{"azp","merchora-customer-mobile"},{"typ","Bearer"}},
            Expires=DateTime.UtcNow.AddMinutes(5),
            SigningCredentials=new SigningCredentials(new RsaSecurityKey(key){KeyId="test"},SecurityAlgorithms.RsaSha256)
        });
        client.DefaultRequestHeaders.Authorization=new("Bearer",token);
        return client;
    }

    const string CatalogRoute="/api/customer/catalog";
    [Fact]
    public async Task SignedCustomersSeeOnlyApprovedPrivateOffersAndScopedPins()
    {
        using var key=RSA.Create(2048);
        await using var disabled=new Fixture();
        Assert.Equal(HttpStatusCode.NotFound,(await disabled.Client.GetAsync(CatalogRoute)).StatusCode);
        await using var f=Shopping(key);
        Assert.Equal(HttpStatusCode.Unauthorized,(await f.Client.GetAsync(CatalogRoute)).StatusCode);
        using var stranger=Shopper(f,key,"eve");
        Assert.Equal(HttpStatusCode.Forbidden,(await stranger.GetAsync(CatalogRoute)).StatusCode);
        using var alice=Shopper(f,key,"alice");
        using var bob=Shopper(f,key,"bob");
        var request=await PrepareRequest(f);
        Assert.Equal(HttpStatusCode.Unauthorized,(await f.Client.GetAsync(CatalogRoute)).StatusCode);
        async Task<string> Pin(HttpClient client)
        {
            var response=await client.GetAsync(CatalogRoute);
            response.EnsureSuccessStatusCode();
            Assert.True(response.Headers.CacheControl?.NoStore);
            var json=await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain(request.Lines[0].Draft.ToString(),json);
            Assert.DoesNotContain("BAG",json);
            var item=JsonDocument.Parse(json).RootElement.GetProperty("products")[0];
            Assert.Equal("Bag",item.GetProperty("title").GetString());
            Assert.NotEmpty(item.GetProperty("image").GetBytesFromBase64());
            return item.GetProperty("options")[0].GetProperty("id").GetString()!;
        }
        Assert.NotEqual(await Pin(alice),await Pin(bob));
        await f.Revoke();
        Assert.Equal(HttpStatusCode.Forbidden,(await alice.GetAsync(CatalogRoute)).StatusCode);
    }

    [Fact]
    public Task AuthenticatedOrdersPersistAfterHostRestartAndFollowSellerStatus()=>VerifyRestart(null);

    internal static async Task VerifyRestart(Live.LiveStack? stack)
    {
        var path=stack!=null?null:Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".sqlite");
        using var key=RSA.Create(2048);
        const string route="/api/customer/orders",change="/api/customer/transition";
        var id=Guid.NewGuid();
        JsonElement catalog;
        string handle;
        long cents;
        object Buy(string pin,long cost,bool confirmed=true)=>new {id,address="Demo home",confirmed,
            lines=new[]{new {id=pin,cents=cost,quantity=2}}};
        try
        {
            await using(var f=Shopping(key,path,stack))
            {
                await PrepareRequest(f);
                using var alice=Shopper(f,key,"alice");
                using var bob=Shopper(f,key,"bob");
                catalog=await alice.GetFromJsonAsync<JsonElement>(CatalogRoute);
                var item=catalog.GetProperty("products")[0].GetProperty("options")[0];
                handle=item.GetProperty("id").GetString()!;
                cents=item.GetProperty("cents").GetInt64();
                Assert.Equal(HttpStatusCode.Conflict,(await bob.PostAsJsonAsync(route,Buy(handle,cents))).StatusCode);
                Assert.Equal(HttpStatusCode.BadRequest,(await alice.PostAsJsonAsync(route,Buy(handle,cents,false))).StatusCode);
                Assert.Equal(HttpStatusCode.Conflict,(await alice.PostAsJsonAsync(route,Buy(handle,cents+1))).StatusCode);
                (await alice.PostAsJsonAsync(route,Buy(handle,cents))).EnsureSuccessStatusCode();
                if(stack!=null)
                {
                    var retries=await Task.WhenAll(Enumerable.Range(0,4).Select(_=>alice.PostAsJsonAsync(route,Buy(handle,cents))));
                    Assert.All(retries,r=>Assert.True(r.IsSuccessStatusCode));
                }
                (await f.Client.PostAsJsonAsync(f.Root+"/catalog/rehearsals/decision",
                    new OrderDecision(id,1,"reserve",true))).EnsureSuccessStatusCode();
            }
            await using var reopened=Shopping(key,path,stack);
            using var owner=Shopper(reopened,key,"alice");
            using var stranger=Shopper(reopened,key,"bob");
            Assert.Equal(HttpStatusCode.Unauthorized,(await reopened.Client.GetAsync(route)).StatusCode);
            Assert.Empty((await stranger.GetFromJsonAsync<JsonElement>(route)).GetProperty("orders").EnumerateArray());
            var replay=await owner.PostAsJsonAsync(route,Buy(handle,cents));
            replay.EnsureSuccessStatusCode();
            var accepted=await replay.Content.ReadFromJsonAsync<JsonElement>();
            var receipt=Assert.Single(accepted.GetProperty("orders").EnumerateArray());
            Assert.Equal(id,receipt.GetProperty("id").GetGuid());
            Assert.Equal("Accepted",receipt.GetProperty("status").GetString());
            object Move(string action,int revision)=>new {id,action,revision,confirmed=true};
            Assert.Equal(HttpStatusCode.Conflict,(await stranger.PostAsJsonAsync(change,Move("cancel",2))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,(await owner.PostAsJsonAsync(change,Move("pay",2))).StatusCode);
            Assert.Equal(HttpStatusCode.Conflict,(await owner.PostAsJsonAsync(change,Move("cancel",1))).StatusCode);
            var result=await owner.PostAsJsonAsync(change,Move("cancel",2));
            result.EnsureSuccessStatusCode();
            if(Guid.TryParseExact(Environment.GetEnvironmentVariable("MERCHORA_SHOPPING_CONTRACT"),"N",out var run))
            {
                var file=Path.Combine(Path.GetTempPath(),"merchora-shopping-"+run.ToString("N")+".json");
                var account=await owner.GetFromJsonAsync<JsonElement>("/api/customer/account");
                var cancelled=await result.Content.ReadFromJsonAsync<JsonElement>();
                await using var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                await JsonSerializer.SerializeAsync(output,new {account,catalog,accepted,cancelled,
                    buy=Buy(handle,cents),move=Move("cancel",2)});
            }
            reopened.Client.DefaultRequestHeaders.Add("X-Test-Identity","member");
            var desk=await reopened.Client.GetFromJsonAsync<OrderDesk>(reopened.Root+"/catalog/rehearsals");
            Assert.Equal("Cancelled",Assert.Single(desk!.Orders).Status);
            await reopened.Revoke();
            Assert.Equal(HttpStatusCode.Forbidden,(await owner.GetAsync(route)).StatusCode);
        }
        finally{if(path!=null)File.Delete(path);}
    }

    [Theory]
    [InlineData("pre-order")]
    [InlineData("personal-shopper")]
    public async Task OnlyOwnerMayConfirmCurrentSellerQuote(string mode)
    {
        using var key=RSA.Create(2048);
        await using var f=Shopping(key);
        var request=await PrepareRequest(f,mode);
        using var alice=Shopper(f,key,"alice");
        using var bob=Shopper(f,key,"bob");
        const string route="/api/customer/orders",transition="/api/customer/transition";
        var item=(await alice.GetFromJsonAsync<JsonElement>(CatalogRoute)).GetProperty("products")[0].GetProperty("options")[0];
        var id=request.Id;
        var lines=new[]{new {id=item.GetProperty("id").GetString(),quantity=1,cents=item.GetProperty("cents").GetInt64()}};
        var command=new {id,lines,confirmed=true,address="Demo home"};
        Assert.Equal(HttpStatusCode.Unauthorized,(await f.Client.PostAsJsonAsync(route,command)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await alice.PostAsJsonAsync(route,new {
            id,lines,confirmed=true,address="Demo home",owner="bob"})).StatusCode);
        (await alice.PostAsJsonAsync(route,command)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict,(await alice.PostAsJsonAsync(route,command with {address="Demo office"})).StatusCode);
        var accept=new {id,revision=2,action="accept",confirmed=true};
        Assert.Equal(HttpStatusCode.Conflict,(await alice.PostAsJsonAsync(transition,accept)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Root+"/catalog/rehearsals/decision",
            new OrderDecision(id,1,"quote",true,"120.50")));
        Assert.Equal(HttpStatusCode.Conflict,(await bob.PostAsJsonAsync(transition,accept)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await alice.PostAsJsonAsync(transition,accept with {confirmed=false})).StatusCode);
        var result=await alice.PostAsJsonAsync(transition,accept);
        result.EnsureSuccessStatusCode();
        var order=(await result.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orders")[0];
        Assert.Equal("Accepted",order.GetProperty("status").GetString());
        Assert.Equal(12050,order.GetProperty("total").GetInt64());
        Assert.Equal(HttpStatusCode.Conflict,(await alice.PostAsJsonAsync(transition,accept)).StatusCode);
    }

    [Theory]
    [InlineData("PrivateSimulation")]
    [InlineData("Isolated")]
    public async Task ShoppingRejectsUnknownModeOrMissingStoreAndBuyers(string mode)
    {
        await using var factory=new ApiFactory{
            Shopping=b=>{
                b.UseSetting("CustomerIdentity:Issuer",CustomerAuthenticationTests.Issuer);
                b.UseSetting("CustomerShopping:Mode",mode);
            }
        };
        var error=Assert.Throws<InvalidOperationException>(()=>factory.CreateClient());
        Assert.Contains("Invalid isolated customer shopping",error.Message);
    }
}
