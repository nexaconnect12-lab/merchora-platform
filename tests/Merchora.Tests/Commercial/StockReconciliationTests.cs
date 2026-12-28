using Merchora.Application;
using Merchora.Application.Rehearsal;
using Xunit;

namespace Merchora.Tests.Commercial;

public sealed partial class OrderSandboxTests
{
    [Fact]
    public void ShortCountBlocksCommitmentsUntilRepairedAndNeverDropsHolds()
    {
        var box=Create(1);
        var id=Start(box);
        Advance(box,id,seller,1,"reserve");
        Advance(box,id,buyer,2,"pay");
        Advance(box,id,seller,3,"pack");
        var op=Guid.NewGuid();
        var reduced=box.Reconcile(scope,seller,op,"damage",[new(first,2,0)],true);
        Assert.NotNull(reduced);
        var shortfall=box.ReviewStock(scope,seller,first)!;
        Assert.True(shortfall.Balanced);
        Assert.Equal(1,shortfall.Position.Shortage);
        Assert.Equal(0,shortfall.Position.Available);
        Assert.Null(box.Place(scope,buyer,Guid.NewGuid(),Cart()));
        var ship=new OrderDecision(id,4,"ship",true,Tracking:"TEST-01");
        Assert.Null(box.Decide(scope,seller,Guid.NewGuid(),ship));
        Assert.NotNull(box.Reconcile(scope,seller,Guid.NewGuid(),"restock",[new(first,3,3)],true));
        Assert.Equal(reduced,box.Reconcile(scope,seller,op,"damage",[new(first,2,0)],true));
        Assert.NotNull(box.Decide(scope,seller,Guid.NewGuid(),ship));
        Advance(box,id,seller,5,"deliver");
        var result=box.ReviewStock(scope,seller,first)!;
        Assert.True(result.Balanced);
        Assert.Equal(2,result.Position.Available);
        Assert.Equal(1,result.Shipped);
        Assert.Equal(0,result.Outstanding);
        Assert.Equal(2,result.History.Count);
        Assert.Equal(2L,result.Adjustments);
    }

    [Fact]
    public void NoPartialOrUnauthorizedPhysicalCounts()
    {
        var box=Create();
        var op=Guid.NewGuid();
        var row=new PhysicalCount(first,1,5);
        Assert.Null(box.Reconcile(scope,buyer,op,"count",[row],true));
        Assert.Null(box.ReviewStock(scope,buyer,first));
        Assert.Null(box.Reconcile(scope with {Tenant=Guid.NewGuid()},seller,op,"count",[row],true));
        Assert.Null(box.Reconcile(scope,seller,op,"count",[row],false));
        Assert.Null(box.Reconcile(scope,seller,op,"damage",[row],true));
        Assert.Null(box.Reconcile(scope,seller,op,"count",[row,row],true));
        Assert.Null(box.Reconcile(scope,seller,op,"count",[row,new(second,2,0)],true));
        Assert.Null(box.Reconcile(scope,seller,op,"count",[row,new(second,1,-1)],true));
        Assert.Empty(box.ReviewStock(scope,seller,first)!.History);
        Assert.NotNull(box.Reconcile(scope,seller,op,"count",[row,new(second,1,0)],true));
        Assert.Null(box.Reconcile(scope,seller,op,"count",[row],true));
        Assert.Equal(5,box.Position(scope,seller,first)!.OnHand);
        Assert.Equal(0,box.Position(scope,seller,second)!.OnHand);
    }

    [Fact]
    public async Task PhysicalCountAndCheckoutSerializeAgainstTheSameRevision()
    {
        var box=Create(1);
        var outcomes=await Task.WhenAll(
            Task.Run(()=>box.Reconcile(scope,seller,Guid.NewGuid(),"count",[new(first,1,0)],true)),
            Task.Run(()=>box.Place(scope,buyer,Guid.NewGuid(),Cart())));
        Assert.Single(outcomes,r=>r!=null);
        var result=box.ReviewStock(scope,seller,first)!;
        Assert.True(result.Balanced);
        Assert.Equal(0,result.Position.Available);
        Assert.Equal(0,result.Position.Shortage);
    }
}
