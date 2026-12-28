using System.Net;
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
    private static Fixture Shopping(RSA key)=>new(b=>{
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
    });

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
}
