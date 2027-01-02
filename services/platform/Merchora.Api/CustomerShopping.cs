using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Merchora.Application;
using Merchora.Infrastructure;

namespace Merchora.Api;

internal static partial class CustomerShopping
{
    public static void Map(WebApplication app,bool enabled)
    {
        var section=app.Configuration.GetSection("CustomerShopping");
        if(section["Mode"]==null)return;
        var subjects=section.GetSection("Subjects").Get<string[]>()??[];
        if(!enabled||section["Mode"]!="Isolated"||
            !(app.Environment.IsDevelopment()||app.Environment.IsStaging())||
            !Guid.TryParse(section["Tenant"],out var tenant)||tenant==Guid.Empty||
            !Guid.TryParse(section["Store"],out var store)||store==Guid.Empty||
            string.IsNullOrWhiteSpace(section["SellerIssuer"])||string.IsNullOrWhiteSpace(section["SellerSubject"])||
            section["SellerIssuer"]==app.Configuration["CustomerIdentity:Issuer"]||
            subjects.Length is <1 or >100||subjects.Any(string.IsNullOrWhiteSpace))
            throw new InvalidOperationException("Invalid isolated customer shopping configuration.");
        var binding=new CustomerStore(tenant,store,new(section["SellerIssuer"]!,section["SellerSubject"]!));
        var group=app.MapGroup("/api/customer").RequireAuthorization("Customer").RequireRateLimiting("api");
        group.AddEndpointFilter(async (context,next)=>{
            var http=context.HttpContext;
            if(!IdentityClaims.TryRead(http.User,out var id)||!subjects.Contains(id.Subject,StringComparer.Ordinal))
                return Results.StatusCode(403);
            http.Items[typeof(CustomerStore)]=id;
            return await next(context);
        });
        var shops=MapSplit(app,group,section,binding,app.Configuration["CustomerIdentity:Issuer"]!);
        group.MapGet("/catalog",async (HttpContext http,IPreviewOrders orders,CancellationToken ct)=>{
            var result=await Browse((Studio)orders,binding,Buyer(http),ct);
            return result==null?Results.StatusCode(403):Results.Ok(result);
        });
        group.MapGet("/orders",(HttpContext http,IPreviewOrders orders,CancellationToken ct)=>
            Handle(http,(Studio)orders,binding,shops,ct));
        group.MapPost("/orders",(HttpContext http,IPreviewOrders orders,Purchase command,CancellationToken ct)=>
            Handle(http,(Studio)orders,binding,shops,ct,command))
            .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(8192));
        group.MapPost("/transition",(HttpContext http,IPreviewOrders orders,Transition command,CancellationToken ct)=>
            Handle(http,(Studio)orders,binding,shops,ct,move:command))
            .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(2048));
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    sealed record Pick(string Id,long Cents,int Quantity);
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    sealed record Purchase(Guid Id,string Address,Pick[] Lines,bool Confirmed);
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    sealed record Transition(Guid Id,int Revision,string Action,bool Confirmed);

    static async Task<IResult> Handle(HttpContext http,Studio studio,CustomerStore store,CustomerStore[] shops,CancellationToken ct,
        Purchase? buy=null,Transition? move=null)
    {
        var buyer=Buyer(http);
        var desk=await store.History(studio,buyer,ct);
        if(desk==null)return Results.StatusCode(403);
        if(buy!=null)
        {
            if(!buy.Confirmed||buy.Id==Guid.Empty||buy.Lines is not {Length:>=1 and <=10}||
                buy.Lines.Any(l=>l?.Id is not {Length:64}||l.Quantity is <1 or >99||l.Cents<=0))
                return Results.BadRequest();
            var offers=new Dictionary<string,RequestedLine>();
            // An exact retry uses the immutable purchase inputs even after stock or listing changes.
            var prior=desk.Orders.SingleOrDefault(o=>o.Id==buy.Id);
            if(prior!=null)
                foreach(var line in prior.Lines)offers.Add(Pin(store,buyer,line.Input),line.Input);
            else if(await Browse(studio,store,buyer,ct,offers)==null)return Results.StatusCode(403);
            var lines=new List<RequestedLine>();
            foreach(var pick in buy.Lines)
            {
                if(!offers.TryGetValue(pick.Id,out var line)||Cents(line.Price)!=pick.Cents)return Results.Conflict();
                lines.Add(line with {Quantity=pick.Quantity});
            }
            var request=new PreviewRequest(buy.Id,buy.Address,lines.ToArray(),true);
            if(!request.Valid())return Results.BadRequest();
            if(await store.Submit(studio,buyer,request,ct)!=SourceResult.Saved)return Results.Conflict();
        }
        if(move!=null)
        {
            if(!move.Confirmed||move.Action is not ("accept" or "cancel"))return Results.BadRequest();
            if(await store.Change(studio,buyer,new(move.Id,move.Revision,move.Action,true),ct)!=SourceResult.Saved)
                return Results.Conflict();
        }
        if(buy!=null||move!=null)desk=await store.History(studio,buyer,ct);
        if(desk==null)return Results.StatusCode(403);
        return Results.Ok(new {
            orders=desk.Orders.Select(r=>new {r.Id,store="Seller preview",r.Address,r.Status,r.HoldUntil,r.Revision,r.Tracking,
                r.Currency,total=checked((long)((r.Quote??r.Total)*100)),updated=r.History.Last().At,
                items=r.Lines.Select(l=>new {l.Title,label=l.Size+" · "+l.Color,l.Input.Quantity,cents=Cents(l.Input.Price)})}),
            notices=await Inbox(studio,shops,buyer,null,ct)
        });
    }

    static IdentityKey Buyer(HttpContext http)=>(IdentityKey)http.Items[typeof(CustomerStore)]!;
    static long Cents(string price)=>checked((long)(decimal.Parse(price,CultureInfo.InvariantCulture)*100));
    static string Pin(CustomerStore store,IdentityKey buyer,RequestedLine line)=>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new {
            domain="customer-catalog-v1",store.Tenant,store.Store,buyer,line=line with {Quantity=1}
        })));

    sealed record CouponOffer(string Code,string Id,long Cents);
    sealed record Option(string Id,string Label,long Cents,int? Stock)
    {
        [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
        public long? RegularCents {get;init;}
        [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
        public CouponOffer? Coupon {get;init;}
    }
    sealed record Product(string Store,string Title,string Category,string Description,byte[] Image,Option[] Options,string Currency);
    sealed record Catalog(string Name,bool More,List<Product> Products);

    static async Task<Catalog?> Browse(Studio studio,CustomerStore store,IdentityKey buyer,CancellationToken ct,
        Dictionary<string,RequestedLine>? offers=null,bool readyOnly=false)
    {
        var shop=await studio.PreviewShop(store.Sponsor,store.Tenant,store.Store,new(1),ct);
        if(shop==null)return null;
        var products=new List<Product>();
        foreach(var item in shop.Items)
        {
            if((readyOnly && item.Mode!="ready-stock") || item.Options.Any(v=>v.Currency!="THB"))continue;
            var image=await studio.VersionThumbnail(store.Sponsor,store.Tenant,store.Store,item.DraftId,item.Photo,ct);
            if(image==null)continue;
            var options=item.Options.Select(v=>{
                var line=new RequestedLine(item.Id,item.DraftId,v.Id,item.Revision,item.ListingRevision,1,v.Price,v.Currency);
                CouponOffer? coupon=null;
                if(readyOnly && v.Campaign is {} deal && line.Discounted(deal) is {Discount:not null} discounted)
                {
                    if(deal.Coupon=="")line=discounted;
                    else
                    {
                        var alternate=Pin(store,buyer,discounted);
                        offers?.Add(alternate,discounted);
                        coupon=new(deal.Coupon,alternate,Cents(discounted.Price));
                    }
                }
                var pin=Pin(store,buyer,line);
                offers?.Add(pin,line);
                return new Option(pin,v.Size+" · "+v.Color,Cents(line.Price),v.Available)
                    {Coupon=coupon,RegularCents=line.Discount==null?null:Cents(v.Price)};
            }).ToArray();
            products.Add(new(shop.Slug,item.Title,item.Category,item.Description,image.Bytes,options,"THB"));
        }
        return new(shop.Name,shop.More,products);
    }
}
