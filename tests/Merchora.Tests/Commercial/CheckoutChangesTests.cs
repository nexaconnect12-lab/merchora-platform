using Merchora.Application.Rehearsal;
using Xunit;

namespace Merchora.Tests.Commercial;

public sealed partial class MultiStoreTests
{
    [Fact]
    public void PartialCancellationIsScopedReplayableAndIndependentOfPaidSibling()
    {
        var box=Create();
        var review=box.Review(buyer,"Demo home",Pair())!;
        var order=box.Confirm(buyer,review.Id,Guid.NewGuid(),true)!;
        var first=order.Orders[0].Id;
        var second=order.Orders[1].Id;
        Assert.NotNull(box.Decide(a,alice,Guid.NewGuid(),new(first,1,"reserve",true)));
        Assert.NotNull(box.Decide(a,buyer,Guid.NewGuid(),new(first,2,"pay",true)));
        var op=Guid.NewGuid();
        var cut=new UnitCancellation(second,1,variant,1,true);
        Assert.Null(box.CancelUnits(b,other,op,cut));
        Assert.Null(box.CancelUnits(b,bob,op,cut));
        Assert.Null(box.CancelUnits(a,buyer,op,cut));
        Assert.Null(box.CancelUnits(b,buyer,op,cut with {Confirmed=false}));
        Assert.Null(box.CancelUnits(b,buyer,op,cut with {Units=2}));
        var result=box.CancelUnits(b,buyer,op,cut);
        Assert.NotNull(result);
        Assert.Equal(result,box.CancelUnits(b,buyer,op,cut));
        Assert.Null(box.CancelUnits(b,buyer,Guid.NewGuid(),cut));
        Assert.Null(box.Decide(a,alice,op,new(first,3,"pack",true)));
        Assert.Null(box.Balance(other,order.Id));
        Assert.Equal(new CheckoutBalance(32.50m,22.50m,"SGD",false),box.Balance(buyer,order.Id));
        Assert.Equal(1,box.Stock(b,bob,variant)!.Position.Held);
        Assert.NotNull(box.Decide(b,buyer,Guid.NewGuid(),new(second,2,"cancel",true)));
        Assert.Equal(0,box.Stock(b,bob,variant)!.Position.Held);
        Assert.Equal(1,box.Stock(a,alice,variant)!.Position.Held);
        Assert.Equal(12.50m,box.Balance(buyer,order.Id)!.Current);
        Assert.NotNull(box.Decide(a,alice,Guid.NewGuid(),new(first,3,"pack",true)));
    }

    [Fact]
    public void RemovingLinePreservesDeadlineAndPreorderQuote()
    {
        var box=Create();
        var review=box.Review(buyer,"Demo home",[new(a,variant,1),new(a,extra,2),new(a,pre,2)])!;
        var order=box.Confirm(buyer,review.Id,Guid.NewGuid(),true)!;
        var ready=order.Orders[0].Id;
        var quote=order.Orders[1].Id;
        clock.Now=clock.Now.AddMinutes(14);
        Assert.NotNull(box.Decide(a,alice,Guid.NewGuid(),new(quote,1,"quote",true,"17.00")));
        Assert.Null(box.CancelUnits(a,buyer,Guid.NewGuid(),new(quote,2,pre,1,true)));
        Assert.NotNull(box.CancelUnits(a,buyer,Guid.NewGuid(),new(ready,1,variant,1,true)));
        Assert.Equal(0,box.Stock(a,alice,variant)!.Position.Held);
        Assert.Equal(29m,box.Balance(buyer,order.Id)!.Current);
        clock.Now=clock.Now.AddMinutes(1);
        Assert.Equal(17m,box.Balance(buyer,order.Id)!.Current);
        Assert.Equal(0,box.Stock(a,alice,extra)!.Position.Held);
    }
}
