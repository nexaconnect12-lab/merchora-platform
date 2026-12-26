using Merchora.Application;
using Merchora.Application.Rehearsal;
using Xunit;

namespace Merchora.Tests;

public sealed partial class CommercialTests
{
    private sealed class Clock:TimeProvider
    {
        public DateTimeOffset Now=new(2028,1,31,0,0,0,TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow()=>Now;
    }
    private static readonly TestPlan Plan=new("business","USD",12.50m,2,10,true,true);

    [Fact]
    public void BillingUsesCalendarPeriodsExplicitRenewalAndTenantLimits()
    {
        var clock=new Clock();
        var book=new BillingSandbox(Scope.Tenant,clock);
        var tenant=Scope.Tenant;
        var op=Guid.NewGuid();
        Assert.Null(book.Bill(Other.Tenant,op,0,Plan,true));
        Assert.Null(book.Bill(tenant,op,0,Plan with {Price=1.111m},true));
        Assert.Equal("Declined",book.Bill(tenant,op,0,Plan,false)!.Status);
        Assert.False(book.CanAddStore(tenant,0));
        Assert.Null(book.Bill(tenant,op,0,Plan,true));
        var paid=Guid.NewGuid();
        var invoice=book.Bill(tenant,paid,1,Plan,true);
        Assert.Equal(new DateOnly(2028,2,29),invoice!.End);
        Assert.Equal(invoice,book.Bill(tenant,paid,1,Plan,true));
        Assert.True(book.CanAddStore(tenant,1));
        Assert.False(book.CanAddStore(tenant,2));
        Assert.True(book.CancelRenewal(tenant,Guid.NewGuid(),2));
        Assert.True(book.Access(tenant)!.Value.Cancelled);
        Assert.Null(book.Bill(tenant,Guid.NewGuid(),3,Plan,true));
        clock.Now=clock.Now.AddMonths(1);
        Assert.False(book.CanAddStore(tenant,0));
        Assert.Null(book.Bill(tenant,Guid.NewGuid(),3,Plan with {Tier="trial",Price=0},true));
        Assert.NotNull(book.Bill(tenant,Guid.NewGuid(),3,Plan,true));
        Assert.Empty(book.Invoices(Other.Tenant));
        Assert.Equal(3,book.Invoices(tenant).Length);
    }
}
