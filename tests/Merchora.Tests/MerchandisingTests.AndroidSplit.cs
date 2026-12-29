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
        var recovered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int checkouts=0,cancellations=0;
        app.MapGet("/status",()=>placed?"placed":"ready");
        app.MapGet("/placed",()=>{placed=true;return Results.Ok(new {ok=true});});
        app.MapGet("/recovered",()=>{
            if(placed)recovered.TrySetResult();
            return Results.Ok(new {ok=true});
        });
        async Task<IResult> Forward(HttpContext http)
        {
            var path=http.Request.Path.Value!;
            using var request=new HttpRequestMessage(new HttpMethod(http.Request.Method),path);
            if(http.Request.Method=="POST")
            {
                if(path.EndsWith("/cancel",StringComparison.Ordinal))Interlocked.Increment(ref cancellations);
                else Interlocked.Increment(ref checkouts);
                request.Content=new StreamContent(http.Request.Body);
                request.Content.Headers.ContentType=new("application/json");
            }
            using var result=await buyer.SendAsync(request);
            return Results.Text(await result.Content.ReadAsStringAsync(),"application/json",statusCode:(int)result.StatusCode);
        }
        foreach(var route in new[]{"account","orders","split/catalog","split/{id:guid}"})
            app.MapGet("/api/customer/"+route,(Delegate)Forward);
        app.MapPost("/api/customer/split",(Delegate)Forward);
        app.MapPost("/api/customer/split/{id:guid}/cancel",(Delegate)Forward);
        app.Urls.Add("http://127.0.0.1:15884");await app.StartAsync();
        await recovered.Task.WaitAsync(TimeSpan.FromMinutes(3));
        Assert.Equal(1,checkouts);
        Assert.Equal(1,cancellations);
        Assert.Equal(2,(await f.View()).Variants.Single().Available);
        Assert.Equal(3,(await g.View()).Variants.Single().Available);
        await app.StopAsync();
    }
}
