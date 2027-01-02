using System.Net;
using System.Net.Http.Json;
using Merchora.Application;
using Merchora.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Merchora.Tests;

public sealed class SourcingAvailabilityTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static SaveAvailability Sample() =>
        new(Guid.NewGuid(),1,1,1,0,"ready-stock","purchased","available",true,true);

    [Fact]
    public void OnlyFreshCheckedPurchasedReadyStockQualifiesForReview()
    {
        foreach(var mode in new[]{"ready-stock","pre-order","personal-shopper"})
        foreach(var status in new[]{"not-purchased","ordered","purchased","returned"})
        foreach(var availability in new[]{"unknown","available","unavailable"})
        {
            var command=Sample() with {Mode=mode,PurchaseStatus=status,Availability=availability,
                CheckedNow=availability!="unknown",PurchaseConfirmed=status=="purchased"};
            Assert.Equal(mode!="ready-stock" || availability!="available" || status=="purchased",command.Valid());
            Assert.False((command with {CheckedNow=!command.CheckedNow}).Valid());
            Assert.False((command with {PurchaseConfirmed=!command.PurchaseConfirmed}).Valid());
            var view=AvailabilityInfo.Evaluate(1,mode,status,availability,1000,false,1001);
            Assert.Equal(mode=="ready-stock" && status=="purchased" && availability=="available",view.EligibleForInventoryReview);
        }
        Assert.False((Sample() with { Mode="inventory" }).Valid());
        Assert.False((Sample() with { Availability="verified" }).Valid());
        Assert.False((Sample() with { PurchaseStatus="paid" }).Valid());
        Assert.False(AvailabilityInfo.Evaluate(1,"ready-stock","purchased","available",100,false,99).CheckCurrent);
        Assert.False(AvailabilityInfo.Evaluate(1,"ready-stock","purchased","available",null,false,100).CheckCurrent);
    }

    [Fact]
    public async Task ExplicitVerificationExpiresAndLosesAuthorityOnRelinkOrRevocation()
    {
        var clock=new Clock();
        await using var factory=new ApiFactory {SeedStore=true};
        await using var host=factory.WithWebHostBuilder(b=>b.ConfigureTestServices(s=>s.AddSingleton<TimeProvider>(clock)));
        using var client=host.CreateClient();
        var draft=$"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/drafts/{Guid.NewGuid()}";
        var source=draft+"/sourcing";
        var path=source+"/availability";
        var input=Sample();
        var shop=new SaveShop(input.ShopId,0,"Outlet","","TH","THB");
        var link=new SaveSource(shop.Id,1,1,0,"BKK","Private");
        async Task<HttpStatusCode> Post(string url,object value) => (await client.PostAsJsonAsync(url,value)).StatusCode;
        async Task<AvailabilityInfo> Read() => (await client.GetFromJsonAsync<AvailabilityView>(path))!.Configuration!;

        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,await Post(path,input));
        client.DefaultRequestHeaders.Add("X-Test-Identity","member");
        (await client.PutAsJsonAsync(draft,new SaveDraft(0,"Cup",true,false,new byte[256*256*3],
            [new("brand","Harbor",true)]))).EnsureSuccessStatusCode();
        var before=await client.GetStringAsync(draft);
        Assert.Equal(HttpStatusCode.NotFound,await Post(path,input));
        Assert.Equal(HttpStatusCode.OK,await Post(source+"/shops",shop));
        Assert.Equal(HttpStatusCode.OK,await Post(source,link));
        var sourceBefore=await client.GetStringAsync(source);
        Assert.Null((await client.GetFromJsonAsync<AvailabilityView>(path))!.Configuration);
        Assert.Equal(HttpStatusCode.BadRequest,await Post(path,new {input.ShopId,input.ShopRevision,input.SourceRevision,
            input.DraftRevision,input.ExpectedRevision,input.Mode,input.PurchaseStatus,input.Availability,input.CheckedNow,
            input.PurchaseConfirmed,ConfirmedInventory=true}));
        Assert.Equal(HttpStatusCode.BadRequest,await Post(path,input with { CheckedNow=false }));
        Assert.Equal(HttpStatusCode.BadRequest,await Post(path,input with { PurchaseStatus="ordered",PurchaseConfirmed=false }));
        foreach(var stale in new[]{input with { ShopRevision=2 },input with { DraftRevision=2 },
            input with { SourceRevision=2 },input with { ShopId=Guid.NewGuid() }})
            Assert.Equal(HttpStatusCode.Conflict,await Post(path,stale));

        var now=clock.Now.ToUnixTimeSeconds();
        var response=await client.PostAsJsonAsync(path,input);
        response.EnsureSuccessStatusCode();
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.True((await client.GetAsync(path)).Headers.CacheControl!.NoStore);
        Assert.True((await Read()).EligibleForInventoryReview);
        Assert.Equal(now,(await Read()).LastCheckedAt);
        Assert.Equal(now+86400,(await Read()).ExpiresAt);
        Assert.Equal(HttpStatusCode.Conflict,await Post(path,input));
        clock.Now=clock.Now.AddSeconds(86399);
        Assert.True((await Read()).CheckCurrent);
        clock.Now=clock.Now.AddSeconds(1);
        var expired=await Read();
        Assert.False(expired.EligibleForInventoryReview);
        Assert.Equal("unknown",expired.Availability);
        Assert.Equal(now,expired.LastCheckedAt);
        Assert.Equal(HttpStatusCode.OK,await Post(path,input with { ExpectedRevision=1 }));
        Assert.True((await Read()).EligibleForInventoryReview);
        Assert.Equal(before,await client.GetStringAsync(draft));
        Assert.Equal(sourceBefore,await client.GetStringAsync(source));
        Assert.Equal(HttpStatusCode.OK,await Post(source+"/shops",shop with { ExpectedRevision=1,Branch="North" }));
        Assert.True((await Read()).ContextChanged);
        Assert.False((await Read()).CheckCurrent);
        Assert.Equal(HttpStatusCode.Conflict,await Post(path,input with { ExpectedRevision=2 }));
        var second=Guid.NewGuid();
        Assert.Equal(HttpStatusCode.OK,await Post(source+"/shops",shop with {Id=second,Name="Other"}));
        Assert.Equal(HttpStatusCode.OK,await Post(source,link with {ShopId=second,ExpectedRevision=1}));
        Assert.Null((await client.GetFromJsonAsync<AvailabilityView>(path))!.Configuration);
        Assert.Equal(HttpStatusCode.OK,await Post(source,link with {ShopRevision=2,ExpectedRevision=2}));
        Assert.False((await Read()).EligibleForInventoryReview);
        var updated=input with {SourceRevision=3,ShopRevision=2,ExpectedRevision=2};
        Assert.Equal(HttpStatusCode.OK,await Post(path,updated with {Mode="personal-shopper"}));
        Assert.True((await Read()).CheckCurrent);
        Assert.False((await Read()).EligibleForInventoryReview);
        Assert.Equal(HttpStatusCode.OK,await Post(path,updated with {ExpectedRevision=3,Mode="pre-order",
            Availability="unknown",PurchaseStatus="returned",PurchaseConfirmed=false,CheckedNow=false}));
        Assert.False((await Read()).CheckCurrent);
        Assert.Equal(now+86400,(await Read()).LastCheckedAt);

        foreach(var key in new[]{ApiFactory.Tenant,ApiFactory.Store})
        {
            var denied=path.Replace(key.ToString(),Guid.NewGuid().ToString());
            Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(denied)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,await Post(denied,input));
        }
        using var scope=host.Services.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        (await db.StoreMembers.SingleAsync()).CanEditProducts=false;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,await Post(path,input));
    }
}
