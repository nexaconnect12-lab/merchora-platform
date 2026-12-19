var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
builder.Services.AddReverseProxy().LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));
var app = builder.Build();
// Preserve v2 raw-path denial before YARP's URI forwarding normalizes unreserved escapes.
app.Use(async (context, next) =>
{
    var raw = context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpRequestFeature>()?.RawTarget ?? "";
    var path = raw.Split('?')[0];
    if ((context.Request.Path.StartsWithSegments("/api/admin/v2") || path.StartsWith("/api/admin/v2/", StringComparison.Ordinal)) &&
        (path.Contains('%') || path.Contains('\\') || path.Contains("//", StringComparison.Ordinal) || path.Contains("/./", StringComparison.Ordinal) || path.Contains("/../", StringComparison.Ordinal)))
    {
        context.Response.Headers.CacheControl = "no-store"; context.Response.StatusCode = 400;
        await context.Response.WriteAsJsonAsync(new { error = "invalid_request" }); return;
    }
    await next(context);
});
app.MapHealthChecks("/health/live");
app.MapReverseProxy();
app.Run();
