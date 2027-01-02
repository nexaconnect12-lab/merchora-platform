using Merchora.Application;
using Microsoft.AspNetCore.Mvc;

namespace Merchora.Api;

internal static class MerchandisingEndpoints
{
    public static void MapMerchandising(this RouteGroupBuilder drafts)
    {
        drafts.MapPost("/catalog/rehearsals/decision",async (Guid tenantId,Guid storeId,OrderDecision input,HttpContext context,IPreviewOrders service,CancellationToken ct) =>
        {
            if(!IdentityClaims.TryRead(context.User,out var actor)) return Results.Forbid();
            if(!input.Valid()) return Results.BadRequest();
            return Result(await service.Decide(actor,tenantId,storeId,input,ct));
        }).WithMetadata(new RequestSizeLimitAttribute(2048));
        drafts.MapGet("/catalog/rehearsals",async (Guid tenantId,Guid storeId,HttpContext context,IPreviewOrders service,CancellationToken ct) =>
        {
            if(!IdentityClaims.TryRead(context.User,out var actor)) return Results.Forbid();
            var desk=await service.Desk(actor,tenantId,storeId,ct);
            return desk==null?Results.NotFound():Results.Ok(desk);
        });
        drafts.MapPost("/catalog/rehearsals",async (Guid tenantId,Guid storeId,PreviewRequest input,HttpContext context,IPreviewOrders service,CancellationToken ct) =>
        {
            if(!IdentityClaims.TryRead(context.User,out var actor)) return Results.Forbid();
            if(!input.Valid()) return Results.BadRequest();
            return Result(await service.Request(actor,tenantId,storeId,input,ct));
        }).WithMetadata(new RequestSizeLimitAttribute(8192));
        drafts.MapPost("/catalog/preview",async (Guid tenantId,Guid storeId,ShopQuery input,HttpContext context,IPrivateCatalog service,CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User,out var actor)) return Results.Forbid();
            if (!input.Valid()) return Results.BadRequest();
            var result=await service.PreviewShop(actor,tenantId,storeId,input,ct);
            return result==null?Results.NotFound():Results.Ok(result);
        }).WithMetadata(new RequestSizeLimitAttribute(2048));
        drafts.MapPost("/catalog/search",async (Guid tenantId,Guid storeId,CatalogQuery input,HttpContext context,IPrivateCatalog service,CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User,out var actor)) return Results.Forbid();
            if (!input.Valid()) return Results.BadRequest();
            var result=await service.SearchCatalog(actor,tenantId,storeId,input,ct);
            return result==null?Results.NotFound():Results.Ok(result);
        }).WithMetadata(new RequestSizeLimitAttribute(2048));
        drafts.MapPost("/catalog/batch",async (Guid tenantId,Guid storeId,CatalogBatch input,HttpContext context,IPrivateCatalog service,CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User,out var actor)) return Results.Forbid();
            if (!input.Valid()) return Results.BadRequest();
            return Result(await service.BatchCatalog(actor,tenantId,storeId,input,ct));
        }).WithMetadata(new RequestSizeLimitAttribute(8192));
        var group=drafts.MapGroup("/{id:guid}/merchandising");
        group.MapPost("/listing",async (Guid tenantId,Guid storeId,Guid id,ListingCommand input,HttpContext context,IMerchandising service,CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User,out var actor)) return Results.Forbid();
            if (!input.Valid()) return Results.BadRequest();
            return Result(await service.ReviewListing(actor,tenantId,storeId,id,input,ct));
        }).WithMetadata(new RequestSizeLimitAttribute(4096));
        group.MapPost("/convert",async (Guid tenantId,Guid storeId,Guid id,ConvertProduct input,HttpContext context,IMerchandising service,CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User,out var actor)) return Results.Forbid();
            if (!input.Valid()) return Results.BadRequest();
            return Result(await service.ConvertDraft(actor,tenantId,storeId,id,input,ct));
        }).WithMetadata(new RequestSizeLimitAttribute(4096));
        group.MapPost("/quote",async (Guid tenantId,Guid storeId,Guid id,SaveQuote input,HttpContext context,IMerchandising service,CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User,out var actor)) return Results.Forbid();
            if (!input.Valid()) return Results.BadRequest();
            return Result(await service.RecordQuote(actor,tenantId,storeId,id,input,ct));
        }).WithMetadata(new RequestSizeLimitAttribute(4096));
        group.MapPost("/price",async (Guid tenantId,Guid storeId,Guid id,SavePrice input,HttpContext context,IMerchandising service,CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User,out var actor)) return Results.Forbid();
            if (!input.Valid()) return Results.BadRequest();
            return Result(await service.RecordPrice(actor,tenantId,storeId,id,input,ct));
        }).WithMetadata(new RequestSizeLimitAttribute(4096));
        group.MapPost("/promotion",async (Guid tenantId,Guid storeId,Guid id,PromotionCommand input,HttpContext context,IMerchandising service,CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User,out var actor)) return Results.Forbid();
            if (!input.Valid()) return Results.BadRequest();
            return Result(await service.Promote(actor,tenantId,storeId,id,input,ct));
        }).WithMetadata(new RequestSizeLimitAttribute(4096));
        group.MapPost("/supply",async (Guid tenantId,Guid storeId,Guid id,SupplyCommand input,HttpContext context,IMerchandising service,CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User,out var actor)) return Results.Forbid();
            if (!input.Valid()) return Results.BadRequest();
            return Result(await service.Supply(actor,tenantId,storeId,id,input,ct));
        }).WithMetadata(new RequestSizeLimitAttribute(4096));
        group.MapPost("/returns",async (Guid tenantId,Guid storeId,Guid id,ReturnAction input,HttpContext context,IMerchandising service,CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User,out var actor)) return Results.Forbid();
            if (!input.Valid()) return Results.BadRequest();
            return Result(await service.InspectReturn(actor,tenantId,storeId,id,input,ct));
        }).WithMetadata(new RequestSizeLimitAttribute(4096));
        group.MapPost("/stock",async (Guid tenantId,Guid storeId,Guid id,CountStock input,HttpContext context,IMerchandising service,CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User,out var actor)) return Results.Forbid();
            if (!input.Valid()) return Results.BadRequest();
            return Result(await service.RecordStock(actor,tenantId,storeId,id,input,ct));
        }).WithMetadata(new RequestSizeLimitAttribute(4096));
        group.MapGet("",async (Guid tenantId,Guid storeId,Guid id,HttpContext context,IMerchandising service,CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User,out var actor)) return Results.Forbid();
            var result=await service.Workspace(actor,tenantId,storeId,id,ct);
            return result == null ? Results.NotFound() : Results.Ok(result);
        });
        group.MapPost("/variant",async (Guid tenantId,Guid storeId,Guid id,SaveVariant input,HttpContext context,IMerchandising service,CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User,out var actor)) return Results.Forbid();
            if (!input.Valid()) return Results.BadRequest();
            return Result(await service.ChangeVariant(actor,tenantId,storeId,id,input,ct));
        }).WithMetadata(new RequestSizeLimitAttribute(2048));
    }

    private static IResult Result(SourceResult result) => result switch
    {
        SourceResult.Saved => Results.Ok(new {saved=true}),
        SourceResult.Conflict => Results.Conflict(),
        _ => Results.NotFound()
    };
}
