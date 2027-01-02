using Merchora.Application;
using Merchora.Application.Rehearsal;
using Xunit;

namespace Merchora.Tests.Commercial;

public sealed partial class OrderSandboxTests
{
    [Fact]
    public void CurrentStockSeparatesExpiredHoldsShortagesAndUnsoldProducts()
    {
        var book=Create(5);
        var cart=Cart(3);
        Assert.NotNull(book.Place(scope,buyer,Guid.NewGuid(),cart));
        StockInsight Item()=>book.Dashboard(scope,seller,"SGD",7)!.Inventory.Single(i=>i.Variant==first);
        Assert.Equal("Low",Item().Status);
        Assert.Equal(3,Item().Held);
        Assert.NotNull(book.Reconcile(scope,seller,Guid.NewGuid(),"damage",[new(first,2,0)],true));
        Assert.Equal("Shortage",Item().Status);
        clock.Now=clock.Now.AddMinutes(15);
        Assert.Equal("Out of stock",Item().Status);
        Assert.Equal(0,Item().Held);
        Assert.Equal(0,book.Dashboard(scope,seller,"SGD",7)!.Products.Single().Sold);
    }

    [Fact]
    public void AcceptedQuoteReconcilesAcrossProductsWithoutInventingStock()
    {
        ShopItem Item(Guid id)=>new(Guid.NewGuid(),draft,2,3,"Mug","","","","","pre-order",1,
            [new(id,"S","Red","10","SGD",null)]);
        var items=new[]{Item(first),Item(second)};
        var book=new OrderSandbox(scope,seller,[buyer],items,clock);
        var id=Guid.NewGuid();
        var lines=items.Select(i=>new RequestedLine(i.Id,draft,i.Options[0].Id,2,3,1,"10","SGD")).ToArray();
        Assert.NotNull(book.Place(scope,buyer,Guid.NewGuid(),new(id,"Demo home",lines,true)));
        Assert.NotNull(book.Decide(scope,seller,Guid.NewGuid(),new(id,1,"quote",true,"17.01")));
        Assert.NotNull(book.Decide(scope,buyer,Guid.NewGuid(),new(id,2,"accept",true)));
        Assert.NotNull(book.Decide(scope,buyer,Guid.NewGuid(),new(id,3,"pay",true)));
        var report=book.Dashboard(scope,seller,"SGD",7)!;
        Assert.Empty(report.Inventory);
        Assert.Equal(17.01m,report.Products.Sum(p=>p.Net));
        Assert.Equal(8.51m,report.Products.First().Net);
        Assert.NotNull(book.Decide(scope,seller,Guid.NewGuid(),new(id,4,"refund",true)));
        Assert.All(book.Dashboard(scope,seller,"SGD",7)!.Products,p=>{
            Assert.Equal(0,p.Net);
            Assert.Equal(1,p.Refunded);
        });
    }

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
