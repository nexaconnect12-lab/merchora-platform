using System.Diagnostics;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Merchora.Application;
using Xunit;

namespace Merchora.Tests;

public sealed partial class MerchandisingTests
{
    internal static async Task VerifyLoad(Live.LiveStack stack)
    {
        const string route="/api/customer/split";
        using var key=RSA.Create(2048);
        var samples=new System.Collections.Concurrent.ConcurrentBag<(bool Write,double Ms)>();
        var timer=new Stopwatch();
        var first=Guid.NewGuid();
        object replay=null!;
        string left,right;
        await using(var f=Shopping(key,stack:stack,split:true))
        {
            await SeedSecond(f);
            await using var g=new Fixture(f.Factory,SecondShop);
            left=f.Path;
            right=g.Path;
            await PrepareRequest(f,units:12);
            await PrepareRequest(g,units:12);
            using var alice=Shopper(f,key,"alice");
            using var bob=Shopper(f,key,"bob");
            async Task Run(HttpClient buyer,Guid start)
            {
                var catalog=await buyer.GetFromJsonAsync<JsonElement>(route+"/catalog");
                var stores=catalog.EnumerateArray().Select(s=>{
                    var v=s.GetProperty("products")[0].GetProperty("options")[0];
                    return new[]{new {id=v.GetProperty("id").GetString(),quantity=1,cents=v.GetProperty("cents").GetInt64()}};
                }).ToArray();
                async Task<JsonElement> Send(string path,object? body=null)
                {
                    var clock=Stopwatch.StartNew();
                    using var response=body==null?await buyer.GetAsync(path):await buyer.PostAsJsonAsync(path,body);
                    response.EnsureSuccessStatusCode();
                    var result=await response.Content.ReadFromJsonAsync<JsonElement>();
                    samples.Add((body!=null,clock.Elapsed.TotalMilliseconds));
                    return result;
                }
                for(int i=0;i<4;i++)
                {
                    var id=i==0?start:Guid.NewGuid();
                    var purchase=new {id,address="Demo home",stores,confirmed=true};
                    if(id==first) replay=purchase;
                    await Send(route,purchase);
                    var path=route+"/"+id;
                    var child=(await Send(path)).GetProperty("orders")[1].GetProperty("id").GetGuid();
                    await Send("/api/customer/activity");
                    await Send("/api/customer/orders");
                    await Send(route+"/catalog");
                    await Send(path+"/cancel",new {child,revision=1,confirmed=true});
                    Assert.True((await Send(path)).GetProperty("partialCancellation").GetBoolean());
                    await Send("/api/customer/activity");
                    await Send("/api/customer/orders");
                    await Send(route+"/catalog");
                }
            }
            timer.Start();
            await Task.WhenAll(Run(alice,first),Run(bob,Guid.NewGuid()));
            timer.Stop();
        }
        var restart=Stopwatch.StartNew();
        await using var fresh=Shopping(key,stack:stack,split:true);
        using var retry=Shopper(fresh,key,"alice");
        using var recovered=await retry.PostAsJsonAsync(route,replay);
        recovered.EnsureSuccessStatusCode();
        var rows=(await recovered.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orders");
        Assert.Equal("Requested",rows[0].GetProperty("status").GetString());
        Assert.Equal("Cancelled",rows[1].GetProperty("status").GetString());
        restart.Stop();
        await using var sibling=new Fixture(fresh.Factory,SecondShop);
        fresh.Client.DefaultRequestHeaders.Add("X-Test-Identity",FirstShop.Sponsor.Subject);
        sibling.Client.DefaultRequestHeaders.Add("X-Test-Identity",SecondShop.Sponsor.Subject);
        Assert.Equal(4,(await fresh.Client.GetFromJsonAsync<MerchandisingView>(left))!.Variants.Single().Available);
        Assert.Equal(12,(await sibling.Client.GetFromJsonAsync<MerchandisingView>(right))!.Variants.Single().Available);
        Assert.Equal(80,samples.Count);
        Assert.Equal(16,samples.Count(x=>x.Write));
        var times=samples.Select(x=>x.Ms).Order().ToArray();
        var report=new {reads=64,writes=16,errors=0,p50Ms=times[39],p95Ms=times[75],maxMs=times[^1],
            requestsPerSecond=80/timer.Elapsed.TotalSeconds,reopenAndReplayMs=restart.Elapsed.TotalMilliseconds};
        Assert.True(report.p95Ms<=500,JsonSerializer.Serialize(report));
        if(Guid.TryParseExact(Environment.GetEnvironmentVariable("MERCHORA_SHOPPING_CONTRACT"),"N",out var run))
        {
            var path=Path.Combine(Path.GetTempPath(),$"merchora-load-{run:N}.json");
            await using var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            await JsonSerializer.SerializeAsync(output,report);
        }
    }
}
