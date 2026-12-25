using Merchora.Application;
using Microsoft.AspNetCore.Mvc;

namespace Merchora.Api;

internal static class MerchandisingEndpoints
{
    public static void MapMerchandising(this RouteGroupBuilder drafts)
    {
        var group=drafts.MapGroup("/{id:guid}/merchandising");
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
