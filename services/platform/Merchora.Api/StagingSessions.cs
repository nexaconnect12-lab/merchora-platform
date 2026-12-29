using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Merchora.Api;

// Opt-in only for the isolated Docker deployment. Local JWT validation always runs first.
internal static class StagingSessions
{
    public static void Register(WebApplicationBuilder builder)
    {
        var config=builder.Configuration;
        if(config["StagingSessions:Mode"]==null)return;
        if(!builder.Environment.IsStaging() || config["StagingSessions:Mode"]!="Online" ||
            config["Commerce:Mode"]!="PrivateSimulation")
            throw new InvalidOperationException("Invalid staging session profile.");
        builder.Services.AddHttpClient("stage-session",client=>{
            client.Timeout=TimeSpan.FromSeconds(4);
            client.MaxResponseContentBufferSize=65536;
        }).ConfigurePrimaryHttpMessageHandler(()=>new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false});
        var purpose=config["StagingSessions:Purpose"];
        if(purpose is not ("seller" or "customer"))
            throw new InvalidOperationException("Expected a dedicated staging service.");
        Bind("seller",JwtBearerDefaults.AuthenticationScheme,"Identity:Authority","merchora-api");
        Bind("customer","Customer","CustomerIdentity:Issuer","merchora-customer-api");

        void Bind(string role,string scheme,string setting,string clientId)
        {
            if(role!=purpose)
            {
                builder.Services.PostConfigure<JwtBearerOptions>(scheme,options=>
                    options.Events.OnMessageReceived=context=>{
                        context.NoResult();
                        return Task.CompletedTask;
                    });
                return;
            }
            var issuer="https://stage.merchora.invalid/realms/"+role;
            var secret=config["StagingSessions:Secret"];
            if(config[setting]!=issuer || secret is not {Length:48})
                throw new InvalidOperationException("Missing isolated realm binding.");
            builder.Services.PostConfigure<JwtBearerOptions>(scheme,options=>{
                var validate=options.Events.OnTokenValidated;
                options.Events.OnTokenValidated=async context=>{
                    await validate(context);
                    if(context.Result!=null)return;
                    var clients=context.Principal?.FindAll("azp").Select(c=>c.Value).ToArray();
                    if(context.SecurityToken is JsonWebToken jwt && jwt.Issuer==issuer && clients is [var clientName] &&
                        (clientName=="merchora-"+role+"-mobile" ||
                         role=="seller" && config["StagingSessions:Web"]=="Enabled" && clientName=="merchora-seller-web"))
                    {
                        try
                        {
                            using var client=context.HttpContext.RequestServices.GetRequiredService<IHttpClientFactory>()
                                .CreateClient("stage-session");
                            using var body=new FormUrlEncodedContent(new Dictionary<string,string>{
                                ["token"]=jwt.EncodedToken,["client_id"]=clientId,["client_secret"]=secret});
                            var ct=context.HttpContext.RequestAborted;
                            using var response=await client.PostAsync(issuer+"/protocol/openid-connect/token/introspect",body,ct);
                            if(response.IsSuccessStatusCode)
                            {
                                using var data=JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
                                var root=data.RootElement;
                                if(root.ValueKind==JsonValueKind.Object && root.TryGetProperty("active",out var active) &&
                                    active.ValueKind==JsonValueKind.True && root.TryGetProperty("sub",out var sub) &&
                                    sub.ValueKind==JsonValueKind.String && sub.GetString()==jwt.Subject &&
                                    root.TryGetProperty("jti",out var id) && id.ValueKind==JsonValueKind.String &&
                                    id.GetString()==jwt.Id)return;
                            }
                        }
                        catch(Exception e) when(e is HttpRequestException or OperationCanceledException or JsonException) { }
                    }
                    context.Fail("Session unavailable.");
                };
            });
        }
    }
}
