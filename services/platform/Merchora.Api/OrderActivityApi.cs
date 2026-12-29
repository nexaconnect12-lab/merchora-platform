using System.Text.Json.Serialization;
using Merchora.Application;
using Merchora.Infrastructure;

namespace Merchora.Api;

internal static partial class CustomerShopping
{
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record ReadActivity(string Key,Guid OrderId,int StoreNumber,int Revision,bool Confirmed);

    private static bool ValidKey(string? key)=>key is {Length:64} && key.All(char.IsAsciiHexDigitUpper);

    private static async Task<OrderActivity[]> Inbox(Studio studio,CustomerStore[] shops,IdentityKey buyer,
        string? key,CancellationToken ct)
    {
        var notices=new List<OrderActivity>();
        for(var i=0;i<shops.Length;i++)
        {
            var items=await studio.Activity(shops[i],buyer,i+1,key,ct);
            if(items!=null)notices.AddRange(items);
        }
        return notices.OrderByDescending(n=>n.Updated).ThenBy(n=>n.Key,StringComparer.Ordinal).ToArray();
    }

    private static void MapActivity(WebApplication app,RouteGroupBuilder group,CustomerStore[] shops)
    {
        group.MapGet("/activity",async (HttpContext c,IPreviewOrders orders,CancellationToken ct)=>
            Results.Ok(new {notices=await Inbox((Studio)orders,shops,Buyer(c),null,ct)}));
        group.MapGet("/activity/{key}",async Task<IResult> (string key,HttpContext c,IPreviewOrders orders,CancellationToken ct)=>{
            if(!ValidKey(key))return Results.NotFound();
            var result=await Inbox((Studio)orders,shops,Buyer(c),key,ct);
            return result.Length==1?Results.Ok(result[0]):Results.NotFound();
        });
        group.MapPost("/activity/read",async Task<IResult> (ReadActivity input,HttpContext c,IPreviewOrders orders,CancellationToken ct)=>{
            if(!input.Confirmed || !ValidKey(input.Key) || input.StoreNumber<1 || input.StoreNumber>shops.Length)
                return Results.BadRequest();
            var ok=await ((Studio)orders).Acknowledge(shops[input.StoreNumber-1],Buyer(c),input.OrderId,input.Key,input.Revision,ct);
            return ok?Results.Ok(new {input.Key,input.Revision}):Results.NotFound();
        }).WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(1024));

        var seller=app.MapGroup("/api/commerce/simulation/{tenant:guid}/stores/{store:guid}/alerts")
            .RequireAuthorization().RequireRateLimiting("api");
        CustomerStore? Scope(Guid tenant,Guid store,HttpContext c)=>
            shops.Any(s=>s.Tenant==tenant && s.Store==store)&&IdentityClaims.TryRead(c.User,out var actor)
                ?new(tenant,store,actor):null;
        seller.MapGet("",async Task<IResult> (Guid tenant,Guid store,HttpContext c,IPreviewOrders orders,CancellationToken ct)=>{
            if(Scope(tenant,store,c) is not {} scope)return Results.NotFound();
            var alerts=await ((Studio)orders).Activity(scope,null,1,null,ct);
            return alerts==null?Results.NotFound():Results.Ok(new {notices=alerts});
        });
        seller.MapPost("",async Task<IResult> (Guid tenant,Guid store,ReadActivity input,HttpContext c,
            IPreviewOrders orders,CancellationToken ct)=>{
            if(!input.Confirmed || !ValidKey(input.Key) || input.StoreNumber!=1)return Results.BadRequest();
            if(Scope(tenant,store,c) is not {} scope)return Results.NotFound();
            return await ((Studio)orders).Acknowledge(scope,null,input.OrderId,input.Key,input.Revision,ct)
                ?Results.Ok(new {input.Key,input.Revision}):Results.NotFound();
        }).WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(1024));
    }
}
