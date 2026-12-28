using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json.Serialization;
using Merchora.Application;
using Merchora.CustomerFixture;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Merchora.Tests.Live;

// One generated realm and one private store per fixture. No caller-selected grants or scope.
internal static class CustomerLink
{
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal record Pick(string Id,long Cents,int Quantity);
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal record Buy(Guid Id,string Address,Pick[] Lines);
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal record Move(Guid Id,int Revision,string Action);

    internal static async Task<WebApplication> Start(LiveStack stack,IdentityKey actor,StoreMember grant,string realm)
    {
        var tenant=grant.TenantId;
        var store=grant.StoreId;
        var binding=new CustomerStore(tenant,store,actor);
        var offers=new ConcurrentDictionary<string,RequestedLine>();
        var seen=new ConcurrentDictionary<(Guid,Guid),int>();
        var app=CustomerHost.Create(realm,out var group);
        static long Cents(string price)=>checked((long)(decimal.Parse(price,CultureInfo.InvariantCulture)*100));
        static string Label(string size,string color)=>size+" · "+color;
        async Task<IResult> Handle(HttpContext context,Buy? buy=null,Move? move=null,bool browse=false)
        {
            var ct=context.RequestAborted;
            var owner=binding.Owner(new(context.User.FindFirst("iss")!.Value,context.User.FindFirst("sub")!.Value));
            await using var db=stack.NewDb();
            using var objects=new PrivateObjects(LiveStack.Required("MERCHORA_LIVE_MEDIA_ENDPOINT"),
                LiveStack.Required("MERCHORA_LIVE_MEDIA_BUCKET"),LiveStack.Required("MERCHORA_LIVE_MEDIA_ACCESS"),
                LiveStack.Required("MERCHORA_LIVE_MEDIA_SECRET"),true);
            var studio=new Studio(db,new UserProfiles(db,TimeProvider.System),new MockCaptureSuggestions(),objects);
            if(browse)
            {
                var shop=await studio.PreviewShop(actor,tenant,store,new(1),ct);
                if(shop==null)return Results.Forbid();
                var products=new List<object>();
                foreach(var p in shop.Items)
                {
                    if(p.Options.Any(v=>v.Currency!="THB"))continue;
                    var image=await studio.VersionThumbnail(actor,tenant,store,p.DraftId,p.Photo,ct);
                    if(image==null)continue;
                    var options=p.Options.Select(v=>{
                        var line=new RequestedLine(p.Id,p.DraftId,v.Id,p.Revision,p.ListingRevision,1,v.Price,v.Currency);
                        var key=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                            System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(line)));
                        offers.TryAdd(key,line);
                        return new {id=key,label=Label(v.Size,v.Color),cents=Cents(v.Price),stock=v.Available};
                    }).ToArray();
                    products.Add(new {store=shop.Slug,p.Title,p.Category,p.Description,image=image.Bytes,options,currency="THB"});
                }
                return Results.Ok(new {shop.Name,shop.More,products});
            }
            if(buy!=null)
            {
                if(buy.Lines is not {Length:>=1 and <=10})return Results.BadRequest();
                var lines=new List<RequestedLine>();
                foreach(var pick in buy.Lines)
                {
                    if(pick?.Id==null || !offers.TryGetValue(pick.Id,out var pin) || Cents(pin.Price)!=pick.Cents)
                        return Results.Conflict();
                    lines.Add(pin with {Quantity=pick.Quantity});
                }
                var request=new PreviewRequest(buy.Id,buy.Address,lines.ToArray(),true);
                if(!request.Valid())return Results.BadRequest();
                if(await studio.RequestCore(actor,tenant,store,request,owner,ct)!=SourceResult.Saved)return Results.Conflict();
            }
            if(move!=null && move.Action!="read")
            {
                if(move.Action is not ("accept" or "cancel"))return Results.BadRequest();
                if(await studio.DecideCore(actor,tenant,store,new(move.Id,move.Revision,move.Action,true),owner,ct)
                    !=SourceResult.Saved)return Results.Conflict();
            }
            var desk=await studio.DeskCore(actor,tenant,store,owner,ct);
            if(desk==null)return Results.Forbid();
            if(move?.Action=="read")
            {
                if(!desk.Orders.Any(o=>o.Id==move.Id && o.Revision==move.Revision))return Results.Conflict();
                seen.AddOrUpdate((owner,move.Id),move.Revision,(_,old)=>Math.Max(old,move.Revision));
            }
            return Results.Ok(new {
                orders=desk.Orders.Select(r=>new {r.Id,store="Seller preview",r.Address,r.Status,r.Revision,r.Tracking,
                    r.Currency,total=checked((long)((r.Quote??r.Total)*100)),updated=r.History.Last().At,
                    items=r.Lines.Select(l=>new {l.Title,label=Label(l.Size,l.Color),l.Input.Quantity,cents=Cents(l.Input.Price)})}),
                notices=desk.Orders.SelectMany(r=>r.History.Select((h,i)=>new {orderId=r.Id,h.Status,revision=i+1,
                    updated=h.At,seen=seen.GetValueOrDefault((owner,r.Id))>i})).OrderByDescending(n=>n.updated)
            });
        }
        group.MapGet("/catalog",Task<IResult> (HttpContext c)=>Handle(c,browse:true));
        group.MapGet("/orders",Task<IResult> (HttpContext c)=>Handle(c));
        group.MapPost("/orders",(HttpContext c,Buy input)=>Handle(c,buy:input));
        group.MapPost("/transition",(HttpContext c,Move input)=>Handle(c,move:input));
        try {await app.StartAsync();return app;}
        catch {await app.DisposeAsync();throw;}
    }
}
