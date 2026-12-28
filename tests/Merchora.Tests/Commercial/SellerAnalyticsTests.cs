using Merchora.Application.Rehearsal;
using Xunit;

namespace Merchora.Tests.Commercial;

public sealed partial class OrderSandboxTests
{
    [Fact]
    public void AnalyticsSeparatesPaymentAndRefundDatesAndRejectsForeignReads()
    {
        var book=Create();
        var cart=Cart(2);
        Assert.NotNull(book.Place(scope,buyer,Guid.NewGuid(),cart));
        Assert.Null(book.Dashboard(scope,buyer,"SGD",7));
        Assert.Null(book.Dashboard(new(Guid.NewGuid(),scope.Store),seller,"SGD",7));
        Assert.Null(book.Dashboard(scope,seller,"USD",7));
        Assert.Null(book.Dashboard(scope,seller,"SGD",8));
        Assert.Equal(0,book.Dashboard(scope,seller,"SGD",7)!.Gross);
        Assert.NotNull(book.Decide(scope,seller,Guid.NewGuid(),new(cart.Id,1,"reserve",true)));
        Assert.NotNull(book.Decide(scope,buyer,Guid.NewGuid(),new(cart.Id,2,"pay",true)));
        clock.Now=clock.Now.AddDays(7);
        Assert.NotNull(book.Decide(scope,seller,Guid.NewGuid(),new(cart.Id,3,"refund",true)));
        var week=book.Dashboard(scope,seller,"SGD",7)!;
        Assert.Equal(7,week.Days.Count);
        Assert.Equal(-25m,week.Net);
        Assert.Equal(25m,week.Days[^1].Refunds);
        var month=book.Dashboard(scope,seller,"SGD",30)!;
        Assert.Equal(1,month.Payments);
        Assert.Equal(25m,month.Days[^8].Gross);
        Assert.Equal(0m,month.Net);
    }
}

public sealed partial class MultiStoreTests
{
    [Fact]
    public void ScopedTrendUsesReducedUnitsWithoutSiblingSales()
    {
        var box=Create();
        var review=box.Review(buyer,"Demo home",Pair())!;
        var child=box.Confirm(buyer,review.Id,Guid.NewGuid(),true)!.Orders[1];
        Assert.NotNull(box.CancelUnits(b,buyer,Guid.NewGuid(),new(child.Id,1,variant,1,true)));
        Assert.NotNull(box.Decide(b,bob,Guid.NewGuid(),new(child.Id,2,"reserve",true)));
        Assert.NotNull(box.Decide(b,buyer,Guid.NewGuid(),new(child.Id,3,"pay",true)));
        Assert.Null(box.Dashboard(b,alice,"SGD",7));
        Assert.Equal(0m,box.Dashboard(a,alice,"SGD",7)!.Net);
        Assert.Equal(10m,box.Dashboard(b,bob,"SGD",7)!.Net);
    }
}
