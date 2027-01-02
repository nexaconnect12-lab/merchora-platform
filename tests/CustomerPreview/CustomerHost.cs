using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;


namespace Merchora.CustomerFixture;

internal static class CustomerHost
{
    internal static WebApplication Create(string realm,out RouteGroupBuilder customer)
    {
        if(!Regex.IsMatch(realm,@"\Amerchora-customer-test-[a-f0-9]{16}\z")) throw new InvalidOperationException("Generated realm required.");
        var issuer="http://localhost:18880/realms/"+realm;
        var builder=WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(o=>{
            o.Listen(System.Net.IPAddress.Loopback,15880);
            o.Limits.MaxRequestBodySize=8192;
        });
        builder.Services.AddAuthorization();
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o=>{
            o.Authority=issuer;
            o.RequireHttpsMetadata=false;
            o.MapInboundClaims=false;
            o.IncludeErrorDetails=false;
            o.TokenValidationParameters=new TokenValidationParameters{
                ValidIssuer=issuer,ValidAudience="customer-preview",ValidateAudience=true,ValidateIssuer=true,
                ValidateLifetime=true,ClockSkew=TimeSpan.Zero,RequireSignedTokens=true,ValidAlgorithms=["RS256"]};
            o.Events=new JwtBearerEvents{OnTokenValidated=context=>{
                var user=context.Principal!;
                if(user.FindFirst("azp")?.Value!="merchora-customer-mobile" || user.FindFirst("typ")?.Value!="Bearer" ||
                    !Guid.TryParse(user.FindFirst("sub")?.Value,out _)) context.Fail("Customer session required");
                return Task.CompletedTask;
            }};
        });
        var app=builder.Build();
        app.Use(async (context,next)=>{context.Response.Headers.CacheControl="no-store";await next();});
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet("/health",()=>new {realm});
        customer=app.MapGroup("").RequireAuthorization();
        var profiles=new Profiles(realm);
        customer.MapGet("/account",(HttpContext c)=>profiles.Read(c.User.FindFirst("sub")!.Value));
        customer.MapPost("/account",(HttpContext c,Preferences input)=>profiles.Save(c.User.FindFirst("sub")!.Value,input));
        return app;
    }
}
