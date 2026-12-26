using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

// Synthetic customer service. No connection to Seller, production storage or dispatch.
if(args is ["--check"]){await FixtureChecks.Run();return;}
var realm=Environment.GetEnvironmentVariable("CUSTOMER_TEST_REALM")??"";
if(!Regex.IsMatch(realm,@"\Amerchora-customer-test-[a-f0-9]{16}\z")) throw new InvalidOperationException("Generated realm required.");
var issuer="http://localhost:18880/realms/"+realm;
var builder=WebApplication.CreateSlimBuilder();
builder.Logging.ClearProviders();
builder.WebHost.ConfigureKestrel(o=>{
    o.Listen(System.Net.IPAddress.Loopback,15880);
    o.Limits.MaxRequestBodySize=8192;
});
builder.Services.AddAuthorization();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o=>{
    o.Authority=issuer;
    o.RequireHttpsMetadata=false;
    o.MapInboundClaims=false;
    o.IncludeErrorDetails=false;
    o.TokenValidationParameters=new TokenValidationParameters{
        ValidIssuer=issuer,ValidAudience="customer-preview",ValidateAudience=true,ValidateIssuer=true,
        ValidateLifetime=true,ClockSkew=TimeSpan.Zero,RequireSignedTokens=true,ValidAlgorithms=["RS256"]};
    o.Events=new JwtBearerEvents{OnTokenValidated=context=>{
        var user=context.Principal!;
        if(user.FindFirst("azp")?.Value!="merchora-customer-mobile" || user.FindFirst("typ")?.Value!="Bearer" ||
            !Guid.TryParse(user.FindFirst("sub")?.Value,out _)) context.Fail("Customer session required");
        return Task.CompletedTask;
    }};
});
var app=builder.Build();
app.Use(async (context,next)=>{context.Response.Headers.CacheControl="no-store";await next();});
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/health",()=>new {realm});
var customer=app.MapGroup("").RequireAuthorization();
var profiles=new Profiles(realm);
customer.MapGet("/account",(HttpContext c)=>profiles.Read(c.User.FindFirst("sub")!.Value));
customer.MapPost("/account",(HttpContext c,Preferences input)=>profiles.Save(c.User.FindFirst("sub")!.Value,input));
var book=new Book(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"catalog.json")));
customer.MapGet("/orders",(HttpContext c)=>book.List(c.User.FindFirst("sub")!.Value));
customer.MapPost("/orders",(HttpContext c,Request input)=>book.Place(c.User.FindFirst("sub")!.Value,input));
customer.MapPost("/transition",(HttpContext c,Change input)=>book.Move(c.User.FindFirst("sub")!.Value,input));
app.Run();
