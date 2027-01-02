using System.Text.Json.Serialization;
using Merchora.Application;
using Merchora.Application.Rehearsal;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
sealed record CartAction(Guid Version,string Action,int[]? Units=null,Guid Order=default,Guid Variant=default);

sealed class MultiDemo
{
    readonly DemoClock clock=new();
    readonly IdentityKey buyer=new("fixture","buyer");
    readonly DemoStore[] shops;
    readonly MultiStoreCheckout box;
    CheckoutReview? review;
    PlacedCheckout? placed;
    int[] quantities=[2,1,0];
    public Guid Version {get;private set;}=Guid.NewGuid();

    public MultiDemo()
    {
        static ShopItem Item(string name,string price,bool ready=true)=>new(Guid.NewGuid(),Guid.NewGuid(),1,1,
            name,"","","","",ready?"ready-stock":"pre-order",1,
            [new(Guid.NewGuid(),"M","Blue",price,"SGD",ready?5:null)]);
        static DemoStore Shop(string name,params ShopItem[] items)=>
            new(new(Guid.NewGuid(),Guid.NewGuid()),new("fixture",name),name,items);
        shops=[Shop("Harbor",Item("Stoneware mug","12.50")),
            Shop("Orchard",Item("Serving bowl","18"),Item("Glass jug","24",false))];
        box=new(shops,[buyer],clock);
    }

    public SellerDashboard? Report(string name,int days)
    {
        var shop=shops.SingleOrDefault(s=>s.Name==name);
        return shop==null?null:box.Dashboard(shop.Scope,shop.Seller,"SGD",days);
    }

    public IResult View()
    {
        var products=shops.SelectMany(s=>s.Products.Select(p=>new {s.Name,p.Title,p.Mode,p.Options[0].Price,
            stock=box.Stock(s.Scope,s.Seller,p.Options[0].Id)?.Position})).ToArray();
        return Results.Json(new {Version,products,quantities,review,minutes=clock.Time.TimeOfDay.TotalMinutes,
            balance=placed==null?null:box.Balance(buyer,placed.Id),
            orders=placed==null?null:box.BuyerOrders(buyer,placed.Id)});
    }

    public bool Run(CartAction input)
    {
        var op=Guid.NewGuid();
        switch(input.Action)
        {
            case "review" when review==null:
                if(input.Units is not {Length:3} units||units.Any(n=>n<0))return false;
                var picks=shops.SelectMany(s=>s.Products.Select(p=>(s.Scope,p.Options[0].Id)))
                    .Select((p,i)=>new CartPick(p.Scope,p.Id,units[i])).Where(p=>p.Units>0).ToArray();
                review=box.Review(buyer,"Demo home",picks);
                if(review==null)return false;
                quantities=units;
                break;
            case "edit" when placed==null:
                review=null;
                break;
            case "confirm" when review!=null&&placed==null:
                placed=box.Confirm(buyer,review.Id,op,true);
                if(placed==null)return false;
                break;
            case "advance" when placed!=null:
                if(clock.Time.TimeOfDay.TotalMinutes>=1425)return false;
                clock.Time=clock.Time.AddMinutes(15);
                break;
            default:
                var child=placed?.Orders.SingleOrDefault(o=>o.Id==input.Order);
                if(child==null)return false;
                var shop=shops.Single(s=>s.Scope==child.Scope);
                var r=box.SellerOrder(child.Scope,shop.Seller,child.Id)!;
                var actor=input.Action is "accept" or "cancel" or "pay" or "reduce"?buyer:shop.Seller;
                var result=input.Action=="reduce"
                    ?box.CancelUnits(child.Scope,actor,op,new(r.Id,r.Revision,input.Variant,1,true))
                    :box.Decide(child.Scope,actor,op,new(r.Id,r.Revision,input.Action,true,
                        input.Action=="quote"?r.Total.ToString("F2",System.Globalization.CultureInfo.InvariantCulture):"",
                        input.Action=="ship"?"TEST-"+r.Id.ToString("N")[..8]:""));
                if(result==null)return false;
                break;
        }
        Version=Guid.NewGuid();
        return true;
    }
}
