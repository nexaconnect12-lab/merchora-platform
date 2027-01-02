using Merchora.Application;
using Xunit;

namespace Merchora.Tests.Commercial;

public sealed class CommerceReportTests
{
    private static readonly DateTimeOffset Now=new(2026,12,30,12,0,0,TimeSpan.Zero);
    private static PreviewReceipt Order()
    {
        var id=Guid.NewGuid();
        var payment=IsolatedPayments.Capture(Guid.NewGuid(),"capture",10000,Now.AddDays(-7));
        payment=IsolatedPayments.Apply(payment,"Delivered",new(Guid.NewGuid(),id,3,"refund",2500,true),"refund",
            Now.AddDays(-6).AddHours(-12).ToOffset(TimeSpan.FromHours(-5)))!;
        payment=IsolatedPayments.Apply(payment,"Delivered",new(Guid.NewGuid(),id,4,"settle",7350,true),"settle",Now)!;
        return new(id,5,"Demo home","ready-stock","Delivered",
            [new(new(Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),1,1,2,"50.00","THB"),"Bag","M","Blue")],
            100,"THB",[]){Payment=payment};
    }

    [Fact]
    public void WindowUsesEventUtcDatesAndSeparatesOutstandingBalance()
    {
        var order=Order();
        var week=CommerceReport.Build([order],Now,7)!;
        Assert.Equal(7,week.Days.Length);
        Assert.Equal(2500,week.Days[0].Refunds);
        Assert.Equal(-2500,week.Net);
        Assert.Empty(week.Products);
        Assert.Equal(150,week.Fees);
        Assert.Equal(7350,week.Settled);
        Assert.Equal(0,week.Balance.Pending);
        var month=CommerceReport.Build([order],Now,30)!;
        Assert.Equal(10000,month.Gross);
        Assert.Equal(7500,month.Net);
        Assert.Equal(2,Assert.Single(month.Products).Units);
        Assert.Equal(month.Gross,month.Products.Single().Gross);
        Assert.Equal(1,month.Payments);
        Assert.Equal(1,month.RefundCount);
        Assert.Equal(0,CommerceReport.Build([order with {Payment=null}],Now,7)!.Payments);
    }

    [Fact]
    public void RejectsInconsistentReports()
    {
        var order=Order();
        Assert.Null(CommerceReport.Build([order],Now,8));
        Assert.Null(CommerceReport.Build([order,order],Now,30));
        Assert.Null(CommerceReport.Build([order with {Currency="USD"}],Now,30));
        Assert.Null(CommerceReport.Build([order with {Lines=[]}],Now,30));
        Assert.Null(CommerceReport.Build([order with {Total=90}],Now,30));
    }
}
