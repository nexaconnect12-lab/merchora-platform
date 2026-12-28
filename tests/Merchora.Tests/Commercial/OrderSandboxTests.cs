using Merchora.Application;
using Merchora.Application.Rehearsal;
using Xunit;

namespace Merchora.Tests.Commercial;

public sealed partial class OrderSandboxTests
{
    private sealed class Clock:TimeProvider
    {
        public DateTimeOffset Now=DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow()=>Now;
    }
    private readonly Clock clock=new();
    private readonly StoreScope scope=new(Guid.NewGuid(),Guid.NewGuid());
    private readonly IdentityKey seller=new("seller","one"),buyer=new("customer","one"),other=new("customer","two");
    private readonly Guid first=Guid.NewGuid(),second=Guid.NewGuid(),product=Guid.NewGuid(),draft=Guid.NewGuid();
    private OrderSandbox Create(int units=3,bool preorder=false)=>new(scope,seller,[buyer,other],
        [new ShopItem(product,draft,2,3,"Test mug","","","","",preorder?"pre-order":"ready-stock",1,
            [new(first,"S","Red","12.50","SGD",preorder?null:units),new(second,"L","Blue","10","SGD",preorder?null:1)])],clock);
    private PreviewRequest Cart(int quantity=1)=>new(Guid.NewGuid(),"Demo home",
        [new(product,draft,first,2,3,quantity,"12.50","SGD")],true);

    [Fact]
    public async Task ConcurrentBuyersNeverOversellAndExactReplayCannotExtendExpiry()
    {
        var box=Create(1);
        var operations=Enumerable.Range(0,16).Select(_=>(Op:Guid.NewGuid(),Cart:Cart())).ToArray();
        var results=await Task.WhenAll(operations.Select(x=>Task.Run(()=>box.Place(scope,buyer,x.Op,x.Cart))));
        var receipt=Assert.Single(results,r=>r!=null)!;
        var (op,cart)=operations.Single(x=>x.Op==receipt.Operation);
        Assert.Equal(0,box.Position(scope,seller,first)!.Available);
        clock.Now=clock.Now.AddMinutes(14);
        Assert.Equal(receipt,box.Place(scope,buyer,op,cart));
        Assert.Null(box.Place(scope,other,op,cart));
        Assert.Null(box.Place(scope,buyer,op,cart with {Address="Demo office"}));
        clock.Now=clock.Now.AddMinutes(1);
        Assert.Equal("Expired",box.Read(scope,buyer,cart.Id)!.Status);
        Assert.Equal(receipt,box.Place(scope,buyer,op,cart));
        Assert.Equal(1,box.Position(scope,seller,first)!.Available);
        Assert.NotNull(box.Place(scope,other,Guid.NewGuid(),Cart()));
    }

    [Fact]
    public void RejectsInvalidLinesAndProtectsStockAndReceipts()
    {
        var box=Create();
        var cart=Cart(2);
        var line=cart.Lines[0];
        var op=Guid.NewGuid();
        var bad=line with {Variant=second,Price="10"};
        var foreign=scope with {Store=Guid.NewGuid()};
        Assert.Null(box.Place(foreign,buyer,op,cart));
        Assert.Null(box.Place(scope,seller,op,cart));
        Assert.Null(box.Place(scope,buyer,op,cart with {Confirmed=false}));
        Assert.Null(box.Place(scope,buyer,op,cart with {Lines=[line,bad]}));
        Assert.Null(box.Place(scope,buyer,op,cart with {Lines=[line,line]}));
        Assert.Null(box.Place(scope,buyer,op,cart with {Lines=[line with {Listing=4}]}));
        Assert.Null(box.Place(scope,buyer,op,cart with {Lines=[line with {Price="1"}]}));
        Assert.Equal(3,box.Position(scope,seller,first)!.Available);
        Assert.NotNull(box.Place(scope,buyer,op,cart with {Lines=[line,bad with {Quantity=1}]}));
        Assert.Equal(0,box.Position(scope,seller,second)!.Available);
        Assert.Null(box.Read(scope,other,cart.Id));
        Assert.Null(box.Read(foreign,buyer,cart.Id));
        Assert.Null(box.Position(scope,buyer,first));
        var receipt=box.Read(scope,buyer,cart.Id)!;
        Assert.Equal(35m,receipt.Total);
        receipt.Lines[0]=receipt.Lines[1];
        Assert.Equal(first,box.Read(scope,seller,cart.Id)!.Lines[0].Input.Variant);
    }
}
