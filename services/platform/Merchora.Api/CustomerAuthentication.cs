using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace Merchora.Api;

internal static class CustomerAuthentication
{
    private const string Scheme="Customer";
    private const string Audience="merchora-customer-api";
    public static bool Register(IServiceCollection services,IConfiguration configuration)
    {
        var issuer=configuration["CustomerIdentity:Issuer"];
        if(issuer==null)return false;
        if(!Uri.TryCreate(issuer,UriKind.Absolute,out var uri) || uri.Scheme!="https" ||
            uri.IsLoopback || uri.HostNameType!=UriHostNameType.Dns || uri.UserInfo!="" ||
            uri.Query!="" || uri.Fragment!="" || issuer!=uri.AbsoluteUri ||
            !System.Text.RegularExpressions.Regex.IsMatch(uri.AbsolutePath,@"\A/realms/[A-Za-z0-9_-]+\z") ||
            issuer==configuration["Identity:Authority"]?.TrimEnd('/'))
            throw new InvalidOperationException("A dedicated canonical HTTPS Customer realm is required.");
        services.AddHttpClient("customer-metadata",client=>{
            client.Timeout=TimeSpan.FromSeconds(3);
            client.MaxResponseContentBufferSize=65536;
        }).ConfigurePrimaryHttpMessageHandler(()=>new HttpClientHandler{AllowAutoRedirect=false});
        services.AddSingleton(sp=>new CustomerMetadata(issuer,sp.GetRequiredService<IHttpClientFactory>()));
        services.AddHealthChecks().AddCheck<CustomerMetadata>("customer-identity",tags:["ready"],timeout:TimeSpan.FromSeconds(5));
        services.AddAuthentication().AddJwtBearer(Scheme,o=>{
            o.Authority=issuer;
            o.RequireHttpsMetadata=true;
            o.MapInboundClaims=false;
            o.IncludeErrorDetails=false;
            o.SaveToken=false;
            o.TokenValidationParameters=new TokenValidationParameters {
                ValidAlgorithms=[SecurityAlgorithms.RsaSha256],ValidateIssuerSigningKey=true,
                ValidateIssuer=true,ValidIssuer=issuer,ValidateLifetime=true,ClockSkew=TimeSpan.FromSeconds(15),
                ValidateAudience=true,ValidAudience=Audience,
                AudienceValidator=(values,_,_)=>values!=null && values.SequenceEqual([Audience])
            };
            o.Events.OnTokenValidated=c=>{
                var user=c.Principal!;
                if(!IdentityClaims.TryRead(user,out var identity) || identity.Issuer!=issuer ||
                    !user.FindAll("azp").Select(v=>v.Value).SequenceEqual(["merchora-customer-mobile"]) ||
                    !user.FindAll("typ").Select(v=>v.Value).SequenceEqual(["Bearer"]))
                    c.Fail("Invalid Customer credentials.");
                return Task.CompletedTask;
            };
        });
        services.AddOptions<JwtBearerOptions>(Scheme).Configure<CustomerMetadata>((options,metadata)=>
            options.ConfigurationManager=new ConfigurationManager<OpenIdConnectConfiguration>(
                issuer+"/.well-known/openid-configuration",new OpenIdConnectConfigurationRetriever(),metadata));
        services.AddAuthorization(o=>o.AddPolicy(Scheme,p=>p.AddAuthenticationSchemes(Scheme).RequireAuthenticatedUser()));
        return true;
    }

    public static void Map(WebApplication app)
    {
        app.MapGet("/api/customer/account",(HttpContext c)=>
            IdentityClaims.TryRead(c.User,out var id)?Results.Ok(new {id.Issuer,id.Subject}):Results.Forbid())
            .RequireAuthorization(Scheme).RequireRateLimiting("api");
    }
}
