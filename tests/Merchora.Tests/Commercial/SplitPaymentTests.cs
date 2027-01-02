using Merchora.Application;
using Xunit;

namespace Merchora.Tests.Commercial;

public class SplitPaymentTests
{
    [Fact]
    public void AllocationRequiresUniqueReviewedChildrenAndExactTotal()
    {
        var part=new ChargePart(Guid.NewGuid(),2,100);
        var charge=new SplitCharge(Guid.NewGuid(),[part,part],200,true);
        Assert.False(IsolatedPayments.Valid(charge));
        charge=charge with {Parts=[part,part with {Child=Guid.NewGuid()}]};
        Assert.True(IsolatedPayments.Valid(charge));
        Assert.False(IsolatedPayments.Valid(charge with {Total=199}));
        Assert.False(IsolatedPayments.Valid(charge with {Confirmed=false}));
        Assert.False(IsolatedPayments.Valid(charge with {Parts=[part with {Cents=long.MaxValue}]}));
    }

    [Fact]
    public void RefundsAndNetSettlementConserveMinorUnits()
    {
        var now=DateTimeOffset.UnixEpoch;
        var capture=IsolatedPayments.Capture(Guid.NewGuid(),"capture",200,now);
        SellerPayment? Apply(SellerPayment p,string action,long cents,string status="Delivered")=>
            IsolatedPayments.Apply(p,status,new(Guid.NewGuid(),Guid.NewGuid(),1,action,cents,true),"binding",now);
        var first=Apply(capture,"refund",25)!;
        var second=Apply(first,"refund",50)!;
        Assert.Null(Apply(second,"refund",126));
        Assert.Null(Apply(second,"refund",-1));
        Assert.Null(Apply(second,"settle",122,"Packing"));
        Assert.Null(Apply(second,"settle",123));
        var settled=Apply(second,"settle",122)!;
        Assert.Equal(3,settled.Fee);
        Assert.Equal(settled.Captured,settled.Refunded+settled.Fee+settled.Net);
        Assert.Null(Apply(settled,"refund",1));
        Assert.Null(Apply(settled,"settle",122));
        Assert.Single(capture.Entries);
        Assert.True(IsolatedPayments.Matches(settled,2m));
        Assert.False(IsolatedPayments.Matches(settled,2.01m));
        Assert.False(IsolatedPayments.Matches(settled with {Fee=2,Net=123},2m));
        Assert.False(IsolatedPayments.Matches(settled with {Refunded=74},2m));
        Assert.False(IsolatedPayments.Matches(settled with {Entries=[..settled.Entries,settled.Entries[1]]},2m));
        Assert.False(IsolatedPayments.Matches(first with {Entries=[first.Entries[0]]},2m));
    }
}
