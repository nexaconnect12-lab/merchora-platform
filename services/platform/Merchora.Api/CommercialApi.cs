using System.Text.Json.Serialization;
using Merchora.Application;
using Merchora.Application.Rehearsal;
using Merchora.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace Merchora.Api;

internal static class CommercialApi
{
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed record Confirm<T>(Guid Operation,bool Confirmed,[property:JsonRequired]T Input);
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed record Settle(Guid Order,int Revision,int PaymentRevision);

    private static IResult Response(object? result)=>result==null?Results.NotFound():Results.Ok(result);
    private static void Command<T>(RouteGroupBuilder group,string route,
        Func<CommercialJournal,IdentityKey,Guid,Guid,T,CancellationToken,Task<CommercialReceipt?>> run)
    {
        group.MapPost(route,async (Guid tenant,Confirm<T> body,HttpContext c,CommercialJournal journal,CancellationToken ct)=>{
            if(!IdentityClaims.TryRead(c.User,out var actor))return Results.Forbid();
            if(!body.Confirmed || body.Operation==Guid.Empty || body.Input==null)return Results.BadRequest();
            return Response(await run(journal,actor,tenant,body.Operation,body.Input,ct));
        }).WithMetadata(new RequestSizeLimitAttribute(4096));
    }

    private static void StoreCommand<T>(RouteGroupBuilder group,string route,
        Func<CommercialJournal,IdentityKey,StoreScope,Guid,T,CancellationToken,Task<CommercialReceipt?>> run)
    {
        group.MapPost(route,async (Guid tenant,Guid store,Confirm<T> body,HttpContext c,CommercialJournal journal,CancellationToken ct)=>{
            if(!IdentityClaims.TryRead(c.User,out var actor))return Results.Forbid();
            if(!body.Confirmed || body.Operation==Guid.Empty || body.Input==null)return Results.BadRequest();
            return Response(await run(journal,actor,new(tenant,store),body.Operation,body.Input,ct));
        }).WithMetadata(new RequestSizeLimitAttribute(4096));
    }

    public static void Map(WebApplication app)
    {
        var group=app.MapGroup("/api/commerce/simulation/{tenant:guid}").RequireAuthorization().RequireRateLimiting("api");
        group.MapGet("/billing",async (Guid tenant,HttpContext c,CommercialJournal journal,CancellationToken ct)=>
            IdentityClaims.TryRead(c.User,out var actor)?Response(await journal.Billing(actor,tenant,ct)):Results.Forbid());

        // Fixed fixture terms. No provider dispatch or client-supplied price, grant, fee or cost.
        Command<int>(group,"/trial",(j,a,t,op,revision,ct)=>
            j.Bill(a,t,op,new(revision,new("trial","SGD",0,1,10,true,false),true),ct));
        Command<int>(group,"/cancel",(j,a,t,op,revision,ct)=>j.Cancel(a,t,op,revision,ct));
        Command<Guid>(group,"/hold",(j,a,t,op,invoice,ct)=>j.Hold(a,t,op,new(invoice,1),ct));
        foreach(var action in new[]{"consume","release"})
            Command<Guid>(group,"/"+action,(j,a,t,op,hold,ct)=>j.Finish(a,t,op,
                new(hold,new("mock","deterministic-v1",TimeSpan.Zero,0,"SGD",null,1,action=="release"?"cancelled":null)),ct));

        var stores=group.MapGroup("/stores/{store:guid}");
        stores.MapGet("/history",async (Guid tenant,Guid store,HttpContext c,CommercialJournal journal,CancellationToken ct)=>
            IdentityClaims.TryRead(c.User,out var actor)?Response(await journal.History(actor,new(tenant,store),ct)):Results.Forbid());
        StoreCommand<StageProduct>(stores,"/stage",(j,a,k,op,x,ct)=>j.Stage(a,k,op,x,ct));
        StoreCommand<SyncProduct>(stores,"/sync",(j,a,k,op,x,ct)=>j.Sync(a,k,op,x,ct));
        StoreCommand<OrderStep>(stores,"/payment",(j,a,k,op,x,ct)=>j.Payment(a,k,op,x,ct));
        StoreCommand<Settle>(stores,"/statement",(j,a,k,op,x,ct)=>j.Statement(a,k,op,new(x.Order,x.Revision,x.PaymentRevision,200),ct));
    }
}
