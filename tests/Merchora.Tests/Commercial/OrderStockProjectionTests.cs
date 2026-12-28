using Merchora.Application;
using Merchora.Application.Rehearsal;
using Xunit;

namespace Merchora.Tests.Commercial;

public sealed partial class OrderSandboxTests
{
    [Fact]
    public void BothChannelsSeeOneNetPositionAndRejectDelayedAvailability()
    {
        var box=Create();
        var channels=new CommercialSandbox(scope);
        var binding=new string('a',64);
        foreach(var channel in new[]{"shopee","lazada"})
        {
            var listing=new ListingView(channel,3,"Approved privately",false,binding,null,
                new("Test mug","Ceramic",1,"ready-stock",[new("S","Red","SGD","12.50"),new("L","Blue","SGD","10")]));
            Assert.NotNull(channels.Stage(scope,Guid.NewGuid(),product,listing,binding));
        }
        var original=box.Project(scope,seller,product)!;
        Assert.Null(box.Project(scope,buyer,product));
        Assert.Null(box.Project(scope with {Store=Guid.NewGuid()},seller,product));
        var id=Start(box);
        void Sync(int expected)
        {
            var p=box.Project(scope,seller,product)!;
            Assert.NotNull(channels.Synchronize(scope,Guid.NewGuid(),p.Item,p.Version));
            p.Item.Options[0]=p.Item.Options[0] with {Available=999};
            foreach(var channel in new[]{"shopee","lazada"})
                Assert.Equal(expected,channels.Stock(scope,channel,product)!.Levels.Single(l=>l.Variant==first).Available);
            Assert.Equal(expected,box.Position(scope,seller,first)!.Available);
        }
        Sync(2);
        Assert.Null(channels.Synchronize(scope,Guid.NewGuid(),original.Item,original.Version));
        Advance(box,id,buyer,1,"cancel");
        Sync(3);
        Start(box);
        Sync(2);
        clock.Now=clock.Now.AddMinutes(15);
        Sync(3);
        Assert.NotNull(box.Reconcile(scope,seller,Guid.NewGuid(),"count",[new(first,5,7)],true));
        Sync(7);
    }
}
