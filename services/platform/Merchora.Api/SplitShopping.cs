using System.Text.Json.Serialization;
using Merchora.Application;
using Merchora.Infrastructure;

namespace Merchora.Api;

internal static partial class CustomerShopping
{
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    sealed record Basket(Guid Id,string Address,Pick[][] Stores,bool Confirmed);

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    sealed record Cancellation(Guid Child,int Revision,bool Confirmed);

    static CustomerStore[] MapSplit(WebApplication app,RouteGroupBuilder group,IConfigurationSection section,CustomerStore first,string issuer)
    {
        var directory=new List<CustomerStore>{first};
        foreach(var partner in section.GetSection("Partners").GetChildren())
        {
            if(directory.Count>=5 || !Guid.TryParse(partner["Tenant"],out var tenant) || tenant==Guid.Empty ||
                !Guid.TryParse(partner["Store"],out var store) || store==Guid.Empty ||
                directory.Any(s=>s.Tenant==tenant && s.Store==store) ||
                string.IsNullOrWhiteSpace(partner["SellerIssuer"]) || partner["SellerIssuer"]==issuer ||
                string.IsNullOrWhiteSpace(partner["SellerSubject"]))
                throw new InvalidOperationException("Invalid isolated partner store.");
            directory.Add(new(tenant,store,new(partner["SellerIssuer"]!,partner["SellerSubject"]!)));
        }
        MapActivity(app,group,directory.ToArray());
        if(directory.Count==1)return directory.ToArray();
        var shops=directory.ToArray();
        MapSellerPayments(app,shops);
        group.MapPost("/split/{id:guid}/charge",async Task<IResult> (Guid id,SplitCharge charge,HttpContext http,
            IPreviewOrders orders,CancellationToken ct)=>{
            if(!IsolatedPayments.Valid(charge))return Results.BadRequest();
            var studio=(Studio)orders;
            var buyer=Buyer(http);
            var result=await studio.ChargeSplit(buyer,id,shops,charge,ct);
            if(result==SourceResult.Missing)return Results.NotFound();
            if(result!=SourceResult.Saved)return Results.Conflict();
            var receipt=await studio.RecoverCheckout(buyer,id,shops,ct);
            return receipt==null?Results.NotFound():Summary(id,receipt);
        }).WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(4096));
        group.MapGet("/split/catalog",async Task<IResult> (HttpContext http,IPreviewOrders orders,CancellationToken ct)=>{
            var catalogs=new List<Catalog>();
            foreach(var shop in shops)
            {
                var catalog=await Browse((Studio)orders,shop,Buyer(http),ct,readyOnly:true);
                if(catalog==null)return Results.StatusCode(403);
                catalogs.Add(catalog);
            }
            return Results.Ok(catalogs);
        });
        group.MapGet("/split/{id:guid}",async Task<IResult> (Guid id,HttpContext http,IPreviewOrders orders,CancellationToken ct)=>{
            var receipts=await ((Studio)orders).RecoverCheckout(Buyer(http),id,shops,ct);
            return receipts==null?Results.NotFound():Summary(id,receipts);
        });
        group.MapPost("/split/{id:guid}/return",async Task<IResult> (Guid id,Cancellation command,HttpContext http,
            IPreviewOrders orders,CancellationToken ct)=>{
            if(!command.Confirmed || command.Child==Guid.Empty || command.Revision<=0)return Results.BadRequest();
            var studio=(Studio)orders;
            var buyer=Buyer(http);
            var shop=shops.SingleOrDefault(s=>Studio.ChildId(id,s,buyer)==command.Child);
            if(shop==null || await studio.RecoverCheckout(buyer,id,shops,ct)==null)return Results.NotFound();
            var result=await shop.Change(studio,buyer,new(command.Child,command.Revision,"return",true),ct);
            if(result!=SourceResult.Saved)return Results.Conflict();
            var after=await studio.RecoverCheckout(buyer,id,shops,ct);
            return after==null?Results.NotFound():Summary(id,after);
        }).WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(2048));
        group.MapPost("/split/{id:guid}/cancel",async Task<IResult> (Guid id,Cancellation command,HttpContext http,
            IPreviewOrders orders,CancellationToken ct)=>{
            if(!command.Confirmed || command.Child==Guid.Empty || command.Revision<=0)return Results.BadRequest();
            var studio=(Studio)orders;
            var buyer=Buyer(http);
            var before=await studio.RecoverCheckout(buyer,id,shops,ct);
            if(before==null)return Results.NotFound();
            var index=Array.FindIndex(before,r=>r.Id==command.Child);
            if(index<0)return Results.NotFound();
            // The child revision is the operation key. A lost response or concurrent retry
            // succeeds only for the same terminal transition from that exact revision.
            if(before[index].Revision==command.Revision && before[index].Status is "Requested" or "Accepted")
                await shops[index].Change(studio,buyer,new(command.Child,command.Revision,"cancel",true),ct);
            var after=await studio.RecoverCheckout(buyer,id,shops,ct);
            if(after==null)return Results.NotFound();
            return after[index].Status=="Cancelled" && after[index].Revision-1==command.Revision
                ?Summary(id,after):Results.Conflict();
        }).WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(2048));
        group.MapPost("/split",(Basket basket,HttpContext http,IPreviewOrders orders,CancellationToken ct)=>
            SubmitSplit((Studio)orders,shops,Buyer(http),basket,ct))
            .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(16384));
        return shops;
    }

    static async Task<IResult> SubmitSplit(Studio studio,CustomerStore[] shops,IdentityKey buyer,Basket basket,CancellationToken ct)
    {
        if(!basket.Confirmed || basket.Id==Guid.Empty || basket.Stores?.Length!=shops.Length ||
            basket.Stores.Any(p=>p is not {Length:>=1 and <=10} ||
                p.Any(l=>l?.Id is not {Length:64} || l.Quantity is <1 or >99 || l.Cents<=0)))
            return Results.BadRequest();
        var prior=await studio.RecoverCheckout(buyer,basket.Id,shops,ct);
        var parts=new List<(CustomerStore,PreviewRequest)>();
        for(var i=0;i<shops.Length;i++)
        {
            var shop=shops[i];
            var offers=new Dictionary<string,RequestedLine>();
            if(prior!=null)
                foreach(var line in prior[i].Lines)offers.Add(Pin(shop,buyer,line.Input),line.Input);
            else if(await Browse(studio,shop,buyer,ct,offers,true)==null)return Results.StatusCode(403);
            var lines=new List<RequestedLine>();
            foreach(var pick in basket.Stores[i])
            {
                if(!offers.TryGetValue(pick.Id,out var line)||Cents(line.Price)!=pick.Cents)return Results.Conflict();
                lines.Add(line with {Quantity=pick.Quantity});
            }
            var request=new PreviewRequest(basket.Id,basket.Address,lines.ToArray(),true);
            if(!request.Valid())return Results.BadRequest();
            parts.Add((shop,request));
        }
        if(await studio.Checkout(buyer,basket.Id,parts.ToArray(),ct)!=SourceResult.Saved)return Results.Conflict();
        var receipts=await studio.RecoverCheckout(buyer,basket.Id,shops,ct);
        return receipts==null?Results.NotFound():Summary(basket.Id,receipts);
    }

    static IResult Summary(Guid id,PreviewReceipt[] receipts)
    {
        var cancelled=receipts.Count(r=>r.Status=="Cancelled");
        return Results.Ok(new {id,cancelled,partialCancellation=cancelled>0 && cancelled<receipts.Length,
            orders=receipts.Select((r,index)=>new {index,r.Id,r.Status,r.Revision,r.HoldUntil,r.Currency,
                r.ReturnState,r.History,settled=r.Payment?.Settled??false,
                captured=r.Payment?.Captured??0,refunded=r.Payment?.Refunded??0,
                captureOperation=r.Payment?.Entries[0].Operation,
                total=checked((long)(r.Total*100)),r.Tracking,
                items=r.Lines.Select(l=>new {l.Title,l.Size,l.Color,l.Input.Quantity,cents=Cents(l.Input.Price)})})});
    }
}
