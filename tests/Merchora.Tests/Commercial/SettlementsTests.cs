using Merchora.Application;
using Merchora.Application.Rehearsal;
using Xunit;

namespace Merchora.Tests;

public sealed partial class CommercialTests
{
    private static void Capture(CommercialSandbox box,PreviewReceipt order)
    {
        Assert.NotNull(box.Process(Scope,Guid.NewGuid(),order,TestPaymentAction.Authorize,0,order.Total,order.Currency));
        Assert.NotNull(box.Process(Scope,Guid.NewGuid(),order,TestPaymentAction.Capture,1,order.Total,order.Currency));
    }

    [Fact]
    public void StatementsRequireDeliveryAndSeparateCurrencies()
    {
        var box=new CommercialSandbox(Scope);
        var order=Order() with {Total=100.50m};
        var delivered=order with {Status="Delivered",Revision=6};
        var id=Guid.NewGuid();
        Assert.Null(box.Reconcile(Scope,id,delivered,2,100));
        Capture(box,order);
        Assert.Null(box.Reconcile(Scope,id,order,2,100));
        Assert.Null(box.Reconcile(Scope,id,delivered,1,100));
        Assert.Null(box.Reconcile(Other,id,delivered,2,100));
        Assert.NotNull(box.Reconcile(Scope,id,delivered,2,100));
        Assert.NotNull(box.Reconcile(Scope,id,delivered,2,100));
        Assert.Null(box.Reconcile(Scope,Guid.NewGuid(),delivered,2,100));
        Assert.Null(box.Process(Scope,Guid.NewGuid(),order with {Status="Paid (mock)",Revision=3},
            TestPaymentAction.Refund,2,order.Total,"THB"));
        var report=box.Report(Scope,"THB")!;
        Assert.Equal(1.01m,report.Fee);
        Assert.Equal(99.49m,report.Net);
        Assert.Equal(report.Gross,report.Net+report.Fee);
        Assert.Empty(box.Report(Scope,"JPY")!.Lines);
        Assert.Null(box.Report(Other,"THB"));
    }
}
