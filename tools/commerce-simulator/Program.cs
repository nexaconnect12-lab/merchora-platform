using System.Net;
using System.Text.Json.Serialization;
using Merchora.Application;
using Merchora.Application.Rehearsal;

var builder=WebApplication.CreateSlimBuilder();
builder.Configuration.Sources.Clear();
builder.Logging.ClearProviders();
builder.WebHost.ConfigureKestrel(options=>{
    options.Listen(IPAddress.Loopback,4180);
    options.Limits.MaxRequestBodySize=2048;
});
var app=builder.Build();
const string origin="http://127.0.0.1:4180";
app.Use(async (context,next)=>{
    var req=context.Request;
    var headers=context.Response.Headers;
    headers.CacheControl="no-store";
    headers.ContentSecurityPolicy="default-src 'none'; script-src 'self'; style-src 'self'; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
    headers.XContentTypeOptions="nosniff";
    if(req.Host.Value!="127.0.0.1:4180"||req.QueryString.HasValue||
        (req.Method!="GET"&&(req.Method!="POST"||req.Headers.Origin!=origin||
        req.Headers["X-Simulation"]!="local"||!req.HasJsonContentType())))
    {context.Response.StatusCode=403;return;}
    await next();
});
foreach(var (name,type) in new[]{("index.html","text/html"),("checkout.html","text/html"),("checkout.js","text/javascript"),("app.js","text/javascript"),("analytics.html","text/html"),("analytics.js","text/javascript"),("analytics.css","text/css"),("style.css","text/css")})
{
    using var file=typeof(Program).Assembly.GetManifestResourceStream("CommerceSimulator."+name)!;
    var content=new StreamReader(file).ReadToEnd();
    app.MapGet(name=="index.html"?"/":"/"+name,()=>Results.Text(content,type));
}
var gate=new object();
var simulation=new Simulation();
app.MapGet("/state",()=>{lock(gate)return simulation.View();});
app.MapPost("/simulate",(Input input)=>{
    lock(gate)
    {
        if(input.Version!=simulation.Version)return Results.Conflict();
        if(input.Action=="reset")simulation=new();
        else if(!simulation.Run(input))return Results.BadRequest();
        return simulation.View();
    }
});
var demo=new MultiDemo();
var history=new AnalyticsDemo();
app.MapGet("/analytics/{shop}/{days:int}",(string shop,int days)=>{
    lock(gate)
    {
        var report=shop=="sample"?history.Read(days):demo.Report(shop,days);
        return report==null?Results.NotFound():Results.Json(report);
    }
});
app.MapGet("/cart",()=>{lock(gate)return demo.View();});
app.MapPost("/checkout-action",(CartAction input)=>{
    lock(gate)
    {
        if(input.Version!=demo.Version)return Results.Conflict();
        if(input.Action=="reset")demo=new();
        else if(!demo.Run(input))return Results.BadRequest();
        return demo.View();
    }
});
app.Lifetime.ApplicationStarted.Register(()=>Console.WriteLine("Private commerce simulator "+origin));
app.Run();

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
sealed record Input(Guid Version,string Action,int Value=0,Guid Id=default);
sealed class DemoClock:TimeProvider
{
    public DateTimeOffset Time=DateTimeOffset.UnixEpoch;
    public override DateTimeOffset GetUtcNow()=>Time;
}

sealed class Simulation
{
    readonly DemoClock clock=new();
    readonly StoreScope scope=new(Guid.NewGuid(),Guid.NewGuid());
    readonly IdentityKey seller=new("demo-seller","owner"),customer=new("demo-customer","buyer");
    readonly ShopItem[] products;
    readonly OrderSandbox book;
    readonly List<Guid> orders=[];
    public Guid Version {get;private set;}=Guid.NewGuid();

    public Simulation()
    {
        static ShopItem Item(string name,bool ready,string price)=>new(Guid.NewGuid(),Guid.NewGuid(),1,1,
            name,"","Demo","Home","",ready?"ready-stock":"pre-order",1,
            [new(Guid.NewGuid(),"Standard","Ocean",price,"SGD",ready?5:null)]);
        products=[Item("Harbor mug",true,"12.50"),Item("Orchard jug",false,"24")];
        book=new(scope,seller,[customer],products,clock);
    }
    Guid Variant=>products[0].Options[0].Id;
    public IResult View()
    {
        var stock=book.ReviewStock(scope,seller,Variant)!;
        return Results.Json(new {Version,minutes=(int)(clock.Time-DateTimeOffset.UnixEpoch).TotalMinutes,stock,
            products=products.Select(p=>new {p.Title,p.Mode,p.Options[0].Price}).ToArray(),
            orders=orders.Select(id=>book.Read(scope,customer,id)!).ToArray()});
    }
    public bool Run(Input input)
    {
        var op=Guid.NewGuid();
        switch(input.Action)
        {
            case "advance":
                if(clock.Time>=DateTimeOffset.UnixEpoch.AddDays(30))return false;
                clock.Time=clock.Time.AddMinutes(15);
                break;
            case "count":
                var position=book.Position(scope,seller,Variant)!;
                if(input.Value is <0 or >9999||book.Reconcile(scope,seller,op,"count",
                    [new(Variant,position.Revision,input.Value)],true)==null)return false;
                break;
            case "ready" or "preorder":
                if(orders.Count>=100)return false;
                var p=products[input.Action=="ready"?0:1];
                var v=p.Options[0];
                var cart=new PreviewRequest(Guid.NewGuid(),"Demo home",
                    [new(p.Id,p.DraftId,v.Id,p.Revision,p.ListingRevision,input.Value,v.Price,v.Currency)],true);
                if(book.Place(scope,customer,op,cart)==null)return false;
                orders.Insert(0,cart.Id);
                break;
            default:
                var order=book.Read(scope,customer,input.Id);
                if(order==null||input.Action is not ("reserve" or "decline" or "quote" or "accept" or
                    "cancel" or "pay" or "pack" or "ship" or "deliver" or "refund"))return false;
                var actor=input.Action is "accept" or "cancel" or "pay"?customer:seller;
                var amount=input.Action=="quote"?(input.Value/100m).ToString("F2",System.Globalization.CultureInfo.InvariantCulture):"";
                var tracking=input.Action=="ship"?"TEST-"+order.Id.ToString("N")[..8]:"";
                if(book.Decide(scope,actor,op,new(order.Id,order.Revision,input.Action,true,amount,tracking))==null)return false;
                break;
        }
        Version=Guid.NewGuid();
        return true;
    }
}
