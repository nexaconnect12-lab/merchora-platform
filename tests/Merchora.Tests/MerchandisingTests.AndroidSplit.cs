using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Merchora.Application;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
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
        using var key=RSA.Create(2048);
        await using var f=Shopping(key,split:true);
        await SeedSecond(f);
        await using var g=new Fixture(f.Factory,SecondShop);
        await PrepareRequest(f);
        await PrepareRequest(g);
        using var buyer=Shopper(f,key,"alice");
        var builder=WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        await using var app=builder.Build();
        var placed=false;
        var paid=false;
        Guid first=default,second=default;
        var recovered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int checkouts=0,cancellations=0,charges=0;
        app.MapGet("/status",()=>paid?"paid":placed?"placed":"ready");
        app.MapGet("/placed",()=>{placed=true;return Results.Ok(new {ok=true});});
        app.MapGet("/paid",()=>{paid=true;return Results.Ok(new {ok=true});});
        async Task Step(Fixture shop,Guid id,int revision,string action)
        {
            var result=await shop.Post(shop.Root+"/catalog/rehearsals/decision",
                new OrderDecision(id,revision,action,true,Tracking:action=="ship"?"TEST-ANDROID":""));
            Assert.Equal(HttpStatusCode.OK,result);
        }
        app.MapGet("/accept-fixture",async ()=>{
            Assert.Equal(2,checkouts);
            await Step(f,first,1,"reserve");
            await Step(g,second,1,"reserve");
            return Results.Ok(new {ok=true});
        });
        var ledger=$"/api/commerce/simulation/{FirstShop.Tenant}/stores/{FirstShop.Store}/split-payments";
        app.MapGet("/adjust-fixture",async ()=>{
            Assert.Equal(1,charges);
            Assert.Equal(HttpStatusCode.OK,await f.Post(ledger,new SellerAdjustment(Guid.NewGuid(),first,3,"refund",2500,true)));
            await Step(f,first,4,"pack");
            await Step(f,first,5,"ship");
            await Step(f,first,6,"deliver");
            Assert.Equal(HttpStatusCode.OK,await f.Post(ledger,new SellerAdjustment(Guid.NewGuid(),first,7,"settle",7350,true)));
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
                else Interlocked.Increment(ref checkouts);
                request.Content=new StreamContent(http.Request.Body);
                request.Content.Headers.ContentType=new("application/json");
            }
            using var result=await buyer.SendAsync(request);
            if(path=="/api/customer/split" && result.IsSuccessStatusCode)
            {
                var rows=(await result.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orders");
                first=rows[0].GetProperty("id").GetGuid();
                second=rows[1].GetProperty("id").GetGuid();
            }
            return Results.Text(await result.Content.ReadAsStringAsync(),"application/json",statusCode:(int)result.StatusCode);
        }
        foreach(var route in new[]{"account","orders","split/catalog","split/{id:guid}"})
            app.MapGet("/api/customer/"+route,(Delegate)Forward);
        app.MapPost("/api/customer/split",(Delegate)Forward);
        app.MapPost("/api/customer/split/{id:guid}/charge",(Delegate)Forward);
        app.MapPost("/api/customer/split/{id:guid}/cancel",(Delegate)Forward);
        app.Urls.Add("http://127.0.0.1:15884");await app.StartAsync();
        await recovered.Task.WaitAsync(TimeSpan.FromMinutes(3));
        Assert.Equal(2,checkouts);
        Assert.Equal(1,charges);
        var report=await f.Client.GetFromJsonAsync<JsonElement>(ledger);
        Assert.True(report.GetProperty("matched").GetBoolean());
        Assert.Equal(7350,report.GetProperty("net").GetInt64());
        Assert.Equal(150,report.GetProperty("fee").GetInt64());
        Assert.Equal(1,cancellations);
        Assert.Equal(1,(await f.View()).Variants.Single().Available);
        Assert.Equal(2,(await g.View()).Variants.Single().Available);
        await app.StopAsync();
    }
}
