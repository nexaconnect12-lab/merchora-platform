using Merchora.Application;
using Merchora.Application.Rehearsal;
using Xunit;

namespace Merchora.Tests;

public sealed partial class CommercialTests
{
    private static readonly StoreScope Scope=new(Guid.NewGuid(),Guid.NewGuid());
    private static readonly StoreScope Other=new(Guid.NewGuid(),Scope.Store);
    private static readonly Guid Product=Guid.NewGuid();
    private static readonly string Binding=new('a',64);
    private static ListingView Listing(string channel="shopee")=>new(channel,3,"Approved privately",false,Binding,null,
        new("Bag","Cotton",1,"ready-stock",[new("M","Navy","THB","100.00")]));

    [Theory]
    [InlineData("shopee")]
    [InlineData("lazada")]
    [InlineData("tiktok")]
    public void StageOnlyCurrentApprovedSnapshots(string channel)
    {
        var box=new CommercialSandbox(Scope);
        var id=Guid.NewGuid();
        var item=Listing(channel);
        var result=box.Stage(Scope,id,Product,item,Binding);
        Assert.NotNull(result);
        Assert.Equal(result,box.Stage(Scope,id,Product,item,Binding));
        Assert.Null(box.Stage(Other,id,Product,item,Binding));
        Assert.Null(box.Draft(Other,channel,Product));
        Assert.Null(box.Stage(Scope,id,Product,item with {Revision=4},Binding));
        Assert.Null(box.Stage(Scope,Guid.NewGuid(),Product,item with {Revision=4,Stale=true},Binding));
        Assert.Null(box.Stage(Scope,Guid.NewGuid(),Product,item with {Revision=4,Status="Draft"},Binding));
        Assert.Null(box.Stage(Scope,Guid.NewGuid(),Product,item with {Revision=4},"wrong"));
        Assert.Null(box.Stage(Scope,Guid.NewGuid(),Product,Listing("store"),Binding));
        item.Preview.Options[0]=new("L","Red","THB","1");
        Assert.Equal("M",box.Draft(Scope,channel,Product)!.Options.Single().Size);
        Assert.Single(box.History(Scope));
        Assert.Empty(box.History(Other));
    }
}
