using System.Globalization;
using System.Text;
using System.Text.Json;
using Merchora.Application;
using Merchora.Domain;
using Microsoft.AspNetCore.Http.Features;

namespace Merchora.Api;

public sealed class VerificationCommandEndpoint;

public static class VerificationCommandWire
{
    public static bool Id(string? value, out Guid id) => Guid.TryParseExact(value, "D", out id) && id != Guid.Empty && value == id.ToString("D");
    public static VerificationDecisionRequest? Parse(Guid sellerId, ReadOnlyMemory<byte> body)
    {
        try
        {
            if (body.Length > 2048) return null;
            var text = new UTF8Encoding(false, true).GetString(body.Span);
            using var json = JsonDocument.Parse(text, new() { MaxDepth = 2 });
            if (json.RootElement.ValueKind != JsonValueKind.Object) return null;
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var field in json.RootElement.EnumerateObject())
                if (field.Value.ValueKind != JsonValueKind.String || !values.TryAdd(field.Name, field.Value.GetString()!)) return null;
            if (values.Count != 5 || !values.Keys.Order(StringComparer.Ordinal).SequenceEqual(new[] { "caseId", "command", "expectedRevision", "operationId", "reasonCode" })) return null;
            var revision = values["expectedRevision"]; var reason = values["reasonCode"]; var command = values["command"];
            if (!Id(values["operationId"], out var operationId) || !Id(values["caseId"], out var caseId) ||
                revision.Length is 0 or > 19 || (revision.Length > 1 && revision[0] == '0') || !revision.All(char.IsAsciiDigit) ||
                !long.TryParse(revision, NumberStyles.None, CultureInfo.InvariantCulture, out var expected) || expected == long.MaxValue ||
                !Enum.TryParse<VerificationCommand>(command, out var named) || !Enum.IsDefined(named) || named.ToString() != command ||
                reason.Length is 0 or > 64 || !char.IsAsciiLetterLower(reason[0]) || !reason.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '_')) return null;
            return new(operationId, sellerId, caseId, expected, named, reason);
        }
        catch (Exception error) when (error is JsonException or DecoderFallbackException) { return null; }
    }
    public static object Receipt(VerificationReceipt receipt) => new { receipt.EventId, receipt.OperationId, receipt.SellerId, receipt.CaseId,
        revision = receipt.Revision.ToString(CultureInfo.InvariantCulture), decidedAt = receipt.DecidedAt.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", CultureInfo.InvariantCulture) };
}

public static class VerificationCommandEndpoints
{
    public static IResult Error(int status, string code) => Results.Json(new { error = code }, statusCode: status);
    private static IResult Failure(VerificationPersistenceError error) => error switch
    {
        VerificationPersistenceError.Denied => Error(403, "access_denied"),
        VerificationPersistenceError.Unavailable => Error(404, "case_unavailable"),
        VerificationPersistenceError.OperationConflict => Error(409, "operation_conflict"),
        VerificationPersistenceError.RevisionConflict or VerificationPersistenceError.DecisionConflict => Error(409, "decision_conflict"),
        _ => Error(400, "invalid_decision")
    };
    public static void MapVerificationCommands(this WebApplication app)
    {
        var group = app.MapGroup("/api/admin/seller-verifications").RequireAuthorization(VerificationAdminSettings.Policy)
            .RequireRateLimiting("api").WithMetadata(new VerificationCommandEndpoint());
        group.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            if (http.Request.Query.Count != 0) return Error(400, "invalid_decision");
            if (http.Request.Method == "GET" && (http.Request.ContentLength is > 0 || http.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody == true))
                return Error(400, "invalid_decision");
            return await next(context);
        });
        group.MapGet("/{sellerId}/decision-context", async (string sellerId, HttpContext http, IVerificationCommands commands, CancellationToken ct) =>
        {
            if (!VerificationCommandWire.Id(sellerId, out var seller)) return Error(400, "invalid_decision");
            var result = await commands.ContextAsync(seller, Actor(http), ct);
            if (result.Error is { } error) return Failure(error);
            var value = result.Value!;
            return Results.Ok(new { value.SellerId, value.CaseId, value.Status, revision = value.Revision.ToString(CultureInfo.InvariantCulture), value.Actions });
        });
        group.MapGet("/{sellerId}/decisions/{operationId}", async (string sellerId, string operationId, HttpContext http, IVerificationCommands commands, CancellationToken ct) =>
        {
            if (!VerificationCommandWire.Id(sellerId, out var seller) || !VerificationCommandWire.Id(operationId, out var operation)) return Error(400, "invalid_decision");
            var result = await commands.ReceiptAsync(seller, operation, Actor(http), ct);
            return result.Error is { } error ? Failure(error) : Results.Ok(new { receipt = VerificationCommandWire.Receipt(result.Value!) });
        });
        group.MapPost("/{sellerId}/decisions", async (string sellerId, HttpContext http, IVerificationCommands commands, CancellationToken ct) =>
        {
            if (!VerificationCommandWire.Id(sellerId, out var seller)) return Error(400, "invalid_decision");
            if (!string.Equals(http.Request.ContentType?.Split(';')[0].Trim(), "application/json", StringComparison.OrdinalIgnoreCase)) return Error(415, "unsupported_media");
            if (http.Request.ContentLength is > 2048) return Error(413, "request_too_large");
            using var buffer = new MemoryStream(); var chunk = new byte[512];
            for (;;)
            {
                var count = await http.Request.Body.ReadAsync(chunk.AsMemory(), ct); if (count == 0) break;
                if (buffer.Length + count > 2048) return Error(413, "request_too_large");
                buffer.Write(chunk, 0, count);
            }
            var request = VerificationCommandWire.Parse(seller, buffer.ToArray());
            if (request is null) return Error(400, "invalid_decision");
            var result = await commands.DecideAsync(request, Actor(http), ct);
            return result.Error is { } error ? Failure(error) : Results.Ok(new { receipt = VerificationCommandWire.Receipt(result.Receipt!), result.Replayed });
        });
    }
    private static VerificationAuthentication Actor(HttpContext http) => (VerificationAuthentication)http.Items[typeof(VerificationAuthentication)]!;

    public static async Task Boundary(HttpContext http, RequestDelegate next)
    {
        if (http.GetEndpoint()?.Metadata.GetMetadata<VerificationCommandEndpoint>() is null) { await next(http); return; }
        http.Response.Headers.CacheControl = "no-store";
        var original = http.RequestAborted;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(original); deadline.CancelAfter(TimeSpan.FromSeconds(10));
        http.RequestAborted = deadline.Token;
        try
        {
            await next(http);
            if (!http.Response.HasStarted && http.Response.StatusCode is 401 or 403)
                await Error(http.Response.StatusCode, http.Response.StatusCode == 401 ? "invalid_authentication" : "access_denied").ExecuteAsync(http);
        }
        catch (Exception error)
        {
            http.RequestAborted = original;
            if (http.Response.HasStarted || original.IsCancellationRequested) { http.Abort(); return; }
            var status = error is BadHttpRequestException bad && bad.StatusCode is 400 or 413 or 415 ? bad.StatusCode : 503;
            await Error(status, status switch { 400 => "invalid_decision", 413 => "request_too_large", 415 => "unsupported_media", _ => "decision_unavailable" }).ExecuteAsync(http);
        }
        finally { http.RequestAborted = original; }
    }
}
