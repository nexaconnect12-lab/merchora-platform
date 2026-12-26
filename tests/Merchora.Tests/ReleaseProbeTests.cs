using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Merchora.Application;
using Xunit;
using Xunit.Abstractions;

namespace Merchora.Tests;

public sealed partial class MerchandisingTests
{
    public sealed class ReleaseProbe(ITestOutputHelper output)
    {
        [Fact]
        public async Task PrivateCatalogRespectsAuthorityAcrossRepeatedReads()
        {
            await using var f=new Fixture();
            var request=await PrepareRequest(f);
            var route=f.Root+"/catalog/preview";
            async Task Verify(HttpClient client,string path,HttpStatusCode expected)
            {
                using var reply=await client.PostAsJsonAsync(path,new ShopQuery(1));
                Assert.Equal(expected,reply.StatusCode);
                if(expected==HttpStatusCode.OK)
                {
                    var window=await reply.Content.ReadFromJsonAsync<ShopWindow>();
                    Assert.Equal(request.Lines.Single().Product,Assert.Single(window!.Items).Id);
                }
                else
                {
                    var denial=await reply.Content.ReadAsStringAsync();
                    Assert.DoesNotContain(request.Lines.Single().Product.ToString(),denial);
                    Assert.DoesNotContain("Cotton",denial);
                }
            }
            using var stranger=f.Factory.CreateClient();
            await Verify(stranger,route,HttpStatusCode.Unauthorized);
            stranger.DefaultRequestHeaders.Add("X-Test-Identity","stranger");
            await Verify(stranger,route,HttpStatusCode.NotFound);
            await Verify(f.Client,route.Replace(ApiFactory.Tenant.ToString(),Guid.NewGuid().ToString()),HttpStatusCode.NotFound);
            await Verify(f.Client,route,HttpStatusCode.OK);
            var samples=new List<double>();
            for(var i=0;i<20;i++)
            {
                var start=Stopwatch.GetTimestamp();
                await Verify(f.Client,route,HttpStatusCode.OK);
                samples.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            }
            samples.Sort();
            output.WriteLine("Release probe n=20 p50={0:F2} p95={1:F2} max={2:F2} ms",samples[9],samples[18],samples[^1]);
            await f.Revoke();
            await Verify(f.Client,route,HttpStatusCode.NotFound);
            Assert.True(samples[18]<2000,"Local catalog smoke threshold exceeded.");
        }
    }
}
