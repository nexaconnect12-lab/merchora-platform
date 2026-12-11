using System.Text.Json.Serialization;
using Merchora.Application;
using Merchora.Domain;

namespace Merchora.Api;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ReplaceStoreConfigurationRequest(long? ExpectedRevision, string? Description, string? BusinessCountry,
    string? DefaultCurrency, string? PreferredLanguage, string? DeliveryPolicy, string? ReturnPolicy, string? CancellationPolicy);

internal static class StoreConfigurationEndpoints
{
    public static void MapStoreConfigurationEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/tenants/{tenantId:guid}/stores/{storeId:guid}/configuration").RequireAuthorization().RequireRateLimiting("api");
        group.MapGet("", async (Guid tenantId, Guid storeId, HttpContext context, IStoreConfigurations configs, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var identity)) return Results.Forbid();
            var value = await configs.FindAsync(identity, tenantId, storeId, ct);
            return value == null ? Results.NotFound() : Results.Ok(value);
        }).Produces<StoreConfigurationView>().Produces(401).Produces(403).Produces(404).Produces(429);
        group.MapPut("", async (Guid tenantId, Guid storeId, ReplaceStoreConfigurationRequest request, HttpContext context, IStoreConfigurations configs, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var identity)) return Results.Forbid();
            if (request.ExpectedRevision is not long revision || revision < 0 || revision == long.MaxValue ||
                !StoreConfigurationInput.TryCreate(request.Description, request.BusinessCountry, request.DefaultCurrency, request.PreferredLanguage,
                    request.DeliveryPolicy, request.ReturnPolicy, request.CancellationPolicy, out var input))
                return Results.BadRequest(new { error = "invalid_store_configuration" });
            var result = await configs.ReplaceAsync(identity, tenantId, storeId, revision, input, ct);
            return result.Error switch
            {
                null => Results.Ok(result.Value),
                ConfigurationError.AccessDenied => Results.NotFound(),
                _ => Results.Conflict(new { error = "configuration_revision_conflict" })
            };
        }).Produces<StoreConfigurationView>().Produces(400).Produces(401).Produces(403).Produces(404).Produces(409).Produces(415).Produces(429);
    }
}
