using Merchora.Application;
using Merchora.Application.Rehearsal;
using Xunit;

namespace Merchora.Tests.Commercial;

public sealed partial class OrderSandboxTests
{
    [Fact]
    public void SellerFulfillsPaidOrderAndShipmentConsumesOnce()
    {
        var box=Create();
        var id=Start(box);
        var op=Guid.NewGuid();
        var reserve=new OrderDecision(id,1,"reserve",true);
        Assert.Null(box.Decide(scope,buyer,op,reserve));
        Assert.Null(box.Decide(scope,seller,op,reserve with {Confirmed=false}));
        var accepted=box.Decide(scope,seller,op,reserve);
        Assert.NotNull(accepted);
        Assert.Null(box.Decide(scope,seller,op,reserve with {Action="decline"}));
        Assert.Null(box.Decide(scope,seller,Guid.NewGuid(),reserve));
        Assert.Null(box.Decide(scope,other,Guid.NewGuid(),new(id,2,"pay",true)));
        Assert.Null(box.Decide(scope,seller,Guid.NewGuid(),new(id,2,"pack",true)));
        Advance(box,id,buyer,2,"pay");
        clock.Now=clock.Now.AddHours(1);
        Advance(box,id,seller,3,"pack");
        Assert.Equal(1,box.Position(scope,seller,first)!.Held);
        Assert.Null(box.Decide(scope,seller,Guid.NewGuid(),new(id,4,"ship",true,Tracking:"LIVE")));
        var tracking=new OrderDecision(id,4,"ship",true,Tracking:"TEST-MUG-1");
        var shipId=Guid.NewGuid();
        var shipped=box.Decide(scope,seller,shipId,tracking);
        Assert.NotNull(shipped);
        Advance(box,id,seller,5,"deliver");
        Assert.Equal(shipped,box.Decide(scope,seller,shipId,tracking));
        Assert.Equal(accepted,box.Decide(scope,seller,op,reserve));
        Assert.Null(box.Decide(scope,seller,Guid.NewGuid(),new(id,6,"refund",true)));
        var order=box.Read(scope,buyer,id)!;
        Assert.Equal("TEST-MUG-1",order.Tracking);
        Assert.Equal(["Requested","Accepted","Paid (mock)","Packing","Shipped","Delivered"],
            order.History.Select(h=>h.Status).ToArray());
        Assert.Equal(new InventoryPosition(first,2,0,3),box.Position(scope,seller,first));
    }

    private Guid Start(OrderSandbox box)
    {
        var cart=Cart();
        Assert.NotNull(box.Place(scope,buyer,Guid.NewGuid(),cart));
        return cart.Id;
    }

    private void Advance(OrderSandbox box,Guid id,IdentityKey actor,int revision,string action)=>
        Assert.NotNull(box.Decide(scope,actor,Guid.NewGuid(),new(id,revision,action,true)));

    [Theory]
    [InlineData("cancel")]
    [InlineData("decline")]
    [InlineData("refund")]
    [InlineData("expire")]
    public void ReleaseNeverConsumesPhysicalUnits(string action)
    {
        var box=Create(1);
        var id=Start(box);
        if(action=="decline")Advance(box,id,seller,1,"decline");
        else
        {
            Advance(box,id,seller,1,"reserve");
            if(action=="cancel")Advance(box,id,buyer,2,"cancel");
            if(action=="refund")
            {
                Advance(box,id,buyer,2,"pay");
                Advance(box,id,seller,3,"pack");
                Advance(box,id,seller,4,"refund");
            }
            if(action=="expire")clock.Now=clock.Now.AddMinutes(15);
        }
        Assert.Null(box.Decide(scope,buyer,Guid.NewGuid(),new(id,2,"pay",true)));
        Assert.Equal(new InventoryPosition(first,1,0,3),box.Position(scope,seller,first));
        Assert.NotEqual(id,Start(box));
    }

    [Fact]
    public void PreorderNeedsSellerQuoteAndIndependentBuyerConsent()
    {
        var box=Create(preorder:true);
        var id=Start(box);
        Assert.Null(box.Position(scope,seller,first));
        Assert.Null(box.Decide(scope,seller,Guid.NewGuid(),new(id,1,"reserve",true)));
        Assert.Null(box.Decide(scope,seller,Guid.NewGuid(),new(id,1,"quote",true,"0")));
        Assert.NotNull(box.Decide(scope,seller,Guid.NewGuid(),new(id,1,"quote",true,"16.50")));
        Assert.Null(box.Decide(scope,seller,Guid.NewGuid(),new(id,2,"accept",true)));
        Assert.Null(box.Decide(scope,buyer,Guid.NewGuid(),new(id,2,"pay",true)));
        Advance(box,id,buyer,2,"accept");
        Assert.Equal(16.50m,box.Read(scope,buyer,id)!.Quote);
        Advance(box,id,buyer,3,"pay");
        Assert.Null(box.Position(scope,seller,first));
    }

    [Fact]
    public async Task CancelAndMockPaymentHaveOneWinner()
    {
        var box=Create(1);
        var id=Start(box);
        Advance(box,id,seller,1,"reserve");
        var attempts=await Task.WhenAll(new[]{"pay","cancel"}.Select(a=>Task.Run(()=>
            box.Decide(scope,buyer,Guid.NewGuid(),new(id,2,a,true)))));
        Assert.Single(attempts,a=>a!=null);
        var result=box.Read(scope,buyer,id)!;
        Assert.Equal(3,result.Revision);
        Assert.Equal(result.Status=="Cancelled"?0:1,box.Position(scope,seller,first)!.Held);
    }
}
