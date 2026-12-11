using Merchora.Application;
using Merchora.Domain;

namespace Merchora.Api;

internal static class StoreDiscoveryEndpoints
{
    public static void MapStoreDiscoveryEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/seller").RequireAuthorization().RequireRateLimiting("api");
        group.MapGet("/stores", async (int? pageSize, string? afterSlug, HttpContext context, IStoreDiscovery discovery, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var identity)) return Results.Forbid();
            var size = pageSize ?? 20;
            if (size is < 1 or > 100 || (afterSlug != null &&
                (!Store.TryNormalizeSlug(afterSlug, out var normalized) || normalized != afterSlug)))
                return Results.BadRequest(new { error = "invalid_store_pagination" });
            return Results.Ok(await discovery.ListAsync(identity, size, afterSlug, ct));
        }).Produces<StorePage>().Produces(400).Produces(401).Produces(403).Produces(429);
        group.MapGet("/dashboard", async (HttpContext context, IStoreDiscovery discovery, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var identity)) return Results.Forbid();
            return Results.Ok(await discovery.SummarizeAsync(identity, ct));
        }).Produces<StoreDashboardSummary>().Produces(401).Produces(403).Produces(429);
    }
}
