using Merchora.Application;
using Merchora.Application.Rehearsal;
using Xunit;

namespace Merchora.Tests;

public sealed partial class CommercialTests
{
    [Fact]
    public async Task SyncIsAtomicAndIgnoresDelayedOrUnverifiedCounts()
    {
        var box=new CommercialSandbox(Scope);
        foreach(var channel in new[]{"shopee","tiktok"})
            Assert.NotNull(box.Stage(Scope,Guid.NewGuid(),Product,Listing(channel),Binding));
        var variant=Guid.NewGuid();
        ShopItem Item(int? n)=>new(Product,Guid.Empty,1,3,"Bag","Cotton","Demo","Bag","M","ready-stock",1,
            [new(variant,"M","Navy","100","THB",n)]);
        Assert.Null(box.Synchronize(Scope,Guid.NewGuid(),Item(null),1));
        Assert.Null(box.Synchronize(Other,Guid.NewGuid(),Item(3),1));
        var item=Item(3);
        var results=await Task.WhenAll(Enumerable.Range(0,8).Select(_=>Task.Run(()=>
            box.Synchronize(Scope,Guid.NewGuid(),item,1))));
        Assert.Single(results,r=>r!=null);
        Assert.NotNull(box.Synchronize(Scope,Guid.NewGuid(),Item(0),3));
        Assert.Null(box.Synchronize(Scope,Guid.NewGuid(),Item(2),2));
        foreach(var channel in new[]{"shopee","tiktok"})
            Assert.Equal(0,box.Stock(Scope,channel,Product)!.Levels.Single().Available);
        var changed=Listing() with {Revision=4};
        changed.Preview.Options[0]=new("L","Navy","THB","100");
        Assert.NotNull(box.Stage(Scope,Guid.NewGuid(),Product,changed,Binding));
        Assert.Null(box.Stock(Scope,"shopee",Product));
        Assert.Null(box.Synchronize(Scope,Guid.NewGuid(),Item(3),4));
        Assert.Equal(3,box.Stock(Scope,"tiktok",Product)!.Version);
    }
}
