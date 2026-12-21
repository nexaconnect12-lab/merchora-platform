using Merchora.Application;
using Microsoft.AspNetCore.Mvc;

namespace Merchora.Api;

internal static class StudioEndpoints
{
    public static void MapStudio(this WebApplication app)
    {
        var group = app.MapGroup("/api/tenants/{tenantId:guid}/stores/{storeId:guid}/studio/drafts")
            .RequireAuthorization().RequireRateLimiting("api");
        group.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            return await next(context);
        });
        group.MapGet("", async (Guid tenantId, Guid storeId, HttpContext context, IStudio studio, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var actor)) return Results.Forbid();
            var list = await studio.List(actor, tenantId, storeId, ct);
            return list == null ? Results.NotFound() : Results.Ok(list);
        });
        group.MapGet("/{id:guid}", async (Guid tenantId, Guid storeId, Guid id, HttpContext context, IStudio studio, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var actor)) return Results.Forbid();
            var draft = await studio.Read(actor, tenantId, storeId, id, ct);
            return draft == null ? Results.NotFound() : Results.Ok(draft);
        });
        group.MapPut("/{id:guid}", async (Guid tenantId, Guid storeId, Guid id, SaveDraft input, HttpContext context, IStudio studio, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var actor)) return Results.Forbid();
            if (!input.Valid || id == Guid.Empty) return Results.BadRequest();
            var result = await studio.Save(actor, tenantId, storeId, id, input, ct);
            if (!result.Allowed) return Results.NotFound();
            return result.Saved == null ? Results.Conflict() : Results.Ok(result.Saved);
        }).WithMetadata(new RequestSizeLimitAttribute(270000));
    }
}
