using System.Threading.RateLimiting;
using Merchora.Application;
using Merchora.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddDbContext<PlatformDbContext>(options => options.UseNpgsql(
    builder.Configuration.GetConnectionString("Platform") ?? throw new InvalidOperationException("Configure ConnectionStrings:Platform.")));
builder.Services.AddScoped<IStoreAuthorization, StoreAuthorization>();
builder.Services.AddSingleton<IProductRecognitionProvider, MockRecognitionProvider>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.Authority = builder.Configuration["Identity:Authority"] ?? throw new InvalidOperationException("Configure Identity:Authority.");
    options.Audience = "merchora-api";
    options.MapInboundClaims = false;
    options.TokenValidationParameters.ClockSkew = TimeSpan.FromSeconds(30);
    options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
});
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("api", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst("sub")?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});
var app = builder.Build();
app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapHealthChecks("/health/live");
app.MapGet("/health/ready", async (PlatformDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) ? Results.Ok(new { status = "ready" }) : Results.StatusCode(503));
if (app.Environment.IsDevelopment()) app.MapOpenApi();
// A protected authorization probe; no draft writes or seller onboarding are exposed in Phase 0.
app.MapGet("/api/tenants/{tenantId:guid}/stores/{storeId:guid}/studio/access", async (
    Guid tenantId, Guid storeId, HttpContext context, IStoreAuthorization authorization, CancellationToken ct) =>
{
    var issuer = context.User.FindFirst("iss")?.Value;
    var subject = context.User.FindFirst("sub")?.Value;
    if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(subject)) return Results.Forbid();
    return await authorization.AllowsAsync(new(issuer, subject), tenantId, storeId, StorePermission.EditProducts, ct)
        ? Results.Ok(new { allowed = true }) : Results.Forbid();
}).RequireAuthorization().RequireRateLimiting("api");
app.Run();
public partial class Program;
