using Merchora.CustomerFixture;

// Synthetic customer service. No connection to Seller, production storage or dispatch.
if(args is ["--check"]){await FixtureChecks.Run();return;}
var realm=Environment.GetEnvironmentVariable("CUSTOMER_TEST_REALM")??"";
var app=CustomerHost.Create(realm,out var customer);
var book=new Book(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"catalog.json")));
customer.MapGet("/orders",(HttpContext c)=>book.List(c.User.FindFirst("sub")!.Value));
customer.MapPost("/orders",(HttpContext c,Request input)=>book.Place(c.User.FindFirst("sub")!.Value,input));
customer.MapPost("/transition",(HttpContext c,Change input)=>book.Move(c.User.FindFirst("sub")!.Value,input));
app.Run();
