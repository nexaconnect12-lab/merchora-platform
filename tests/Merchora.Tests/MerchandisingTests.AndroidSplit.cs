using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Merchora.Application;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Microsoft.IdentityModel.JsonWebTokens;
using Xunit;

namespace Merchora.Tests;

public sealed partial class MerchandisingTests
{
    private sealed class AndroidSplitFactAttribute:FactAttribute
    {
        public AndroidSplitFactAttribute()
        {
            if(Environment.GetEnvironmentVariable("MERCHORA_SPLIT_ANDROID")!="1")
                Skip="Opt in with scripts/test-android-split.ps1";
        }
    }

    [AndroidSplitFact]
    public async Task AndroidSplitFixture()
    {
        Assert.Equal("1",Environment.GetEnvironmentVariable("MERCHORA_LIVE_TESTS"));
        var stack=new Live.LiveStack();
        await stack.InitializeAsync();
        try { await UnifiedCommerce(stack); }
        finally { await stack.DisposeAsync(); }
    }

    private static async Task UnifiedCommerce(Live.LiveStack stack)
    {
        using var key=RSA.Create(2048);
        using var signing=RSA.Create(2048);
        var signer=new RsaSecurityKey(signing){KeyId="seller"};
        var verification=new RsaSecurityKey(signing.ExportParameters(false)){KeyId="seller"};
        Fixture Open()=>Shopping(key,stack:stack,split:true,signer:verification);
        string Credential(string subject)=>new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor{
            Issuer="test-issuer",Audience="merchora-api",Expires=DateTime.UtcNow.AddMinutes(5),
            Claims=new Dictionary<string,object>{{"sub",subject}},
            SigningCredentials=new SigningCredentials(signer,SecurityAlgorithms.RsaSha256)
        });
        await using var f=Shopping(key,stack:stack,split:true);
        await SeedSecond(f);
        await using var g=new Fixture(f.Factory,SecondShop);
        await PrepareRequest(f);
        await PrepareRequest(g);
        // Setup and browser actions use the same synthetic seller. Let setup leave
        // the 60-request window before the browser starts its multi-page workflow.
        var setupWindow=Task.Delay(TimeSpan.FromSeconds(62));
        await using var seller=Open();
        await using var customer=Open();
        await using var replacement=Open();
        using var buyer=Shopper(customer,key,"alice");
        var customerToken=buyer.DefaultRequestHeaders.Authorization!.Parameter!;
        var sellerToken=Credential("member");
        seller.Client.DefaultRequestHeaders.Authorization=new("Bearer",sellerToken);
        using var partner=seller.Factory.CreateClient();
        partner.DefaultRequestHeaders.Authorization=new("Bearer",Credential("second"));
        var active=customer.Client;
        var sibling=$"/api/commerce/simulation/{SecondShop.Tenant}/stores/{SecondShop.Store}/split-payments";
        SellerAdjustment settlement=null!;
        var buyerSecret=Environment.GetEnvironmentVariable("MERCHORA_BUYER_FIXTURE");
        Assert.True(Guid.TryParse(buyerSecret,out _));
        var builder=WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        await using var app=builder.Build();
        var placed=false;
        var paid=false;
        Guid first=default,second=default;
        var recovered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int checkouts=0,cancellations=0,charges=0,returns=0;
        var secret=Environment.GetEnvironmentVariable("MERCHORA_SELLER_FIXTURE");
        Assert.True(Guid.TryParse(secret,out _));
        var shipping=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var delivered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var refunded=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        bool Seller(HttpContext c)=>c.Request.Headers.Authorization=="Bearer "+secret;
        Assert.NotEqual(secret,buyerSecret);
        app.Use(async (context,next)=>{
            var path=context.Request.Path;
            if(!path.StartsWithSegments("/api") && path!="/status" && !path.StartsWithSegments("/seller-fixture"))
            {
                var expected=path=="/customer-session"?buyerSecret:customerToken;
                if(context.Request.Headers.Authorization!="Bearer "+expected){
                    context.Response.StatusCode=401;
                    return;
                }
            }
            await next();
        });
        app.MapGet("/customer-session",()=>Results.Ok(new {token=customerToken}));
        app.MapGet("/status",()=>paid?"paid":shipping.Task.IsCompleted?"shipping":placed?"placed":"ready");
        app.MapGet("/placed",async ()=>{
            if(placed)return Results.Conflict();
            await customer.Factory.DisposeAsync();
            active=replacement.Client;
            placed=true;return Results.Ok(new {ok=true});});
        app.MapGet("/paid",()=>{paid=true;return Results.Ok(new {ok=true});});
        async Task Step(Fixture shop,Guid id,int revision,string action)
        {
            using var response=await (shop==f?seller.Client:partner).PostAsJsonAsync(shop.Root+"/catalog/rehearsals/decision",
                new OrderDecision(id,revision,action,true,Tracking:action=="ship"?"TEST-SIBLING":""));
            Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        }
        app.MapGet("/accept-fixture",async ()=>{
            Assert.Equal(2,checkouts);
            await Step(f,first,1,"reserve");
            await Step(g,second,1,"reserve");
            return Results.Ok(new {ok=true});
        });
        var ledger=$"/api/commerce/simulation/{FirstShop.Tenant}/stores/{FirstShop.Store}/split-payments";
        app.MapGet("/seller-fixture",(HttpContext c)=>Seller(c)?Results.Ok(new {
            accessToken=sellerToken,tenant=FirstShop.Tenant,store=FirstShop.Store,child=first,returns
        }):Results.NotFound());
        app.MapPost("/seller-fixture/{phase}",(HttpContext c,string phase)=>{
            if(!Seller(c))return Results.NotFound();
            if(phase=="delivered")delivered.TrySetResult();
            else if(phase=="refunded")refunded.TrySetResult();
            else return Results.BadRequest();
            return Results.Ok();
        });
        async Task<IResult> SellerApi(HttpContext c)
        {
            using var message=new HttpRequestMessage(new HttpMethod(c.Request.Method),c.Request.Path.Value!);
            if(c.Request.Method=="POST")
                message.Content=new StringContent(await new StreamReader(c.Request.Body).ReadToEndAsync(),
                    System.Text.Encoding.UTF8,"application/json");
            message.Headers.TryAddWithoutValidation("Authorization",c.Request.Headers.Authorization.ToString());
            using var response=await seller.Client.SendAsync(message);
            return Results.Text(await response.Content.ReadAsStringAsync(),"application/json",statusCode:(int)response.StatusCode);
        }
        var alerts=ledger.Replace("/split-payments","/alerts");
        foreach(var days in new[]{7,30})
            app.MapGet(ledger.Replace("split-payments","analytics/"+days),(Delegate)SellerApi);
        app.MapGet(alerts,(Delegate)SellerApi);
        app.MapPost(alerts,(Delegate)SellerApi);
        var catalog=f.Root+"/catalog/";
        foreach(var path in new[]{ledger,catalog+"rehearsals"})app.MapGet(path,(Delegate)SellerApi);
        foreach(var path in new[]{ledger,catalog+"preview",catalog+"rehearsals/decision"})app.MapPost(path,(Delegate)SellerApi);
        app.MapGet("/adjust-fixture",async ()=>{
            Assert.Equal(1,charges);
            await Step(g,second,3,"pack");
            await Step(g,second,4,"ship");
            await Step(g,second,5,"deliver");
            settlement=new SellerAdjustment(Guid.NewGuid(),second,6,"settle",9800,true);
            Assert.Equal(HttpStatusCode.OK,(await partner.PostAsJsonAsync(sibling,settlement)).StatusCode);
            await setupWindow;
            shipping.TrySetResult();
            await delivered.Task.WaitAsync(TimeSpan.FromSeconds(90));
            return Results.Ok(new {ok=true});
        });
        app.MapGet("/return-fixture",async ()=>{
            await refunded.Task.WaitAsync(TimeSpan.FromSeconds(60));
            return Results.Ok(new {ok=true});
        });
        app.MapGet("/recovered",()=>{
            if(placed && paid)recovered.TrySetResult();
            return Results.Ok(new {ok=true});
        });
        async Task<IResult> Forward(HttpContext http)
        {
            var path=http.Request.Path.Value!;
            using var request=new HttpRequestMessage(new HttpMethod(http.Request.Method),path);
            if(http.Request.Method=="POST")
            {
                if(path.EndsWith("/cancel",StringComparison.Ordinal))Interlocked.Increment(ref cancellations);
                else if(path.EndsWith("/charge",StringComparison.Ordinal))Interlocked.Increment(ref charges);
                else if(path.EndsWith("/return",StringComparison.Ordinal))Interlocked.Increment(ref returns);
                else if(path=="/api/customer/split")Interlocked.Increment(ref checkouts);
                request.Content=new StreamContent(http.Request.Body);
                request.Content.Headers.ContentType=new("application/json");
            }
            request.Headers.TryAddWithoutValidation("Authorization",http.Request.Headers.Authorization.ToString());
            using var result=await active.SendAsync(request);
            if(path=="/api/customer/split" && result.IsSuccessStatusCode)
            {
                var rows=(await result.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orders");
                first=rows[0].GetProperty("id").GetGuid();
                second=rows[1].GetProperty("id").GetGuid();
            }
            return Results.Text(await result.Content.ReadAsStringAsync(),"application/json",statusCode:(int)result.StatusCode);
        }
        foreach(var route in new[]{"account","orders","activity","activity/{key}","split/catalog","split/{id:guid}"})
            app.MapGet("/api/customer/"+route,(Delegate)Forward);
        app.MapPost("/api/customer/activity/read",(Delegate)Forward);
        app.MapPost("/api/customer/split",(Delegate)Forward);
        app.MapPost("/api/customer/split/{id:guid}/return",(Delegate)Forward);
        app.MapPost("/api/customer/split/{id:guid}/charge",(Delegate)Forward);
        app.MapPost("/api/customer/split/{id:guid}/cancel",(Delegate)Forward);
        Assert.Equal(HttpStatusCode.Unauthorized,(await customer.Client.GetAsync(ledger)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await buyer.GetAsync(ledger)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await seller.Client.GetAsync("/api/customer/orders")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await partner.GetAsync(ledger)).StatusCode);
        app.Urls.Add("http://127.0.0.1:15884");await app.StartAsync();
        await recovered.Task.WaitAsync(TimeSpan.FromMinutes(3));
        Assert.Equal(2,checkouts);
        Assert.Equal(1,charges);
        await seller.Factory.DisposeAsync();
        await using var restart=Open();
        restart.Client.DefaultRequestHeaders.Authorization=new("Bearer",sellerToken);
        using var resumed=Shopper(restart,key,"alice");
        var report=await restart.Client.GetFromJsonAsync<JsonElement>(ledger);
        Assert.True(report.GetProperty("matched").GetBoolean());
        Assert.Equal(1,returns);
        Assert.Equal(10000,report.GetProperty("refunded").GetInt64());
        Assert.Equal(0,report.GetProperty("net").GetInt64());
        Assert.Equal(0,report.GetProperty("fee").GetInt64());
        Assert.Equal(1,cancellations);
        var feed=await resumed.GetFromJsonAsync<Feed>("/api/customer/activity");
        Assert.True(feed!.Notices.Single(n=>n.OrderId==first).Seen);
        Assert.False(feed.Notices.Single(n=>n.OrderId==second).Seen);
        var sellerFeed=await restart.Client.GetFromJsonAsync<Feed>(alerts);
        Assert.Equal(3,sellerFeed!.Notices.Single(n=>n.OrderId==first).Unread);
        using var peer=restart.Factory.CreateClient();
        peer.DefaultRequestHeaders.Authorization=new("Bearer",Credential("second"));
        Assert.Equal(HttpStatusCode.NotFound,(await restart.Client.GetAsync(sibling)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await peer.PostAsJsonAsync(sibling,settlement)).StatusCode);
        var settled=await peer.GetFromJsonAsync<JsonElement>(sibling);
        Assert.True(settled.GetProperty("matched").GetBoolean());
        Assert.Equal(9800,settled.GetProperty("net").GetInt64());
        Assert.Equal(200,settled.GetProperty("fee").GetInt64());
        Assert.Equal(0,settled.GetProperty("pending").GetInt64());
        Assert.Equal(0,settled.GetProperty("refunded").GetInt64());
        Assert.Equal(1,(await restart.Client.GetFromJsonAsync<MerchandisingView>(f.Path))!.Variants.Single().Available);
        Assert.Equal(2,(await peer.GetFromJsonAsync<MerchandisingView>(g.Path))!.Variants.Single().Available);
        await app.StopAsync();
    }
}
