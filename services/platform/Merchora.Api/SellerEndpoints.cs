using System.Text.Json.Serialization;
using Merchora.Application;
using Merchora.Domain;

namespace Merchora.Api;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SellerOnboardingRequest(string? BusinessName);

internal static class SellerEndpoints
{
    public static void MapSellerEndpoints(this WebApplication app)
    {
        var seller = app.MapGroup("/api/seller").RequireAuthorization().RequireRateLimiting("api");
        seller.MapGet("/profile", async (HttpContext context, ISellerOnboarding onboarding, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var identity)) return Results.Forbid();
            var profile = await onboarding.FindAsync(identity, ct);
            return profile == null ? Results.NotFound() : Results.Ok(profile);
        }).Produces<SellerOnboardingView>().Produces(401).Produces(403).Produces(404).Produces(429);
        seller.MapPost("/onboarding", async (SellerOnboardingRequest request, HttpContext context, ISellerOnboarding onboarding, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var identity)) return Results.Forbid();
            if (!Tenant.TryNormalizeName(request.BusinessName, out var name))
                return Results.BadRequest(new { error = "Business name must contain 1–160 characters without control characters." });
            var result = await onboarding.OnboardAsync(identity, name, ct);
            return result.Error switch
            {
                null => Results.Ok(result.Value),
                OnboardingError.AccessDenied => Results.Forbid(),
                OnboardingError.ProfileRequired => Results.Conflict(new { error = "profile_required" }),
                _ => Results.Conflict(new { error = "business_name_conflict" })
            };
        }).Produces<SellerOnboardingView>().Produces(400).Produces(401).Produces(403).Produces(409).Produces(415).Produces(429);
        app.MapGet("/api/tenants/{tenantId:guid}", async (Guid tenantId, HttpContext context, ISellerOnboarding onboarding, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var identity)) return Results.Forbid();
            var tenant = await onboarding.FindOwnedTenantAsync(identity, tenantId, ct);
            return tenant == null ? Results.NotFound() : Results.Ok(tenant);
        }).RequireAuthorization().RequireRateLimiting("api").Produces<TenantView>().Produces(401).Produces(403).Produces(404).Produces(429);
    }
}
