using System.Net;
using System.Net.Http.Json;
using Merchora.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Xunit;

namespace Merchora.Tests;

public sealed partial class CommercialTests
{
    [Fact]
    public async Task PrivateSimulationRequiresExplicitModeOwnerAndConfirmation()
    {
        var root="/api/commerce/simulation/"+ApiFactory.Tenant;
        await using var disabled=new ApiFactory();
        using var baseline=disabled.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound,(await baseline.GetAsync(root+"/billing")).StatusCode);
        await using var f=new ApiFactory{SeedStore=true};
        await using var enabled=f.WithWebHostBuilder(b=>b.UseSetting("Commerce:Mode","PrivateSimulation"));
        using var client=enabled.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync(root+"/billing")).StatusCode);
        client.DefaultRequestHeaders.Add("X-Test-Identity","member");
        var operation=Guid.NewGuid();
        var input=new {operation,confirmed=true,input=0};
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync(root+"/trial",input with {confirmed=false})).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync(root+"/trial",new {operation,confirmed=true,input=0,price=1})).StatusCode);
        var trial=await client.PostAsJsonAsync(root+"/trial",input);
        Assert.Equal(HttpStatusCode.OK,trial.StatusCode);
        Assert.True(trial.Headers.CacheControl?.NoStore);
        Assert.Equal(await trial.Content.ReadAsStringAsync(),await (await client.PostAsJsonAsync(root+"/trial",input)).Content.ReadAsStringAsync());
        var hold=Guid.NewGuid();
        Assert.Equal(HttpStatusCode.OK,(await client.PostAsJsonAsync(root+"/hold",new {operation=hold,confirmed=true,input=operation})).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await client.PostAsJsonAsync(root+"/consume",new {operation=Guid.NewGuid(),confirmed=true,input=hold})).StatusCode);
        Assert.Equal(9,(await client.GetFromJsonAsync<BillingView>(root+"/billing"))!.Available);
        var store=root+"/stores/"+ApiFactory.Store;
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync(store+"/history")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(root+"/stores/"+Guid.NewGuid()+"/history")).StatusCode);
        client.DefaultRequestHeaders.Remove("X-Test-Identity");
        client.DefaultRequestHeaders.Add("X-Test-Identity","stranger");
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(root+"/billing")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await client.PostAsJsonAsync(root+"/trial",input)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(store+"/history")).StatusCode);
    }
}
