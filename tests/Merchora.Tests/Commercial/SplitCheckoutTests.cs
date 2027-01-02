using Merchora.Application.Rehearsal;
using Xunit;

namespace Merchora.Tests.Commercial;

public sealed partial class MultiStoreTests
{
    [Fact]
    public void ExplicitOneShotConfirmationSplitsAndIsolatesReceipts()
    {
        var box=Create();
        var review=box.Review(buyer,"Demo office",[..Pair(),new(a,pre,1)])!;
        var op=Guid.NewGuid();
        Assert.Null(box.Confirm(buyer,review.Id,op,false));
        Assert.Null(box.Confirm(other,review.Id,op,true));
        var result=box.Confirm(buyer,review.Id,op,true)!;
        Assert.Equal(3,result.Orders.DistinctBy(c=>c.Id).Count());
        Assert.Same(result,box.Confirm(buyer,review.Id,op,true));
        Assert.Null(box.Confirm(buyer,review.Id,Guid.NewGuid(),true));
        Assert.Null(box.Confirm(other,review.Id,op,true));
        var changed=box.Review(buyer,"Demo home",[new(a,pre,1)])!;
        Assert.Null(box.Confirm(buyer,changed.Id,op,true));
        var id=result.Orders[0].Id;
        Assert.Null(box.SellerOrder(a,bob,id));
        Assert.Null(box.SellerOrder(b,bob,id));
        Assert.Null(box.SellerOrder(a,buyer,id));
        Assert.Null(box.BuyerOrders(other,result.Id));
        Assert.Null(box.BuyerOrders(alice,result.Id));
        Assert.Equal(12.50m,box.SellerOrder(a,alice,id)!.Total);
        var orders=box.BuyerOrders(buyer,op)!;
        Assert.All(orders,o=>Assert.Equal("Demo office",o.Address));
        Assert.Equal(review.Total,orders.Sum(r=>r.Total));
        Assert.Equal(1,box.Stock(a,alice,variant)!.Position.Held);
        Assert.Equal(2,box.Stock(b,bob,variant)!.Position.Held);
    }

    [Fact]
    public void LateSecondStoreConflictDiscardsEarlierStagedHold()
    {
        var box=Create();
        var reviewed=box.Review(buyer,"Demo home",Pair())!;
        var competitor=box.Review(other,"Demo home",[new(b,variant,1)])!;
        Assert.NotNull(box.Confirm(other,competitor.Id,Guid.NewGuid(),true));
        var op=Guid.NewGuid();
        Assert.Null(box.Confirm(buyer,reviewed.Id,op,true));
        Assert.Null(box.BuyerOrders(buyer,op));
        Assert.Equal(new InventoryPosition(variant,2,0,1),box.Stock(a,alice,variant)!.Position);
        clock.Now=clock.Now.AddMinutes(15);
        // Even if the quantity returns to its old value, the reviewed stock revision is stale.
        Assert.Null(box.Confirm(buyer,reviewed.Id,op,true));
        var fresh=box.Review(buyer,"Demo home",Pair())!;
        Assert.NotNull(box.Confirm(buyer,fresh.Id,op,true));
    }

    [Fact]
    public async Task RacingCartsHaveOneWinnerAndNoStrandedHolds()
    {
        var box=Create();
        var first=box.Review(buyer,"Demo home",Pair())!;
        var second=box.Review(other,"Demo home",Pair().Reverse().ToArray())!;
        var results=await Task.WhenAll(
            Task.Run(()=>box.Confirm(buyer,first.Id,Guid.NewGuid(),true)),
            Task.Run(()=>box.Confirm(other,second.Id,Guid.NewGuid(),true)));
        Assert.Single(results,r=>r!=null);
        Assert.Equal(1,box.Stock(a,alice,variant)!.Position.Held);
        Assert.Equal(2,box.Stock(b,bob,variant)!.Position.Held);
    }
}
