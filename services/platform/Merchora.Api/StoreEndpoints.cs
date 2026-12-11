using System.Text.Json.Serialization;
using Merchora.Application;
using Merchora.Domain;

namespace Merchora.Api;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CreateStoreRequest(string? Name, string? Slug);

internal static class StoreEndpoints
{
    public static void MapStoreEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/tenants/{tenantId:guid}/stores").RequireAuthorization().RequireRateLimiting("api");
        group.MapPost("", async (Guid tenantId, CreateStoreRequest request, HttpContext context, IStores stores, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var identity)) return Results.Forbid();
            if (!Tenant.TryNormalizeName(request.Name, out var name) || !Store.TryNormalizeSlug(request.Slug, out var slug))
                return Results.BadRequest(new { error = "invalid_store_name_or_slug" });
            var result = await stores.CreateAsync(identity, tenantId, name, slug, ct);
            return result.Error switch
            {
                null => Results.Ok(result.Value),
                StoreCreationError.AccessDenied => Results.Forbid(),
                _ => Results.Conflict(new { error = "store_conflict" })
            };
        }).Produces<StoreView>().Produces(400).Produces(401).Produces(403).Produces(409).Produces(415).Produces(429);
        group.MapGet("/{storeId:guid}", async (Guid tenantId, Guid storeId, HttpContext context, IStores stores, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var identity)) return Results.Forbid();
            var store = await stores.FindAsync(identity, tenantId, storeId, ct);
            return store == null ? Results.NotFound() : Results.Ok(store);
        }).Produces<StoreView>().Produces(401).Produces(403).Produces(404).Produces(429);
    }
}
