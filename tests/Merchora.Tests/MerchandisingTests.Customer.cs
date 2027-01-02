using Merchora.Application;
using Merchora.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Merchora.Tests;

public sealed partial class MerchandisingTests
{
    [Fact]
    public async Task CustomerOwnershipSurvivesContextReplacementAndRejectsOtherPrincipals()
    {
        await using var f=new Fixture();
        var request=await PrepareRequest(f);
        CustomerStore Binding()=>new(ApiFactory.Tenant,ApiFactory.Store,new("test-issuer","member"));
        IdentityKey buyer=new("customer-issuer","alice");
        var key=Binding().Owner(buyer);
        Assert.Equal(8,key.Version);
        Assert.NotEqual(key,(Binding() with {Store=Guid.NewGuid()}).Owner(buyer));
        Assert.NotEqual(key,(Binding() with {Tenant=Guid.NewGuid()}).Owner(buyer));
        Assert.Throws<ArgumentException>(()=>Binding().Owner(Binding().Sponsor));
        static Studio Service(IServiceScope scope)=>Assert.IsType<Studio>(scope.ServiceProvider.GetRequiredService<IPreviewOrders>());
        using(var first=f.Factory.Services.CreateScope())
            Assert.Equal(SourceResult.Saved,await Binding().Submit(Service(first),buyer,request,default));
        using var second=f.Factory.Services.CreateScope();
        var studio=Service(second);
        var store=Binding();
        Assert.Equal(request.Id,Assert.Single((await store.History(studio,buyer,default))!.Orders).Id);
        Assert.Equal(SourceResult.Saved,await store.Submit(studio,buyer,request,default));
        foreach(var other in new IdentityKey[]{new("customer-issuer","Alice"),new("another","alice")})
        {
            Assert.Empty((await store.History(studio,other,default))!.Orders);
            Assert.Equal(SourceResult.Conflict,await store.Submit(studio,other,request,default));
            Assert.Equal(SourceResult.Missing,await store.Change(studio,other,new(request.Id,1,"cancel",true),default));
        }
        Assert.Equal(SourceResult.Missing,await store.Change(studio,buyer,new(request.Id,1,"reserve",true),default));
        Assert.Equal(SourceResult.Saved,await store.Change(studio,buyer,new(request.Id,1,"cancel",true),default));
        await f.Revoke();
        Assert.Null(await store.History(studio,buyer,default));
    }
}
