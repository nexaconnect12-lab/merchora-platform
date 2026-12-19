using System.Globalization;
using System.Text.Json;
using System.Threading.RateLimiting;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Infrastructure;
using Microsoft.AspNetCore.Http.Features;

namespace Merchora.Api;

public static class ReviewV2Host
{
    public static async Task RunAsync(WebApplicationBuilder builder, ReviewV2Settings settings)
    {
        foreach (var category in new[] { "Microsoft.AspNetCore.Hosting.Diagnostics", "Microsoft.AspNetCore.Authentication", "Microsoft.IdentityModel", "System.Net.Http.HttpClient" })
            builder.Logging.AddFilter(category, LogLevel.None);
        builder.Services.AddSingleton(settings); builder.Services.AddSingleton(TimeProvider.System); builder.Services.AddHostedService<ReviewV2ReadBoundary>();
        builder.Services.AddSingleton<IReviewV2Reads>(services => new PostgresReviewV2Reads(settings.Reader, settings.ScopeId,
            new(settings.Issuer, settings.PublicIssuer, ReviewV2Settings.Profile.Audience, ReviewV2Settings.Profile.Client), services.GetRequiredService<TimeProvider>()));
        if (settings.Completion is { } writer)
            builder.Services.AddSingleton(new ReviewV2Completions(new PostgresReviewStore(writer, ReviewStorageRole.Completion, settings.ScopeId,
                new(settings.Issuer, settings.PublicIssuer, ReviewV2Settings.Profile.Audience, ReviewV2Settings.Profile.Client), TimeSpan.FromMinutes(20), TimeProvider.System)));
        if (settings.Decision is { } decision)
            builder.Services.AddSingleton(new ReviewV2DecisionCommands(new PostgresReviewStore(decision, ReviewStorageRole.Decision, settings.ScopeId,
                new(settings.Issuer, settings.PublicIssuer, ReviewV2Settings.Profile.Audience, ReviewV2Settings.Profile.Client), TimeSpan.FromMinutes(20), TimeProvider.System)));
        builder.Services.AddAuthentication(ReviewV2Settings.Profile.Scheme).AddJwtBearer(ReviewV2Settings.Profile.Scheme, options => ReviewV2Authentication.Configure(options, settings));
        builder.Services.AddAuthorization();
        builder.Services.AddRateLimiter(options =>
        {
            options.OnRejected = async (context, ct) => { context.HttpContext.Response.Headers.RetryAfter = "60"; await Error(429, "rate_limited").ExecuteAsync(context.HttpContext); };
            options.AddPolicy("review-v2-read", http => RateLimitPartition.GetFixedWindowLimiter(
                (Issuer: http.User.FindFirst("iss")?.Value ?? "anonymous", Subject: http.User.FindFirst("sub")?.Value ?? http.Connection.RemoteIpAddress?.ToString() ?? "anonymous", Purpose: "BusinessReview"),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        });
        var app = builder.Build(); app.UseRouting(); app.Use(Boundary); app.UseAuthentication(); app.UseAuthorization(); app.UseRateLimiter();
        app.MapGet("/health/live", () => Results.Ok(new { status = "live" }));
        var group = app.MapGroup("/api/admin/v2/seller-verifications/{sellerId}/cases/{caseId}").RequireAuthorization().RequireRateLimiting("review-v2-read");
        foreach (var suffix in new[] { "/review-context", "/completions/{completionId}/context", "/operations/{operationId}" })
            group.MapGet(suffix, Read);
        if (settings.Completion is not null) group.MapPost("/completions", Complete);
        if (settings.Decision is not null) group.MapPost("/decisions", Decide);
        await app.RunAsync();
    }
    public static IResult Error(int status, string code) => Results.Json(new { error = code }, statusCode: status);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static async Task<IResult> Complete(HttpContext http, ReviewV2Completions completions, CancellationToken ct)
    {
        var route = (ReviewV2Route)http.Items[typeof(ReviewV2Route)]!;
        if (http.Request.ContentLength > 8192) return Error(413, "request_too_large");
        using var body = new MemoryStream(); var buffer = new byte[1024];
        for (;;) { var count = await http.Request.Body.ReadAsync(buffer, ct); if (count == 0) break;
            if (body.Length + count > 8192) return Error(413, "request_too_large"); await body.WriteAsync(buffer.AsMemory(0, count), ct); }
        var error = ReviewV2Wire.ParseRequest(route, http.Request.ContentType, body.ToArray(), out var parsed);
        if (error is not null) return error switch { ReviewV2WireError.RequestTooLarge => Error(413, "request_too_large"),
            ReviewV2WireError.UnsupportedMedia => Error(415, "unsupported_media"), _ => Error(400, "invalid_request") };
        var command = (ReviewV2CompletionCommand)parsed!;
        var result = await completions.Store.CompleteV2Async(command, (ReviewV2CallerFacts)http.Items[typeof(ReviewV2CallerFacts)]!, ct);
        if (result.Error is { } failure) return failure switch { ReviewPersistenceError.Denied => Error(403, "access_denied"),
            ReviewPersistenceError.Conflict => Error(409, "binding_conflict"), ReviewPersistenceError.OperationConflict => Error(409, "operation_conflict"),
            ReviewPersistenceError.Invalid => Error(400, "invalid_request"), _ => Error(503, "operation_unavailable") };
        if (result.Receipt is not { } r) return Error(503, "operation_unavailable");
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new { contractVersion = "2", kind = "Completion", receipt = new { r.EventId, r.OperationId, r.SellerId, r.CaseId, r.CompletionId,
            inputRevision = Number(r.InputRevision), recordedAt = r.RecordedAt.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", CultureInfo.InvariantCulture) }, replayed = result.Replayed }, JsonOptions);
        return ReviewV2Wire.ValidateSuccess(route, bytes, command) ? Results.Bytes(bytes, "application/json; charset=utf-8") : Error(503, "operation_unavailable");
    }
    private static async Task<IResult> Decide(HttpContext http, ReviewV2DecisionCommands decisions, CancellationToken ct)
    {
        var route = (ReviewV2Route)http.Items[typeof(ReviewV2Route)]!;
        if (http.Request.ContentLength > 8192) return Error(413, "request_too_large");
        using var body = new MemoryStream(); var buffer = new byte[1024];
        for (;;) { var count = await http.Request.Body.ReadAsync(buffer, ct); if (count == 0) break;
            if (body.Length + count > 8192) return Error(413, "request_too_large"); await body.WriteAsync(buffer.AsMemory(0, count), ct); }
        var error = ReviewV2Wire.ParseRequest(route, http.Request.ContentType, body.ToArray(), out var parsed);
        if (error is not null) return error switch { ReviewV2WireError.RequestTooLarge => Error(413, "request_too_large"),
            ReviewV2WireError.UnsupportedMedia => Error(415, "unsupported_media"), _ => Error(400, "invalid_request") };
        var command = (ReviewV2DecisionCommand)parsed!;
        var result = await decisions.Store.DecideV2Async(command, (ReviewV2CallerFacts)http.Items[typeof(ReviewV2CallerFacts)]!, ct);
        if (result.Error is { } failure) return failure switch { ReviewPersistenceError.Denied => Error(403, "access_denied"),
            ReviewPersistenceError.Conflict => Error(409, "binding_conflict"), ReviewPersistenceError.OperationConflict => Error(409, "operation_conflict"),
            ReviewPersistenceError.Invalid => Error(400, "invalid_request"), _ => Error(503, "operation_unavailable") };
        if (result.Receipt is not { } r) return Error(503, "operation_unavailable");
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new { contractVersion = "2", kind = "Decision", receipt = new { r.EventId, r.OperationId, r.SellerId, r.CaseId,
            revision = Number(r.Revision), decidedAt = r.DecidedAt.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", CultureInfo.InvariantCulture) }, replayed = result.Replayed }, JsonOptions);
        return ReviewV2Wire.ValidateSuccess(route, bytes, command) ? Results.Bytes(bytes, "application/json; charset=utf-8") : Error(503, "operation_unavailable");
    }
    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
    private static object Binding(ReviewBinding b) => new { sellerRevision = Number(b.SellerRevision), inputRevision = Number(b.InputRevision), b.PolicyId,
        policyVersion = Number(b.PolicyVersion), selectionRevision = Number(b.SelectionRevision), b.PolicyDigest, b.BundleDigest };
    private static async Task<IResult> Read(HttpContext http, IReviewV2Reads reads, CancellationToken ct)
    {
        var route = (ReviewV2Route)http.Items[typeof(ReviewV2Route)]!; var caller = (ReviewV2CallerFacts)http.Items[typeof(ReviewV2CallerFacts)]!;
        var result = await reads.ReadAsync(route, caller, ct);
        if (result.Error is { } error) return error switch { ReviewV2ReadError.Denied => Error(403, "access_denied"), ReviewV2ReadError.Missing => Error(404, "resource_unavailable"), _ => Error(503, "operation_unavailable") };
        object payload;
        if (route.Kind == ReviewV2RouteKind.CaseReceipt && result.Receipt is { } receipt)
            payload = new { contractVersion = "2", kind = "Completion", receipt = new { receipt.EventId, receipt.OperationId, receipt.SellerId, receipt.CaseId, receipt.CompletionId,
                inputRevision = Number(receipt.InputRevision), recordedAt = receipt.RecordedAt.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", CultureInfo.InvariantCulture) } };
        else if (result.Decision is { } d)
            payload = new { contractVersion = "2", kind = "Decision", receipt = new { d.EventId, d.OperationId, d.SellerId, d.CaseId, revision = Number(d.Revision),
                decidedAt = d.DecidedAt.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", CultureInfo.InvariantCulture) } };
        else if (result.Context is { } view)
        {
            var options = view.DecisionOptions.Select(x => new { command = x.Command.ToString(), reasonCodes = x.ReasonCodes });
            payload = route.Kind == ReviewV2RouteKind.ReviewContext ?
                new { contractVersion = "2", view.SellerId, view.CaseId, status = view.Status.ToString(), binding = Binding(view.Binding),
                    criteria = view.Criteria.Select(x => new { x.CriterionCode, x.EvidenceRef, allowedOutcomes = new[] { "Satisfied" } }), completionRequired = true, decisionOptions = options } :
                new { contractVersion = "2", view.SellerId, view.CaseId, view.CompletionId, state = view.CompletionState?.ToString(), binding = Binding(view.Binding), decisionOptions = options };
        }
        else return Error(503, "operation_unavailable");
        var bytes = JsonSerializer.SerializeToUtf8Bytes(payload, JsonOptions);
        return ReviewV2Wire.ValidateSuccess(route, bytes) ? Results.Bytes(bytes, "application/json; charset=utf-8") : Error(503, "operation_unavailable");
    }
    private static async Task Boundary(HttpContext http, RequestDelegate next)
    {
        http.Response.Headers.CacheControl = "no-store";
        if (http.Request.Path == "/health/live" && http.Request.Method == "GET") { await next(http); return; }
        var raw = http.Features.Get<IHttpRequestFeature>()?.RawTarget;
        if (string.IsNullOrEmpty(raw)) raw = http.Request.Path + http.Request.QueryString;
        if (!http.Request.Path.StartsWithSegments("/api/admin/v2")) { await Error(404, "resource_unavailable").ExecuteAsync(http); return; }
        var decisionEnabled = http.RequestServices.GetRequiredService<ReviewV2Settings>().Decision is not null;
        var completionEnabled = http.RequestServices.GetRequiredService<ReviewV2Settings>().Completion is not null;
        if (http.Request.Method != "GET" && !((completionEnabled || decisionEnabled) && http.Request.Method == "POST")) { await Error(404, "resource_unavailable").ExecuteAsync(http); return; }
        if (!ReviewV2Wire.TryRoute(http.Request.Method, raw, out var route)) { await Error(400, "invalid_request").ExecuteAsync(http); return; }
        if (route!.Kind is not (ReviewV2RouteKind.ReviewContext or ReviewV2RouteKind.CompletionContext or ReviewV2RouteKind.CaseReceipt) && !(completionEnabled && route.Kind == ReviewV2RouteKind.Complete) && !(decisionEnabled && route.Kind == ReviewV2RouteKind.Decide)) { await Error(404, "resource_unavailable").ExecuteAsync(http); return; }
        if (!route.IsPost && (http.Request.ContentLength is > 0 || http.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody == true))
        { await Error(400, "invalid_request").ExecuteAsync(http); return; }
        http.Items[typeof(ReviewV2Route)] = route;
        var original = http.RequestAborted; using var deadline = CancellationTokenSource.CreateLinkedTokenSource(original); deadline.CancelAfter(TimeSpan.FromSeconds(10)); http.RequestAborted = deadline.Token;
        try
        {
            await next(http);
            if (!http.Response.HasStarted && http.Response.StatusCode is 401 or 403)
                await Error(http.Response.StatusCode, http.Response.StatusCode == 401 ? "invalid_authentication" : "access_denied").ExecuteAsync(http);
        }
        catch
        {
            http.RequestAborted = original;
            if (http.Response.HasStarted || original.IsCancellationRequested) http.Abort();
            else await Error(503, "operation_unavailable").ExecuteAsync(http);
        }
        finally { http.RequestAborted = original; }
    }
}
// Deliberately separate from all legacy, decision and lifecycle writers.
public sealed record ReviewV2Completions(PostgresReviewStore Store);

public sealed record ReviewV2DecisionCommands(PostgresReviewStore Store);
