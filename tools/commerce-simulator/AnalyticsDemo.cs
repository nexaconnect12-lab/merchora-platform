using Merchora.Application;
using Merchora.Application.Rehearsal;

sealed class AnalyticsDemo
{
    readonly StoreScope scope=new(Guid.NewGuid(),Guid.NewGuid());
    readonly IdentityKey seller=new("demo","studio");
    readonly OrderSandbox book;

    public AnalyticsDemo()
    {
        var buyer=new IdentityKey("demo","buyer");
        var clock=new DemoClock {Time=new DateTimeOffset(2026,1,1,0,0,0,TimeSpan.Zero)};
        static ShopItem Item(string title,string price,int units)=>new(Guid.NewGuid(),Guid.NewGuid(),1,1,title,
            "","","","","ready-stock",1,[new(Guid.NewGuid(),"M","Sage",price,"SGD",units)]);
        var items=new[]{Item("Stoneware mug","12",20),Item("Tea bowl","18",17),Item("Linen coaster","6",0)};
        book=new(scope,seller,[buyer],items,clock);
        for(int day=0;day<30;day++)
        {
            if(day%3!=0&&day!=29)
            {
                var p=items[day%2];
                var v=p.Options[0];
                var id=Guid.NewGuid();
                var line=new RequestedLine(p.Id,p.DraftId,v.Id,1,1,day%4==1?2:1,v.Price,v.Currency);
                if(book.Place(scope,buyer,Guid.NewGuid(),new(id,"Demo home",[line],true))==null)
                    throw new InvalidOperationException("Sample order rejected");
                int revision=1;
                void Act(IdentityKey actor,string action)
                {
                    if(book.Decide(scope,actor,Guid.NewGuid(),new(id,revision++,action,true,"",
                        action=="ship"?"TEST-DEMO1234":""))==null)throw new InvalidOperationException(action);
                }
                Act(seller,"reserve");
                Act(buyer,"pay");
                if(day%7==0)Act(seller,"refund");
                else {Act(seller,"pack");Act(seller,"ship");Act(seller,"deliver");}
            }
            if(day<29)clock.Time=clock.Time.AddDays(1);
        }
    }

    public SellerDashboard? Read(int days)=>book.Dashboard(scope,seller,"SGD",days);
}
