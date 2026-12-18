using System.Globalization;
using System.Net;
using System.Security.Authentication;
using System.Text.Json;
using System.Threading.RateLimiting;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Infrastructure;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Server.Kestrel.Https;

namespace Merchora.Api;

public sealed record ReviewV2LifecycleCommands(PostgresReviewStore Store, ReviewV2PrivateCodec Proofs)
{ public override string ToString() => nameof(ReviewV2LifecycleCommands); }
public static class ReviewV2SecurityHost
{
    // A service-only session reference, never accepted without pinned mTLS + independently verified security JWT + live database binding.
    public const string SessionHeader = "X-Merchora-Private-Session";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public static async Task RunAsync(WebApplicationBuilder builder, ReviewV2SecuritySettings settings)
    {
        foreach (var category in new[] { "Microsoft.AspNetCore.Hosting.Diagnostics", "Microsoft.AspNetCore.Authentication", "Microsoft.AspNetCore.Server.Kestrel",
            "Microsoft.IdentityModel", "System.Net.Http.HttpClient" }) builder.Logging.AddFilter(category, LogLevel.None);
        using var certificate = settings.LoadServerCertificate();
        builder.WebHost.ConfigureKestrel(server => server.Listen(IPAddress.Loopback, settings.Port, endpoint => endpoint.UseHttps(certificate, https =>
        {
            https.SslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13;
            https.ClientCertificateMode = ClientCertificateMode.RequireCertificate;
            https.ClientCertificateValidation = (cert, _, _) => settings.ServiceCertificate(cert, DateTimeOffset.UtcNow);
        })));
        builder.Services.AddSingleton(settings); builder.Services.AddSingleton(TimeProvider.System); builder.Services.AddHostedService<ReviewV2SecurityBoundary>();
        if(builder.Configuration.GetValue<bool>("ReviewV2:SecurityWebEnabled"))builder.Services.AddSingleton(new ReviewV2SecurityWebService(
            new(builder.Configuration.GetConnectionString("ReviewV2SecurityWeb")!,ReviewStorageRole.SecurityWebV2,settings.ScopeId,
                new(settings.Issuer,settings.PublicIssuer,ReviewV2SecuritySettings.Profile.Audience,ReviewV2SecuritySettings.Profile.Client),TimeSpan.FromMinutes(20),TimeProvider.System),
            new(Convert.FromHexString(builder.Configuration["ReviewV2:SecurityWebKey"]!),"session")));
        builder.Services.AddSingleton<IReviewV2LifecycleReads>(services => new PostgresReviewV2LifecycleReads(settings.Reader, settings.ScopeId,
            new(settings.Issuer, settings.PublicIssuer, ReviewV2SecuritySettings.Profile.Audience, ReviewV2SecuritySettings.Profile.Client), services.GetRequiredService<TimeProvider>()));
        if (settings.Writer is { } writer)
            builder.Services.AddSingleton(new ReviewV2LifecycleCommands(new(writer, ReviewStorageRole.LifecycleV2, settings.ScopeId,
                new(settings.Issuer, settings.PublicIssuer, ReviewV2SecuritySettings.Profile.Audience, ReviewV2SecuritySettings.Profile.Client), TimeSpan.FromMinutes(20), TimeProvider.System),
                new(Convert.FromHexString(settings.ProofKey!), "proof")));
        builder.Services.AddAuthentication(ReviewV2SecuritySettings.Profile.Scheme).AddJwtBearer(ReviewV2SecuritySettings.Profile.Scheme,
            options => ReviewV2Authentication.ConfigureSecurity(options, settings));
        builder.Services.AddAuthorization();
        builder.Services.AddRateLimiter(options =>
        {
            options.OnRejected = async (context, ct) => { context.HttpContext.Response.Headers.RetryAfter = "60"; await ReviewV2Host.Error(429, "rate_limited").ExecuteAsync(context.HttpContext); };
            options.AddPolicy("review-v2-security", http => RateLimitPartition.GetFixedWindowLimiter(
                (Issuer: http.User.FindFirst("iss")?.Value ?? "anonymous", Subject: http.User.FindFirst("sub")?.Value ?? "anonymous", Purpose: "SecurityManagement"),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        });
        var app = builder.Build(); app.UseRouting();app.Use(async(http,next)=>{if(!await ReviewV2SecurityWebRpc.Handle(http))await next();}); app.Use(Boundary); app.UseAuthentication(); app.UseAuthorization(); app.UseRateLimiter();
        app.MapGet("/health/live", () => Results.Ok(new { status = "live" }));
        var group = app.MapGroup("/api/admin/v2/reviewer-enrollments/{enrollmentId}").RequireAuthorization().RequireRateLimiting("review-v2-security");
        group.MapGet("/transition-context", Read); group.MapGet("/operations/{operationId}", Read);
        if(builder.Configuration.GetValue<bool>("ReviewV2:SecurityConfirmationEnabled"))group.MapGet("/confirmation-context",Read);
        if (settings.Writer is not null) group.MapPost("/transitions", Transition);
        await app.RunAsync();
    }
    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
    private static object Original(ReviewV2LifecycleOriginal r) => new { r.EventId, r.OperationId, r.EnrollmentId, generation = Number(r.Generation), revision = Number(r.Revision),
        recordedAt = r.RecordedAt.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", CultureInfo.InvariantCulture) };
    private static async Task<IResult> Read(HttpContext http, IReviewV2LifecycleReads reads, CancellationToken ct)
    {
        var route = (ReviewV2Route)http.Items[typeof(ReviewV2Route)]!;
        var result = await reads.ReadAsync(route, (ReviewV2CallerFacts)http.Items[typeof(ReviewV2CallerFacts)]!, (string)http.Items[SessionHeader]!, ct);
        if (result.Error is { } error) return error switch { ReviewV2ReadError.Denied => ReviewV2Host.Error(403, "access_denied"),
            ReviewV2ReadError.Missing => ReviewV2Host.Error(404, "resource_unavailable"), _ => ReviewV2Host.Error(503, "operation_unavailable") };
        object payload;
        if(result.Confirmation is {} confirmation)payload=new{contractVersion="2",confirmation.EnrollmentId,generation=Number(confirmation.Generation),revision=Number(confirmation.Revision),
            confirmation.AuthorityBindingDigest,targetAlias="Generated reviewer",scopeAlias="Generated review scope",confirmation.CapabilityCodes};
        else if (result.Receipt is { } r) payload = new { contractVersion = "2", kind = "Lifecycle", receipt = Original(r) };
        else if (result.Context is { } c) payload = new { contractVersion = "2", c.EnrollmentId, generation = Number(c.Generation), revision = Number(c.Revision),
            state = c.State.ToString(), c.AuthorityBindingDigest, actions = c.Actions.Select(action => new { action = action.ToString(), reasonCodes = new[] { "fixture_lifecycle" },
                identityProofRequired = action == ReviewerLifecycleAction.BindIdentity, mfaProofRequired = action is ReviewerLifecycleAction.ValidateMfa or ReviewerLifecycleAction.Review or ReviewerLifecycleAction.Activate }),
            reconciliation = c.Reconciliation.ToString() };
        else return ReviewV2Host.Error(503, "operation_unavailable");
        var bytes = JsonSerializer.SerializeToUtf8Bytes(payload, JsonOptions);
        return ReviewV2Wire.ValidateSuccess(route, bytes) ? Results.Bytes(bytes, "application/json; charset=utf-8") : ReviewV2Host.Error(503, "operation_unavailable");
    }
    private static async Task<IResult> Transition(HttpContext http, ReviewV2LifecycleCommands commands, CancellationToken ct)
    {
        var route = (ReviewV2Route)http.Items[typeof(ReviewV2Route)]!;
        if (http.Request.ContentLength > 4096) return ReviewV2Host.Error(413, "request_too_large");
        using var body = new MemoryStream(); var buffer = new byte[1024];
        for (;;) { var count = await http.Request.Body.ReadAsync(buffer, ct); if (count == 0) break;
            if (body.Length + count > 4096) return ReviewV2Host.Error(413, "request_too_large"); await body.WriteAsync(buffer.AsMemory(0, count), ct); }
        var error = ReviewV2Wire.ParseRequest(route, http.Request.ContentType, body.ToArray(), out var parsed);
        if (error is not null) return error switch { ReviewV2WireError.RequestTooLarge => ReviewV2Host.Error(413, "request_too_large"),
            ReviewV2WireError.UnsupportedMedia => ReviewV2Host.Error(415, "unsupported_media"), _ => ReviewV2Host.Error(400, "invalid_request") };
        var command = (ReviewV2LifecycleCommand)parsed!;
        if (command.ReasonCode != "fixture_lifecycle") return ReviewV2Host.Error(400, "invalid_request");
        var result = await commands.Store.TransitionV2Async(command, (ReviewV2CallerFacts)http.Items[typeof(ReviewV2CallerFacts)]!, (string)http.Items[SessionHeader]!, commands.Proofs, ct);
        if (result.Error is { } failure) return failure switch { ReviewPersistenceError.Denied => ReviewV2Host.Error(403, "access_denied"),
            ReviewPersistenceError.Conflict => ReviewV2Host.Error(409, "binding_conflict"), ReviewPersistenceError.OperationConflict => ReviewV2Host.Error(409, "operation_conflict"),
            ReviewPersistenceError.Invalid => ReviewV2Host.Error(400, "invalid_request"), _ => ReviewV2Host.Error(503, "operation_unavailable") };
        if (result.Receipt is not { } r) return ReviewV2Host.Error(503, "operation_unavailable");
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new { contractVersion = "2", kind = "Lifecycle", receipt = Original(new(r.EventId, r.OperationId, r.TargetId,
            command.Generation, r.Revision, r.RecordedAt)), replayed = result.Replayed }, JsonOptions);
        return ReviewV2Wire.ValidateSuccess(route, bytes, command) ? Results.Bytes(bytes, "application/json; charset=utf-8") : ReviewV2Host.Error(503, "operation_unavailable");
    }
    private static async Task Boundary(HttpContext http, RequestDelegate next)
    {
        http.Response.Headers.CacheControl = "no-store";
        var settings = http.RequestServices.GetRequiredService<ReviewV2SecuritySettings>();
        if (!http.Request.IsHttps || !settings.ServiceCertificate(await http.Connection.GetClientCertificateAsync(http.RequestAborted), DateTimeOffset.UtcNow))
        { await ReviewV2Host.Error(401, "invalid_authentication").ExecuteAsync(http); return; }
        if (http.Request.Path == "/health/live" && http.Request.Method == "GET") { await next(http); return; }
        if (!http.Request.Path.StartsWithSegments("/api/admin/v2/reviewer-enrollments")) { await ReviewV2Host.Error(404, "resource_unavailable").ExecuteAsync(http); return; }
        if (http.GetEndpoint() is null) { await ReviewV2Host.Error(404, "resource_unavailable").ExecuteAsync(http); return; }
        var raw = http.Features.Get<IHttpRequestFeature>()?.RawTarget ?? http.Request.Path + http.Request.QueryString;
        if (!ReviewV2Wire.TryRoute(http.Request.Method, raw, out var route)) { await ReviewV2Host.Error(400, "invalid_request").ExecuteAsync(http); return; }
        if (route!.Kind is not (ReviewV2RouteKind.LifecycleContext or ReviewV2RouteKind.LifecycleReceipt or ReviewV2RouteKind.SecurityConfirmation) && !(settings.Writer is not null && route.Kind == ReviewV2RouteKind.Transition))
        { await ReviewV2Host.Error(404, "resource_unavailable").ExecuteAsync(http); return; }
        var session = http.Request.Headers[SessionHeader];
        if (session.Count != 1 || !ReviewV2Syntax.Digest(session[0])) { await ReviewV2Host.Error(401, "invalid_authentication").ExecuteAsync(http); return; }
        if (!route.IsPost && (http.Request.ContentLength is > 0 || http.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody == true))
        { await ReviewV2Host.Error(400, "invalid_request").ExecuteAsync(http); return; }
        http.Items[typeof(ReviewV2Route)] = route; http.Items[SessionHeader] = session[0]!;
        var original = http.RequestAborted; using var timeout = CancellationTokenSource.CreateLinkedTokenSource(original); timeout.CancelAfter(TimeSpan.FromSeconds(10)); http.RequestAborted = timeout.Token;
        try
        {
            await next(http);
            if (!http.Response.HasStarted && http.Response.StatusCode is 401 or 403) await ReviewV2Host.Error(http.Response.StatusCode,
                http.Response.StatusCode == 401 ? "invalid_authentication" : "access_denied").ExecuteAsync(http);
        }
        catch { http.RequestAborted = original; if (http.Response.HasStarted || original.IsCancellationRequested) http.Abort(); else await ReviewV2Host.Error(503, "operation_unavailable").ExecuteAsync(http); }
        finally { http.RequestAborted = original; }
    }
}
