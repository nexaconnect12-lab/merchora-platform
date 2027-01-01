using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Merchora.Application;
using Merchora.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Merchora.Tests;

public sealed partial class MerchandisingTests
{
    [Fact]
    public Task CapturePersistsExactSellerShares()=>VerifyPayments(null);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task DeliveredReturnReconcilesRemainingBalance(bool approve)=>VerifyPayments(null,approve);

    [Fact]
    public Task RecountBlocksAutomaticRestock()=>VerifyPayments(null,true,true);

    [Fact]
    public Task ApprovedRestockReopensSoldOutCustomerOffer()=>VerifyPayments(null,true,sellOut:true);

    internal static async Task VerifyPayments(Live.LiveStack? stack,bool? approve=null,bool recount=false,bool sellOut=false)
    {
        using var key=RSA.Create(2048);
        await using var f=Shopping(key,stack:stack,split:true);
        await SeedSecond(f);
        await using var g=new Fixture(f.Factory,SecondShop);
        var left=await PrepareRequest(f,units:sellOut?2:3);
        var right=(await PrepareRequest(g)) with {Id=left.Id};
        right=right with {Lines=[right.Lines[0] with {Quantity=1}]};
        IdentityKey buyer=new(CustomerAuthenticationTests.Issuer,"alice");
        using(var scope=f.Factory.Services.CreateScope())
        {
            var studio=Assert.IsType<Studio>(scope.ServiceProvider.GetRequiredService<IPreviewOrders>());
            Assert.Equal(SourceResult.Saved,await studio.Checkout(buyer,left.Id,[(FirstShop,left),(SecondShop,right)],default));
        }
        using var alice=Shopper(f,key,"alice");
        using var bob=Shopper(f,key,"bob");
        var route="/api/customer/split/"+left.Id;
        var a=Studio.ChildId(left.Id,FirstShop,buyer);
        var b=Studio.ChildId(left.Id,SecondShop,buyer);
        Task<HttpStatusCode> Step(Fixture seller,Guid child,int revision,string action)=>
            seller.Post(seller.Root+"/catalog/rehearsals/decision",
                new OrderDecision(child,revision,action,true,Tracking:action=="ship"?"TEST-5":""));
        var charge=new SplitCharge(Guid.NewGuid(),[new(a,2,20000),new(b,2,10000)],30000,true);
        async Task<HttpStatusCode> Pay(HttpClient client,SplitCharge command)=>
            (await client.PostAsJsonAsync(route+"/charge",command)).StatusCode;
        Assert.Equal(HttpStatusCode.OK,await Step(f,a,1,"reserve"));
        Assert.Equal(HttpStatusCode.Conflict,await Pay(alice,charge));
        Assert.Equal(HttpStatusCode.OK,await Step(g,b,1,"reserve"));
        Assert.Equal(HttpStatusCode.Conflict,await Step(f,a,2,"pay"));
        Assert.Equal(HttpStatusCode.NotFound,await Pay(bob,charge));
        Assert.Equal(HttpStatusCode.BadRequest,await Pay(alice,charge with {Confirmed=false}));
        Assert.Equal(HttpStatusCode.Conflict,await Pay(alice,charge with {Parts=[new(a,2,10000),new(b,2,20000)]}));
        if(stack!=null)
        {
            using var scope=f.Factory.Services.CreateScope();
            var db=scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            var studio=Assert.IsType<Studio>(scope.ServiceProvider.GetRequiredService<IPreviewOrders>());
            db.SavedChanges+=(_,_)=>throw new IOException("After both allocations before commit");
            await Assert.ThrowsAsync<IOException>(()=>studio.ChargeSplit(buyer,left.Id,[SecondShop,FirstShop],charge,default));
            var unchanged=(await alice.GetFromJsonAsync<JsonElement>(route)).GetProperty("orders");
            Assert.All(unchanged.EnumerateArray(),row=>{
                Assert.Equal(0,row.GetProperty("captured").GetInt64());
                Assert.Equal("Accepted",row.GetProperty("status").GetString());
            });
            var race=await Task.WhenAll(Pay(alice,charge),Pay(alice,charge));
            Assert.All(race,r=>Assert.Equal(HttpStatusCode.OK,r));
        }
        Assert.Equal(HttpStatusCode.OK,await Pay(alice,charge));
        Assert.Equal(HttpStatusCode.OK,await Pay(alice,charge));
        Assert.Equal(HttpStatusCode.Conflict,await Pay(alice,charge with {Operation=Guid.NewGuid()}));
        Assert.Equal(HttpStatusCode.Conflict,await Step(g,b,3,"refund"));
        var rows=(await alice.GetFromJsonAsync<JsonElement>(route)).GetProperty("orders");
        Assert.Equal(20000,rows[0].GetProperty("captured").GetInt64());
        Assert.Equal(10000,rows[1].GetProperty("captured").GetInt64());
        Assert.Equal("Paid (mock)",rows[1].GetProperty("status").GetString());

        static string Ledger(CustomerStore shop)=>$"/api/commerce/simulation/{shop.Tenant}/stores/{shop.Store}/split-payments";
        var first=Ledger(FirstShop);
        var second=Ledger(SecondShop);
        var analytics=first.Replace("split-payments","analytics/");
        Assert.Equal(HttpStatusCode.NotFound,(await g.Client.GetAsync(analytics+"7")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await f.Client.GetAsync(analytics+"14")).StatusCode);
        var pending=await f.Client.GetFromJsonAsync<StoreAnalytics>(analytics+"7");
        Assert.Equal(20000,pending!.Sales.Balance.Pending);
        Assert.Equal(2,Assert.Single(pending.Inventory).Held);
        Assert.Equal(sellOut?0:1,pending.Inventory.Single().Available);
        Assert.Equal(sellOut?"Out of stock":"Low",pending.Inventory.Single().Status);
        Assert.Equal(1,pending.AwaitingDispatch);
        var partial=new SellerAdjustment(Guid.NewGuid(),a,3,"refund",2500,true);
        Assert.Equal(HttpStatusCode.NotFound,await g.Post(first,partial));
        Assert.Equal(HttpStatusCode.NotFound,await f.Post(first,partial with {Child=b}));
        Assert.Equal(HttpStatusCode.BadRequest,await f.Post(first,partial with {Confirmed=false}));
        if(stack!=null)
        {
            var race=await Task.WhenAll(f.Post(first,partial),f.Post(first,partial));
            Assert.All(race,r=>Assert.Equal(HttpStatusCode.OK,r));
        }
        Assert.Equal(HttpStatusCode.OK,await f.Post(first,partial));
        Assert.Equal(HttpStatusCode.OK,await f.Post(first,partial));
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(first,partial with {Cents=3000}));
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(first,partial with {Operation=Guid.NewGuid(),Revision=4,Cents=17501}));
        Assert.Equal(sellOut?0:1,(await f.View()).Variants.Single().Available);
        var full=new SellerAdjustment(Guid.NewGuid(),b,3,"refund",10000,true);
        Assert.Equal(HttpStatusCode.OK,await g.Post(second,full));
        Assert.Equal(3,(await g.View()).Variants.Single().Available);
        Assert.Equal(HttpStatusCode.Conflict,await Step(g,b,4,"pack"));
        Assert.Equal(HttpStatusCode.OK,await Step(f,a,4,"pack"));
        Assert.Equal(HttpStatusCode.OK,await Step(f,a,5,"ship"));
        if(approve!=null)
        {
            var request=new {child=a,revision=8,confirmed=true};
            async Task<HttpStatusCode> Return(HttpClient user)=> (await user.PostAsJsonAsync(route+"/return",request)).StatusCode;
            Assert.Equal(HttpStatusCode.Conflict,await Return(alice));
            Assert.Equal(HttpStatusCode.OK,await Step(f,a,6,"transit"));
            Assert.Equal(HttpStatusCode.OK,await Step(f,a,7,"deliver"));
            Assert.Equal(HttpStatusCode.NotFound,await Return(bob));
            Assert.Equal(HttpStatusCode.OK,await Return(alice));
            Assert.Equal(HttpStatusCode.OK,await Return(alice));
            Assert.Equal(HttpStatusCode.Conflict,await Step(f,a,9,"receive-return"));
            var refund=new SellerAdjustment(Guid.NewGuid(),a,9,"refund",17500,true);
            Assert.Equal(HttpStatusCode.Conflict,await f.Post(first,refund));
            Assert.Equal(HttpStatusCode.Conflict,await f.Post(first,refund with {Action="settle",Cents=17150}));
            Assert.Equal(HttpStatusCode.OK,await Step(f,a,9,approve.Value?"approve-return":"decline-return"));
            if(approve.Value)
            {
                var inspect=new ReturnAction(left.Lines[0].Variant,a,1,1,2,"inspect",1,"good","Checked seams",true);
                Assert.Equal(HttpStatusCode.Conflict,await f.Post(f.Path+"/returns",inspect));
                Assert.Equal(HttpStatusCode.OK,await Step(f,a,10,"receive-return"));
                refund=refund with {Revision=11};
                Assert.Equal(HttpStatusCode.Conflict,await f.Post(first,refund with {Cents=17501}));
                Assert.Equal(HttpStatusCode.Conflict,await f.Post(first,refund with {Cents=1}));
                Assert.Equal(HttpStatusCode.OK,await f.Post(first,refund));
                Assert.Equal(HttpStatusCode.OK,await f.Post(first,refund));
                if(sellOut)
                {
                    var empty=await alice.GetFromJsonAsync<JsonElement>("/api/customer/split/catalog");
                    Assert.Empty(empty[0].GetProperty("products").EnumerateArray());
                    Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/returns",inspect with {Units=2}));
                    Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/returns",
                        inspect with {ExpectedRevision=3,Units=2,Action="restock",Grade="",Note="Approved for sale"}));
                }
                else if(recount)
                {
                    var pin=(await f.View()).Verification;
                    Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/returns",inspect with {Units=2}));
                    Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/stock",new CountStock(inspect.Id,1,1,3,3,true,pin)));
                    var approveCount=inspect with {Action="restock",Grade="",Units=2,ExpectedRevision=4};
                    Assert.Equal(HttpStatusCode.Conflict,await f.Post(f.Path+"/returns",approveCount));
                    Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/returns",approveCount with {Action="reconcile",Note="Included in physical count"}));
                    Assert.Equal(0,(await f.View()).Variants.Single().Returns.Single().Pending);
                }
                else await CheckInspection(f,g,inspect);
            }
            else Assert.Equal(HttpStatusCode.OK,await f.Post(first,refund with {Revision=10,Action="settle",Cents=17150}));
            Assert.Equal(HttpStatusCode.OK,await Return(alice));
            var shipment=(await alice.GetFromJsonAsync<JsonElement>(route)).GetProperty("orders")[0];
            Assert.Equal(approve.Value?"Refunded":"Declined",shipment.GetProperty("returnState").GetString());
            Assert.Equal("TEST-5",shipment.GetProperty("tracking").GetString());
            Assert.Contains(shipment.GetProperty("history").EnumerateArray(),e=>e.GetProperty("status").GetString()=="In transit");
            Assert.Equal(recount?3:approve.Value?2:1,(await f.View()).Variants.Single().Available);
            var shops=await alice.GetFromJsonAsync<JsonElement>("/api/customer/split/catalog");
            Assert.Equal(recount?3:approve.Value?2:1,shops[0].GetProperty("products")[0].GetProperty("options")[0].GetProperty("stock").GetInt32());
            var ledger=await f.Client.GetFromJsonAsync<JsonElement>(first);
            Assert.True(ledger.GetProperty("matched").GetBoolean());
            Assert.Equal(0,ledger.GetProperty("pending").GetInt64());
            Assert.Equal(approve.Value?20000:2500,ledger.GetProperty("refunded").GetInt64());
            if(stack!=null)
            {
                await using var restarted=Shopping(key,stack:stack,split:true);
                using var owner=Shopper(restarted,key,"alice");
                var recovered=(await owner.GetFromJsonAsync<JsonElement>(route)).GetProperty("orders")[0];
                if(approve.Value)
                {
                    restarted.Client.DefaultRequestHeaders.Add("X-Test-Identity","member");
                    var persisted=await restarted.Client.GetFromJsonAsync<MerchandisingView>(f.Path);
                    Assert.Equal(7,persisted!.Variants.Single().Stock!.Movements.Length);
                }
                Assert.Equal(shipment.GetRawText(),recovered.GetRawText());
            }
            return;
        }
        Assert.Equal(HttpStatusCode.OK,await Step(f,a,6,"deliver"));
        var settle=new SellerAdjustment(Guid.NewGuid(),a,7,"settle",17150,true);
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(first,settle with {Cents=17151}));
        Assert.Equal(HttpStatusCode.OK,await f.Post(first,settle));
        Assert.Equal(HttpStatusCode.OK,await f.Post(first,settle));
        Assert.Equal(HttpStatusCode.Conflict,await f.Post(first,partial with {Operation=Guid.NewGuid(),Revision=8}));
        var report=await f.Client.GetFromJsonAsync<StoreAnalytics>(analytics+"30");
        Assert.Equal(17500,report!.Sales.Net);
        Assert.Equal(17150,report.Sales.Settled);
        Assert.Equal(350,report.Sales.Fees);
        Assert.Equal(0,report.Sales.Balance.Pending);
        Assert.Equal(2,Assert.Single(report.Sales.Products).Units);
        Assert.Equal(1,report.Inventory.Single().Verified);
        Assert.Equal(0,report.Inventory.Single().Held);
        Assert.Equal(0,report.Unsettled);
        var statement=await f.Client.GetFromJsonAsync<JsonElement>(first);
        Assert.True(statement.GetProperty("matched").GetBoolean());
        Assert.Equal(350,statement.GetProperty("fee").GetInt64());
        Assert.Equal(17150,statement.GetProperty("net").GetInt64());
        Assert.Equal(0,statement.GetProperty("pending").GetInt64());
        Assert.DoesNotContain(b.ToString(),statement.ToString());
        Assert.Equal(HttpStatusCode.NotFound,(await f.Client.GetAsync(second)).StatusCode);
        var updated=(await alice.GetFromJsonAsync<JsonElement>(route)).GetProperty("orders");
        Assert.Equal(2500,updated[0].GetProperty("refunded").GetInt64());
        Assert.Equal(10000,updated[1].GetProperty("refunded").GetInt64());
        Assert.Equal(HttpStatusCode.OK,await Pay(alice,charge));
        if(stack!=null)
        {
            await using var reopened=Shopping(key,stack:stack,split:true);
            reopened.Client.DefaultRequestHeaders.Add("X-Test-Identity","member");
            var restored=await reopened.Client.GetFromJsonAsync<StoreAnalytics>(analytics+"30");
            Assert.Equal(report.Sales.Balance,restored!.Sales.Balance);
            Assert.Equal(report.Inventory,restored.Inventory);
            var persisted=await reopened.Client.GetFromJsonAsync<JsonElement>(first);
            Assert.Equal(statement.GetRawText(),persisted.GetRawText());
            Assert.Equal(3,persisted.GetProperty("lines")[0].GetProperty("entries").GetArrayLength());
            Assert.Equal(HttpStatusCode.OK,await reopened.Post(first,settle));
            using var owner=Shopper(reopened,key,"alice");
            Assert.Equal(HttpStatusCode.OK,await Pay(owner,charge));
            using var scope=reopened.Factory.Services.CreateScope();
            var db=scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            db.StoreMembers.Single(m=>m.StoreId==FirstShop.Store).CanApproveProducts=false;
            await db.SaveChangesAsync();
            Assert.Equal(HttpStatusCode.NotFound,(await reopened.Client.GetAsync(analytics+"30")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,await reopened.Post(first,settle));
            Assert.Equal(HttpStatusCode.NotFound,(await reopened.Client.GetAsync(first)).StatusCode);
        }
    }

    [Fact]
    public void ReplenishmentForecastSeparatesIncomingFromAvailable()
    {
        var metric=new InventoryMetric("Tote","SKU","","",6,3,true){Incoming=2,Dispatched=7,WindowDays=7,ReorderAt=6};
        Assert.Equal("Low",metric.Status);
        Assert.Equal(3,metric.Available);
        Assert.Equal(3L,metric.DaysOfCover);
        Assert.Equal(2L,metric.Suggested);
        Assert.Null((metric with {Current=false}).Suggested);
        Assert.Null((metric with {Dispatched=0}).DaysOfCover);
    }

    [Fact]
    public Task SupplyChangesRequireCurrentStock()=>VerifySupply(null);

    internal static async Task VerifySupply(Live.LiveStack? stack)
    {
        using var key=RSA.Create(2048);
        await using var f=Shopping(key,stack:stack,split:true);
        await SeedSecond(f);
        await using var g=new Fixture(f.Factory,SecondShop);
        var left=await PrepareRequest(f,units:3);
        var right=(await PrepareRequest(g,units:3)) with {Id=left.Id};
        async Task<VariantInfo> Read()
        {
            using var scope=f.Factory.Services.CreateScope();
            var view=await scope.ServiceProvider.GetRequiredService<IMerchandising>().Workspace(
                FirstShop.Sponsor,FirstShop.Tenant,FirstShop.Store,f.Id,default);
            return view!.Variants.Single();
        }
        var v=await Read();
        var command=new SupplyCommand(v.Id,1,v.Revision,v.Stock!.Revision,"threshold",4,true);
        Task<HttpStatusCode> Send(SupplyCommand change)=>f.Post(f.Path+"/supply",change);
        Assert.Equal(HttpStatusCode.BadRequest,await Send(command with {Confirmed=false}));
        Assert.Equal(HttpStatusCode.OK,await Send(command));
        Assert.Equal(HttpStatusCode.Conflict,await Send(command));
        Assert.Equal(4,(await Read()).Stock!.ReorderAt);
        var order=command with {Action="order",Reference="PO-1",ExpectedRevision=command.ExpectedRevision+1,Pin=v.Stock.Pin};
        Assert.Equal(HttpStatusCode.OK,await Send(order));
        var current=await Read();
        Assert.Equal(4,current.Stock!.Purchases.Single().Outstanding);
        Assert.Equal(HttpStatusCode.Conflict,await Send(order with {ExpectedRevision=current.Stock.Revision}));
        Assert.Equal(3,(await Read()).Available);
        var receipt=order with {Action="receive",Pin=null,Delivery="BOX1",ExpectedRevision=current.Stock.Revision,Units=2};
        Assert.Equal(HttpStatusCode.Conflict,await Send(receipt with {Units=5}));
        Assert.Equal(HttpStatusCode.OK,await Send(receipt));
        current=await Read();
        Assert.Equal(5,current.Available);
        Assert.Equal(2,current.Stock!.Purchases.Single().Outstanding);
        receipt=receipt with {ExpectedRevision=current.Stock.Revision};
        Assert.Equal(HttpStatusCode.Conflict,await Send(receipt));
        Assert.Equal(HttpStatusCode.OK,await Send(receipt with {Action="cancel",Delivery="",Units=0}));
        Assert.Equal(0,(await Read()).Stock!.Purchases.Single().Outstanding);
        var correction=command with {Action="decrease",ExpectedRevision=(await Read()).Stock!.Revision,
            Reference="Shelf breakage",Units=6};
        Assert.Equal(HttpStatusCode.Conflict,await Send(correction));
        Assert.Equal(HttpStatusCode.OK,await Send(correction with {Units=1}));
        current=await Read();
        Assert.Equal(4,current.Available);
        var last=current.Stock!.Movements.Last();
        Assert.Equal((5,4,"Shelf breakage"),(last.Before,last.After,last.Note));
        async Task Catalog(Fixture host)
        {
            using var buyer=Shopper(host,key,"alice");
            var shops=await buyer.GetFromJsonAsync<JsonElement>("/api/customer/split/catalog");
            Assert.Equal(4,shops[0].GetProperty("products")[0].GetProperty("options")[0].GetProperty("stock").GetInt32());
            Assert.Equal(3,shops[1].GetProperty("products")[0].GetProperty("options")[0].GetProperty("stock").GetInt32());
            Assert.DoesNotContain("PO-1",shops.GetRawText());
            Assert.DoesNotContain("Shelf breakage",shops.GetRawText());
        }
        await Catalog(f);
        if(stack!=null)
        {
            await using var reopened=Shopping(key,stack:stack,split:true);
            await Catalog(reopened);
            using var scope=reopened.Factory.Services.CreateScope();
            var restored=await scope.ServiceProvider.GetRequiredService<IMerchandising>().Workspace(
                FirstShop.Sponsor,FirstShop.Tenant,FirstShop.Store,f.Id,default);
            var saved=restored!.Variants.Single().Stock!;
            Assert.Equal(4,saved.ReorderAt);
            Assert.Equal("BOX1",saved.Purchases.Single().Receipts.Single().Reference);
            Assert.Equal(last,saved.Movements.Last());
        }
        using var session=f.Factory.Services.CreateScope();
        var studio=Assert.IsType<Studio>(session.ServiceProvider.GetRequiredService<IPreviewOrders>());
        Assert.Equal(SourceResult.Saved,await studio.Checkout(new IdentityKey(CustomerAuthenticationTests.Issuer,"alice"),
            left.Id,[(FirstShop,left),(SecondShop,right)],default));
        Assert.Equal(2,(await Read()).Available);
        Assert.Equal(HttpStatusCode.Conflict,await Send(correction with {ExpectedRevision=current.Stock.Revision,Units=3}));
    }

    private static async Task CheckInspection(Fixture f,Fixture other,ReturnAction inspect)
    {
        Task<HttpStatusCode> Save(ReturnAction action)=>f.Post(f.Path+"/returns",action);
        async Task<SourceResult> Execute(ReturnAction action)
        {
            using var scope=f.Factory.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<IMerchandising>().InspectReturn(
                FirstShop.Sponsor,FirstShop.Tenant,FirstShop.Store,f.Id,action,default);
        }
        async Task<VariantInfo> ReadVariant()
        {
            using var scope=f.Factory.Services.CreateScope();
            var view=await scope.ServiceProvider.GetRequiredService<IMerchandising>().Workspace(
                FirstShop.Sponsor,FirstShop.Tenant,FirstShop.Store,f.Id,default);
            return view!.Variants.Single();
        }
        async Task<InventoryItem> Stock()=>(await ReadVariant()).Stock!;
        var approve=inspect with {Action="restock",Grade="",Note="Approved for sale"};
        Assert.Equal(HttpStatusCode.NotFound,await other.Post(other.Path+"/returns",inspect));
        Assert.Equal(HttpStatusCode.BadRequest,await Save(inspect with {Confirmed=false}));
        Assert.False((inspect with {Grade="unknown"}).Valid());
        Assert.Equal(SourceResult.Conflict,await Execute(approve));
        Assert.Equal(HttpStatusCode.OK,await Save(inspect));
        Assert.Equal(SourceResult.Conflict,await Execute(inspect));
        Assert.Equal(HttpStatusCode.OK,await Save(inspect with {ExpectedRevision=3,Grade="damaged",Note="Torn"}));
        var lot=Assert.Single((await ReadVariant()).Returns);
        Assert.Equal((0,1,1,true),(lot.Uninspected,lot.Pending,lot.Damaged,lot.SameCount));
        Assert.Equal(1,(await Stock()).Quantity);
        Assert.Equal(SourceResult.Conflict,await Execute(approve with {ExpectedRevision=4,Units=2}));
        approve=approve with {ExpectedRevision=4};
        Assert.Equal(HttpStatusCode.OK,await Save(approve));
        Assert.Equal(SourceResult.Conflict,await Execute(approve));
        Assert.Equal(SourceResult.Conflict,await Execute(approve with {ExpectedRevision=5}));
        var stock=await Stock();
        Assert.Equal((2,1,1),(stock.Quantity,stock.Damaged,stock.Dispatched));
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/stock",new CountStock(inspect.Id,1,1,5,2,true,stock.Pin)));
        var counted=await ReadVariant();
        Assert.False(counted.Returns.Single().SameCount);
        Assert.Equal(1,counted.Stock!.Damaged);
        var dispose=approve with {ExpectedRevision=6,Action="write-off",Note="Disposed"};
        Assert.Equal(SourceResult.Saved,await Execute(dispose));
        Assert.Equal(SourceResult.Conflict,await Execute(dispose with {ExpectedRevision=7}));
        stock=await Stock();
        Assert.Equal((2,0),(stock.Quantity,stock.Damaged));
        Assert.Equal(["count","dispatch","inspect","inspect","restock","count","write-off"],stock.Movements.Select(m=>m.Action));
        Assert.All(stock.Movements,m=>Assert.NotEqual(Guid.Empty,m.Actor));
    }
}
