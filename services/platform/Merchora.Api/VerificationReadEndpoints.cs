using System.Security.Cryptography;
using System.Text.Json;
using Merchora.Application;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Features;

namespace Merchora.Api;

public sealed class VerificationReadCursor(TimeProvider clock)
{
    private readonly IDataProtector protector = new EphemeralDataProtectionProvider().CreateProtector("Merchora.VerificationReads.v1");
    private sealed record Payload(string Issuer, string Subject, Guid After, long Grant, long Declaration, long Expires);
    public string Protect(VerificationAuthentication actor, Guid after, long grant, long declaration)
        => protector.Protect(JsonSerializer.Serialize(new Payload(actor.Actor.Issuer, actor.Actor.Subject, after, grant, declaration, clock.GetUtcNow().AddMinutes(5).ToUnixTimeSeconds())));
    public bool TryRead(string value, VerificationAuthentication actor, out Guid after, out long grant, out long declaration)
    {
        after = default; grant = declaration = 0;
        if (value.Length is 0 or > 2048 || !value.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-')) return false;
        try
        {
            var payload = JsonSerializer.Deserialize<Payload>(protector.Unprotect(value));
            if (payload is null || payload.Issuer != actor.Actor.Issuer || payload.Subject != actor.Actor.Subject || payload.After == Guid.Empty ||
                payload.Grant < 0 || payload.Declaration < 0 || payload.Expires <= clock.GetUtcNow().ToUnixTimeSeconds()) return false;
            after = payload.After; grant = payload.Grant; declaration = payload.Declaration; return true;
        }
        catch (Exception error) when (error is CryptographicException or JsonException or FormatException) { return false; }
    }
}

internal static class VerificationReadEndpoints
{
    public static void MapVerificationReads(this WebApplication app)
    {
        var group = app.MapGroup("/api/admin/seller-verifications").RequireAuthorization(VerificationAdminSettings.Policy).RequireRateLimiting("api");
        group.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            if (context.HttpContext.Request.ContentLength is > 0 || context.HttpContext.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody == true)
                return Results.BadRequest(new { error = "invalid_verification_read" });
            return await next(context);
        });
        group.MapGet("", async (HttpContext context, IVerificationReads reads, VerificationReadCursor cursors, CancellationToken ct) =>
        {
            if (context.Items[typeof(VerificationAuthentication)] is not VerificationAuthentication actor) return Results.Forbid(authenticationSchemes: [VerificationAdminSettings.Scheme]);
            var query = context.Request.Query;
            if (query.Any(x => x.Key is not ("pageSize" or "after") || x.Value.Count != 1) ||
                (query.ContainsKey("pageSize") && (!int.TryParse(query["pageSize"], out var parsed) || parsed is < 1 or > 50)))
                return Results.BadRequest(new { error = "invalid_verification_pagination" });
            var size = query.ContainsKey("pageSize") ? int.Parse(query["pageSize"]!) : 20;
            Guid? after = null; long? grant = null, declaration = null;
            if (query.TryGetValue("after", out var value))
            {
                if (!cursors.TryRead(value.ToString(), actor, out var id, out var g, out var d)) return Results.BadRequest(new { error = "invalid_verification_cursor" });
                after = id; grant = g; declaration = d;
            }
            var result = await reads.ListAsync(actor, size, after, grant, declaration, ct);
            if (result.Denied) return Results.Forbid(authenticationSchemes: [VerificationAdminSettings.Scheme]);
            var page = result.Value!;
            return Results.Ok(new { page.Items, nextCursor = page.LastSellerId is { } last ? cursors.Protect(actor, last, result.GrantRevision, result.DeclarationRevision) : null });
        });
        group.MapGet("/{sellerId:guid}", async (Guid sellerId, HttpContext context, IVerificationReads reads, CancellationToken ct) =>
        {
            if (context.Items[typeof(VerificationAuthentication)] is not VerificationAuthentication actor) return Results.Forbid(authenticationSchemes: [VerificationAdminSettings.Scheme]);
            if (context.Request.Query.Count != 0) return Results.BadRequest(new { error = "invalid_verification_read" });
            var result = await reads.FindAsync(actor, sellerId, ct);
            if (result.Denied) return Results.Forbid(authenticationSchemes: [VerificationAdminSettings.Scheme]);
            return result.Value is null ? Results.NotFound() : Results.Ok(result.Value);
        });
    }
}
