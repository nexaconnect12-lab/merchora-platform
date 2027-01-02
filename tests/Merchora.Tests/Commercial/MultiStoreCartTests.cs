using Merchora.Application;
using Merchora.Application.Rehearsal;
using Xunit;

namespace Merchora.Tests.Commercial;

public sealed partial class MultiStoreTests
{
    private readonly StoreScope a=new(Guid.NewGuid(),Guid.NewGuid()),b=new(Guid.NewGuid(),Guid.NewGuid());
    private readonly IdentityKey alice=new("seller","a"),bob=new("seller","b"),buyer=new("buyer","a"),other=new("buyer","b");
    private readonly Guid variant=Guid.NewGuid(),extra=Guid.NewGuid(),pre=Guid.NewGuid();
    private sealed class Clock:TimeProvider
    {
        public DateTimeOffset Now=DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow()=>Now;
    }
    private readonly Clock clock=new();
    private MultiStoreCheckout Create(string currency="SGD")
    {
        ShopItem Item(Guid id,string price,string code="SGD",bool preorder=false)=>
            new(Guid.NewGuid(),Guid.NewGuid(),1,1,"Mug","","","","",preorder?"pre-order":"ready-stock",1,
                [new(id,"M","Blue",price,code,preorder?null:2)]);
        return new([new(a,alice,"North",[Item(variant,"12.50"),Item(extra,"6"),Item(pre,"9","SGD",true)]),
            new(b,bob,"South",[Item(variant,"10",currency)])],[buyer,other],clock);
    }
    private CartPick[] Pair()=>[new(a,variant,1),new(b,variant,2)];

    [Fact]
    public void ReadOnlyReviewGroupsByFullScopeAndModeWithExactTotals()
    {
        var box=Create();
        var cart=new CartPick[]{new(a,variant,1),new(b,variant,2),new(a,extra,1),new(a,pre,2)};
        var review=box.Review(buyer,"Demo home",cart)!;
        cart[0]=new(b,extra,99);
        Assert.Equal(3,review.Groups.Count);
        Assert.Equal(18.50m,review.Groups[0].Subtotal);
        Assert.Equal(56.50m,review.Total);
        Assert.True(review.Estimated);
        Assert.Equal(2,box.Stock(a,alice,variant)!.Position.Available);
        Assert.Null(box.Stock(a,bob,variant));
        Assert.Null(box.Stock(b,buyer,variant));
        Assert.Null(review.Groups[2].Items.Single().StockRevision);
    }

    [Fact]
    public void RejectsUnknownScopeUnavailableDuplicateInvalidAndMixedCurrencyPicks()
    {
        var box=Create();
        Assert.Null(box.Review(alice,"Demo home",Pair()));
        Assert.Null(box.Review(buyer,"private",Pair()));
        Assert.Null(box.Review(buyer,"Demo home",[new(new(a.Tenant,b.Store),variant,1)]));
        Assert.Null(box.Review(buyer,"Demo home",[new(b,extra,1)]));
        Assert.Null(box.Review(buyer,"Demo home",[new(a,variant,0)]));
        Assert.Null(box.Review(buyer,"Demo home",[new(a,variant,3)]));
        Assert.Null(box.Review(buyer,"Demo home",[new(a,variant,1),new(a,variant,1)]));
        Assert.Null(Create("USD").Review(buyer,"Demo home",Pair()));
    }
}
