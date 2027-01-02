using System.Threading.RateLimiting;
using Merchora.Application;
using Merchora.Infrastructure;
using Merchora.Api;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http.Features;

var builder = WebApplication.CreateBuilder(args);
var sourceService = SourceServiceSettings.Read(builder.Configuration, builder.Environment);
if (sourceService is not null) { await SourceServiceHost.RunAsync(builder, sourceService); return; }
var candidateBroker = ReviewV2CandidateSettings.Read(builder.Configuration, builder.Environment);
if (candidateBroker is not null) { await ReviewV2CandidateHost.RunAsync(builder, candidateBroker); return; }
var reviewSecurity = ReviewV2SecuritySettings.Read(builder.Configuration, builder.Environment);
if (reviewSecurity is not null) { await ReviewV2SecurityHost.RunAsync(builder, reviewSecurity); return; }
var reviewV2 = ReviewV2Settings.Read(builder.Configuration, builder.Environment);
if (reviewV2 is not null) { await ReviewV2Host.RunAsync(builder, reviewV2); return; }
var verificationAdmin = VerificationAdminSettings.Read(builder.Configuration, builder.Environment);
var verificationCommands = VerificationCommandSettings.Read(builder.Configuration, builder.Environment, verificationAdmin);
if (verificationCommands is not null) builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.None);
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<InvalidRequestHandler>();
builder.Services.AddOpenApi();
builder.Services.AddHttpClient(IdentityReadinessCheck.ClientName, client =>
{
    client.Timeout = TimeSpan.FromSeconds(3);
    client.MaxResponseContentBufferSize = 64 * 1024;
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseReadinessCheck>("database", tags: ["ready"], timeout: TimeSpan.FromSeconds(5))
    .AddCheck<IdentityReadinessCheck>("identity", tags: ["ready"], timeout: TimeSpan.FromSeconds(5));
builder.Services.AddDbContext<PlatformDbContext>(options => options.UseNpgsql(
    verificationCommands?.Reader ?? builder.Configuration.GetConnectionString("Platform") ?? throw new InvalidOperationException("Configure ConnectionStrings:Platform.")));
builder.Services.AddScoped<IStoreAuthorization, StoreAuthorization>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IUserProfiles, UserProfiles>();
builder.Services.AddScoped<ISellerOnboarding, SellerOnboarding>();
builder.Services.AddScoped<IStores, Stores>();
builder.Services.AddScoped<IStoreConfigurations, StoreConfigurations>();
builder.Services.AddScoped<IStudio, Studio>();
builder.Services.AddScoped<ISourcing, Studio>();
builder.Services.AddScoped<IMerchandising, Studio>();
builder.Services.AddScoped<IPrivateCatalog, Studio>();
builder.Services.AddScoped<IPreviewOrders, Studio>();
builder.Services.AddScoped<ISourcingAvailability, Studio>();
builder.Services.AddScoped<IPurchaseCosts, Studio>();
builder.Services.AddScoped<IPhotoVersions, Studio>();
builder.Services.AddScoped<IOriginals, Studio>();
builder.Services.AddScoped<IQuickSync, Studio>();
var media = builder.Configuration.GetSection("StudioStorage");
builder.Services.AddKeyedSingleton<IPrivateObjects>("evidence",(_,_) => new PrivateObjects(media["Endpoint"],
    media["Bucket"],media["AccessKey"],media["SecretKey"],builder.Environment.IsDevelopment(),documents:true));
builder.Services.AddScoped<ISourceDocuments>(sp => ActivatorUtilities.CreateInstance<Studio>(sp,
    sp.GetRequiredKeyedService<IPrivateObjects>("evidence")));
builder.Services.AddSingleton<IPrivateObjects>(_ => new PrivateObjects(media["Endpoint"], media["Bucket"],
    media["AccessKey"], media["SecretKey"], builder.Environment.IsDevelopment()));
builder.Services.AddSingleton<ICaptureSuggestions, MockCaptureSuggestions>();
builder.Services.AddScoped<IStoreDiscovery, StoreDiscovery>();
builder.Services.AddSingleton<IProductRecognitionProvider, MockRecognitionProvider>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.Authority = builder.Configuration["Identity:Authority"] ?? throw new InvalidOperationException("Configure Identity:Authority.");
    var developmentMetadata = DevelopmentIdentityMetadata.Address(builder.Configuration, builder.Environment);
    if (developmentMetadata != null)
    {
        options.MetadataAddress = developmentMetadata;
        options.BackchannelHttpHandler = new HttpClientHandler { AllowAutoRedirect = false };
    }
    options.Audience = "merchora-api";
    options.MapInboundClaims = false;
    options.TokenValidationParameters.ClockSkew = TimeSpan.FromSeconds(30);
    options.TokenValidationParameters.ValidIssuer = options.Authority.TrimEnd('/');
    var expectedIssuer = options.Authority.TrimEnd('/');
    options.TokenValidationParameters.IssuerValidator = (issuer, _, _) =>
        string.Equals(issuer, expectedIssuer, StringComparison.Ordinal) ? issuer :
            throw new Microsoft.IdentityModel.Tokens.SecurityTokenInvalidIssuerException("The token issuer does not match the configured authority.");
    options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
    options.Events.OnMessageReceived = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api/customer") ||
            verificationAdmin is not null && context.Request.Path.StartsWithSegments("/api/admin")) context.NoResult();
        return Task.CompletedTask;
    };
});
builder.Services.AddAuthorization();
var simulations=builder.Configuration["Commerce:Mode"]=="PrivateSimulation";
if(simulations && verificationAdmin==null)
{
    builder.Services.AddScoped<Studio>();
    builder.Services.AddScoped<CommercialJournal>();
}
var customerEnabled = CustomerAuthentication.Register(builder.Services,builder.Configuration);
StagingSessions.Register(builder);
if (verificationAdmin is not null)
{
    builder.Services.AddAuthentication().AddJwtBearer(VerificationAdminSettings.Scheme, options => VerificationAdminAuthentication.Configure(options, verificationAdmin));
    builder.Services.AddAuthorization(options => options.AddPolicy(VerificationAdminSettings.Policy, policy =>
        policy.AddAuthenticationSchemes(VerificationAdminSettings.Scheme).RequireAuthenticatedUser()));
    builder.Services.AddSingleton(new VerificationDecisionPolicy(verificationAdmin.Issuer, verificationAdmin.PublicIssuer,
        VerificationAdminSettings.Audience, verificationAdmin.Client, VerificationReasonCatalog.Empty));
    builder.Services.AddScoped<IVerificationReads, VerificationReads>();
    builder.Services.AddSingleton<VerificationReadCursor>();
}
if (verificationCommands is not null)
{
    builder.Services.AddSingleton(verificationCommands);
    builder.Services.AddHostedService<VerificationCommandBoundary>();
    builder.Services.AddSingleton<IVerificationCommands>(services => new VerificationCommands(verificationCommands.Connections(),
        new VerificationDecisionPolicy(verificationAdmin!.Issuer, verificationAdmin.PublicIssuer, VerificationAdminSettings.Audience,
            verificationAdmin.Client, VerificationCommandSettings.FixtureReasons()), VerificationCommandSettings.FixtureReasons(), services.GetRequiredService<TimeProvider>()));
}
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, ct) =>
    {
        if (context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<VerificationCommandEndpoint>() is not null)
            await VerificationCommandEndpoints.Error(429, "rate_limited").ExecuteAsync(context.HttpContext);
    };
    // A gallery page can request twelve images. Bound image reads independently of seller commands.
    foreach (var policy in new[] { "api", "studio-images" })
        options.AddPolicy(policy, context => RateLimitPartition.GetFixedWindowLimiter(
            (Issuer: context.User.FindFirst("iss")?.Value ?? "anonymous", Subject: context.User.FindFirst("sub")?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "anonymous"),
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});
var app = builder.Build();
app.UseExceptionHandler();
app.Use(VerificationCommandEndpoints.Boundary);
app.UseAuthentication();
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api/admin") || context.Request.Path.StartsWithSegments("/api/customer") ||
        context.Request.Path.StartsWithSegments("/api/commerce")) context.Response.Headers.CacheControl = "no-store";
    await next(context);
});
app.UseAuthorization();
app.UseRateLimiter();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains("ready"),
    ResponseWriter = (context, report) => context.Response.WriteAsJsonAsync(new
    {
        status = report.Status == HealthStatus.Healthy ? "ready" : "not-ready"
    }, context.RequestAborted)
});
if (app.Environment.IsDevelopment()) app.MapOpenApi();
app.MapSellerEndpoints();
if(simulations && verificationAdmin==null) CommercialApi.Map(app);
if(customerEnabled) CustomerAuthentication.Map(app);
CustomerShopping.Map(app,customerEnabled&&verificationAdmin==null);
app.MapStoreEndpoints();
app.MapStoreConfigurationEndpoints();
app.MapStudio();
app.MapStoreDiscoveryEndpoints();
if (verificationAdmin is not null) app.MapVerificationReads();
if (verificationCommands is not null) app.MapVerificationCommands();
var account = app.MapGroup("/api/account").RequireAuthorization().RequireRateLimiting("api");
account.MapGet("/profile", async (HttpContext context, IUserProfiles profiles, CancellationToken ct) =>
{
    if (!IdentityClaims.TryRead(context.User, out var identity)) return Results.Forbid();
    var profile = await profiles.FindAsync(identity, ct);
    return profile == null ? Results.NotFound() : Results.Ok(profile);
}).Produces<UserProfileView>(StatusCodes.Status200OK).Produces(StatusCodes.Status404NotFound)
    .Produces(StatusCodes.Status401Unauthorized).Produces(StatusCodes.Status403Forbidden).Produces(StatusCodes.Status429TooManyRequests);
account.MapPost("/profile", async (HttpContext context, IUserProfiles profiles, CancellationToken ct) =>
{
    if (!IdentityClaims.TryRead(context.User, out var identity)) return Results.Forbid();
    if (context.Request.ContentLength is > 0 || context.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody == true)
        return Results.BadRequest(new { error = "This endpoint does not accept a request body." });
    return Results.Ok(await profiles.ProvisionAsync(identity, ct));
}).Produces<UserProfileView>(StatusCodes.Status200OK).Produces(StatusCodes.Status400BadRequest)
    .Produces(StatusCodes.Status401Unauthorized).Produces(StatusCodes.Status403Forbidden).Produces(StatusCodes.Status429TooManyRequests);
// Provisioning a shared profile never grants store access; seller onboarding is a separate use case.
app.MapGet("/api/tenants/{tenantId:guid}/stores/{storeId:guid}/studio/access", async (
    Guid tenantId, Guid storeId, HttpContext context, IStoreAuthorization authorization, CancellationToken ct) =>
{
    if (!IdentityClaims.TryRead(context.User, out var identity)) return Results.Forbid();
    return await authorization.AllowsAsync(identity, tenantId, storeId, StorePermission.EditProducts, ct)
        ? Results.Ok(new { allowed = true }) : Results.Forbid();
}).RequireAuthorization().RequireRateLimiting("api");
app.Run();
public partial class Program;
