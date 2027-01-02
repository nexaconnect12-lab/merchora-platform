using Merchora.Application;
using Merchora.Infrastructure;

namespace Merchora.Api;

internal static partial class CustomerShopping
{
    static void MapSellerPayments(WebApplication app,CustomerStore[] shops)
    {
        var seller=app.MapGroup("/api/commerce/simulation/{tenant:guid}/stores/{store:guid}/split-payments")
            .RequireAuthorization().RequireRateLimiting("api");
        bool Configured(Guid tenant,Guid store)=>shops.Any(s=>s.Tenant==tenant && s.Store==store);

        app.MapGet("/api/commerce/simulation/{tenant:guid}/stores/{store:guid}/analytics/{days:int}",
            async Task<IResult> (Guid tenant,Guid store,int days,HttpContext http,IPreviewOrders orders,CancellationToken ct)=>{
                http.Response.Headers.CacheControl="private, no-store";
                if(!Configured(tenant,store)||!IdentityClaims.TryRead(http.User,out var actor))return Results.NotFound();
                var report=await ((Studio)orders).Analytics(actor,tenant,store,days,ct);
                return report==null?Results.NotFound():Results.Ok(report);
            }).RequireAuthorization().RequireRateLimiting("api");

        seller.MapPost("",async Task<IResult> (Guid tenant,Guid store,SellerAdjustment input,HttpContext http,
            IPreviewOrders orders,CancellationToken ct)=>{
            if(!Configured(tenant,store)||!IdentityClaims.TryRead(http.User,out var actor))return Results.NotFound();
            if(!input.Confirmed || input.Operation==Guid.Empty || input.Child==Guid.Empty ||
                input.Revision<1 || input.Action is not ("refund" or "settle") || input.Cents<=0)return Results.BadRequest();
            return await ((Studio)orders).AdjustSplit(actor,tenant,store,input,ct) switch
            {
                SourceResult.Saved=>Results.Ok(new {input.Operation,input.Child}),
                SourceResult.Missing=>Results.NotFound(),
                _=>Results.Conflict()
            };
        }).WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(2048));

        seller.MapGet("",async Task<IResult> (Guid tenant,Guid store,HttpContext http,IPreviewOrders orders,CancellationToken ct)=>{
            if(!Configured(tenant,store)||!IdentityClaims.TryRead(http.User,out var actor)||
                await orders.Desk(actor,tenant,store,ct) is not {CanConfirm:true} desk)return Results.NotFound();
            var lines=desk.Orders.Where(r=>r.Payment!=null).Select(r=>{
                var p=r.Payment!;
                var pending=p.Captured-p.Refunded-p.Fee-p.Net;
                var matched=IsolatedPayments.Matches(p,r.Total);
                return new {r.Id,r.Revision,r.Status,r.ReturnState,p.Captured,p.Refunded,p.Fee,p.Net,p.Settled,pending,matched,
                    entries=p.Entries.Select(e=>new {e.Operation,e.Action,e.Cents,e.At})};
            }).ToArray();
            return Results.Ok(new {currency="THB",captured=lines.Sum(l=>l.Captured),refunded=lines.Sum(l=>l.Refunded),
                fee=lines.Sum(l=>l.Fee),net=lines.Sum(l=>l.Net),pending=lines.Sum(l=>l.pending),
                matched=lines.All(l=>l.matched),lines});
        });
    }
}
