using Merchora.Application;
using Merchora.Application.Rehearsal;
using Xunit;

namespace Merchora.Tests;

public sealed partial class CommercialTests
{
    [Fact]
    public async Task CreditHoldsPreventOverspendAndCannotLeakAcrossTerms()
    {
        var clock=new Clock();
        var tenant=Scope.Tenant;
        var book=new BillingSandbox(tenant,clock);
        var invoice=Guid.NewGuid();
        Assert.False(await book.CanProcessAsync(tenant,default));
        Assert.NotNull(book.Bill(tenant,invoice,0,Plan,true));
        Assert.True(await book.CanProcessAsync(tenant,default));
        var holds=await Task.WhenAll(Enumerable.Range(0,12).Select(_=>Task.Run(()=>
            book.Hold(tenant,invoice,Guid.NewGuid(),6))));
        var id=Assert.Single(holds,h=>h!=null)!.Request;
        Assert.NotNull(book.Hold(tenant,invoice,id,6));
        Assert.Null(book.Hold(tenant,invoice,id,2));
        Assert.Equal(4,book.Available(tenant));
        AiUsage usage=new("mock","deterministic-v1",TimeSpan.Zero,0,"SGD",null,1,null);
        Assert.Null(book.Finish(Other.Tenant,id,usage));
        Assert.Null(book.Finish(tenant,id,usage with {EstimatedCost=1}));
        Assert.Null(book.Finish(tenant,id,usage with {Provider="external"}));
        Assert.Equal("Released",book.Finish(tenant,id,usage with {Error="failed"})!.Status);
        Assert.Null(book.Finish(tenant,id,usage));
        Assert.Equal(10,book.Available(tenant));
        var next=Guid.NewGuid();
        Assert.NotNull(book.Hold(tenant,invoice,next,10));
        Assert.False(await book.CanProcessAsync(tenant,default));
        clock.Now=clock.Now.AddMonths(1);
        Assert.NotNull(book.Bill(tenant,Guid.NewGuid(),1,Plan,true));
        Assert.Null(book.Hold(tenant,invoice,Guid.NewGuid(),1));
        Assert.Equal("Consumed",book.Finish(tenant,next,usage)!.Status);
        Assert.NotNull(book.Finish(tenant,next,usage));
        Assert.Equal(10,book.Available(tenant));
        Assert.Empty(book.Usage(Other.Tenant));
        Assert.Equal(2,book.Usage(tenant).Length);
    }
}
