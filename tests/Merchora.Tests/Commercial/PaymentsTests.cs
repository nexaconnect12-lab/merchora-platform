using Merchora.Application;
using Merchora.Application.Rehearsal;
using Xunit;

namespace Merchora.Tests;

public sealed partial class CommercialTests
{
    private static PreviewReceipt Order()=>new(Guid.NewGuid(),2,"Demo home","ready-stock","Accepted",[],100,"THB",[]);
    [Fact]
    public void PaymentsBindAcceptedAmountRevisionAndRefundOnce()
    {
        var box=new CommercialSandbox(Scope);
        var order=Order() with {Quote=95};
        var id=Guid.NewGuid();
        Assert.Null(box.Process(Scope,id,order,TestPaymentAction.Authorize,0,100,"THB"));
        Assert.Null(box.Process(Scope,id,order,TestPaymentAction.Authorize,0,95,"USD"));
        Assert.Null(box.Process(Scope,id,order with {Status="Requested"},TestPaymentAction.Authorize,0,95,"THB"));
        Assert.NotNull(box.Process(Scope,id,order,TestPaymentAction.Decline,0,95,"THB"));
        Assert.Null(box.Process(Scope,id,order,TestPaymentAction.Authorize,0,95,"THB"));
        Assert.NotNull(box.Process(Scope,Guid.NewGuid(),order,TestPaymentAction.Authorize,1,95,"THB"));
        var capture=Guid.NewGuid();
        Assert.Null(box.Process(Other,capture,order,TestPaymentAction.Capture,2,95,"THB"));
        Assert.Null(box.Process(Scope,capture,order with {Revision=3},TestPaymentAction.Capture,2,95,"THB"));
        var receipt=box.Process(Scope,capture,order,TestPaymentAction.Capture,2,95,"THB");
        Assert.NotNull(receipt);
        Assert.Equal(receipt,box.Process(Scope,capture,order,TestPaymentAction.Capture,2,95,"THB"));
        var paid=order with {Revision=3,Status="Paid (mock)"};
        Assert.NotNull(box.Process(Scope,Guid.NewGuid(),paid,TestPaymentAction.Refund,3,95,"THB"));
        Assert.Null(box.Process(Scope,Guid.NewGuid(),paid,TestPaymentAction.Refund,4,95,"THB"));
        Assert.Equal("Refunded",box.Payment(Scope,order.Id)!.Status);
        Assert.Null(box.Payment(Other,order.Id));
    }
}
