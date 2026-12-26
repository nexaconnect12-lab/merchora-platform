using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Merchora.Tests;

public sealed class CustomerAuthenticationTests
{
    const string Issuer="https://identity.example.invalid/realms/customers";
    const string Route="/api/customer/account";
    [Fact]
    public async Task DedicatedCustomerAccessRequiresExactSignedPurpose()
    {
        using var rsa=RSA.Create(2048);
        var key=new RsaSecurityKey(rsa){KeyId="test"};
        using var other=RSA.Create(2048);
        await using var factory=new ApiFactory {ValidateJwt=true};
        await using var baseline=new ApiFactory();
        using var disabled=baseline.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound,(await disabled.GetAsync(Route)).StatusCode);
        await using var enabled=factory.WithWebHostBuilder(b=>{
            b.UseSetting("CustomerIdentity:Issuer",Issuer);
            b.ConfigureServices(s=>s.PostConfigure<JwtBearerOptions>("Customer",o=>{
                var metadata=new OpenIdConnectConfiguration{Issuer=Issuer};
                metadata.SigningKeys.Add(key);
                o.ConfigurationManager=new StaticConfigurationManager<OpenIdConnectConfiguration>(metadata);
            }));
        });
        using var client=enabled.CreateClient();
        async Task<HttpStatusCode> Read(string issuer=Issuer,string azp="merchora-customer-mobile",string type="Bearer",
            string audience="merchora-customer-api",bool expired=false,bool wrongKey=false,bool mixed=false,string route=Route)
        {
            var token=new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor{
                Issuer=issuer,Claims=new Dictionary<string,object>{{"sub","sample"},{"azp",azp},{"typ",type},
                    {"aud",mixed?new[]{audience,"merchora-api"}:new[]{audience}}},
                NotBefore=DateTime.UtcNow.AddMinutes(-10),Expires=DateTime.UtcNow.AddMinutes(expired?-2:5),
                SigningCredentials=new SigningCredentials(wrongKey?new RsaSecurityKey(other):key,SecurityAlgorithms.RsaSha256)
            });
            client.DefaultRequestHeaders.Authorization=new("Bearer",token);
            using var response=await client.GetAsync(route);
            if(route==Route)Assert.True(response.Headers.CacheControl?.NoStore);
            if(response.IsSuccessStatusCode)
            {
                var body=await response.Content.ReadAsStringAsync();
                Assert.Contains("sample",body);
                Assert.DoesNotContain(token,body);
            }
            return response.StatusCode;
        }
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync(Route)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,await Read());
        Assert.Equal(HttpStatusCode.Unauthorized,await Read(issuer:"test-issuer"));
        Assert.Equal(HttpStatusCode.Unauthorized,await Read(azp:"seller"));
        Assert.Equal(HttpStatusCode.Unauthorized,await Read(type:"ID"));
        Assert.Equal(HttpStatusCode.Unauthorized,await Read(audience:"merchora-api"));
        Assert.Equal(HttpStatusCode.Unauthorized,await Read(expired:true));
        Assert.Equal(HttpStatusCode.Unauthorized,await Read(mixed:true));
        Assert.Equal(HttpStatusCode.Unauthorized,await Read(wrongKey:true));
        Assert.Equal(HttpStatusCode.Unauthorized,await Read(route:"/api/account/profile"));
    }
}
