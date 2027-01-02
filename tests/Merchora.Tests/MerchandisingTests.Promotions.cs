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
    private static async Task<PromotionCommand> CampaignFor(Fixture f,int percent,string coupon="")
    {
        var view=await f.View();
        var v=view.Variants.Single();
        return new(v.Id,view.DraftRevision,v.Revision,v.Stock!.Revision,
            view.Listings!.Channels.Single(l=>l.Channel=="store").Revision,percent,coupon,24,false,true);
    }

    [Fact]
    public async Task PromotionRequiresCurrentApprovedListing()
    {
        using var key=RSA.Create(2048);
        await using var f=Shopping(key,split:true);
        await PrepareRequest(f);
        var input=await CampaignFor(f,10,"SAVE10");
        Task<HttpStatusCode> Save(PromotionCommand x)=>f.Post(f.Path+"/promotion",x);
        Assert.Equal(HttpStatusCode.BadRequest,await Save(input with {Confirmed=false}));
        Assert.Equal(HttpStatusCode.BadRequest,await Save(input with {Coupon="bad code"}));
        Assert.Equal(HttpStatusCode.Conflict,await Save(input with {ListingRevision=99}));
        Assert.Equal(HttpStatusCode.OK,await Save(input));
        Assert.Equal(HttpStatusCode.Conflict,await Save(input));
        var variant=(await f.View()).Variants.Single();
        Assert.Equal(3,variant.Available);
        var campaign=variant.Stock!.Campaign!;
        Assert.True(campaign.Active(input.ListingRevision,campaign.Starts));
        Assert.False(campaign.Active(input.ListingRevision,campaign.Ends));
        Assert.False(campaign.Active(input.ListingRevision+1,campaign.Starts));
        Assert.Equal(9.05m,campaign.UnitPrice(10.05m));
        Assert.Equal(HttpStatusCode.OK,await Save(input with {Stop=true,Hours=0,Coupon="",Percent=0,ExpectedRevision=variant.Stock.Revision}));
        Assert.Null((await f.View()).Variants.Single().Stock!.Campaign);
    }

    [Fact]
    public Task PromotionSplitPrices()=>VerifyPromotion(null);

    internal static async Task VerifyPromotion(Live.LiveStack? stack)
    {
        using var key=RSA.Create(2048);
        await using var f=Shopping(key,stack:stack,split:true);
        await SeedSecond(f);
        await using var g=new Fixture(f.Factory,SecondShop);
        await PrepareRequest(f);
        await PrepareRequest(g);
        using var buyer=Shopper(f,key,"alice");
        const string route="/api/customer/split";
        async Task<JsonElement[]> Options()=> (await buyer.GetFromJsonAsync<JsonElement>(route+"/catalog"))
            .EnumerateArray().Select(s=>s.GetProperty("products")[0].GetProperty("options")[0]).ToArray();
        var original=await Options();
        Assert.Equal(HttpStatusCode.OK,await f.Post(f.Path+"/promotion",await CampaignFor(f,10)));
        Assert.Equal(HttpStatusCode.OK,await g.Post(g.Path+"/promotion",await CampaignFor(g,25,"TOTE25")));
        var options=await Options();
        var coupon=options[1].GetProperty("coupon");
        Assert.Equal("TOTE25",coupon.GetProperty("code").GetString());
        Assert.False(options[0].TryGetProperty("coupon",out _));
        Assert.Equal(10000,options[0].GetProperty("regularCents").GetInt32());
        Assert.Equal(10000,options[1].GetProperty("cents").GetInt32());
        static object Pick(JsonElement o,int? cents=null)=>new {id=o.GetProperty("id").GetString(),
            cents=cents??o.GetProperty("cents").GetInt32(),quantity=2};
        async Task<HttpResponseMessage> Send(Guid id,object first,object second)=>await buyer.PostAsJsonAsync(route,
            new {id,address="Demo home",confirmed=true,stores=new[]{new[]{first},new[]{second}}});
        var id=Guid.NewGuid();
        var left=Pick(options[0]);
        var right=Pick(coupon);
        Assert.Equal(HttpStatusCode.Conflict,(await Send(id,Pick(original[0]),right)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await Send(id,right,left)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await Send(id,left,Pick(coupon,1))).StatusCode);
        var result=await Send(id,left,right);
        result.EnsureSuccessStatusCode();
        var rows=(await result.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orders");
        Assert.Equal(18000,rows[0].GetProperty("total").GetInt32());
        Assert.Equal(15000,rows[1].GetProperty("total").GetInt32());
        var end=(await CampaignFor(g,0)) with {Stop=true,Hours=0};
        Assert.Equal(HttpStatusCode.OK,await g.Post(g.Path+"/promotion",end));
        Assert.Equal(HttpStatusCode.Conflict,(await Send(Guid.NewGuid(),left,right)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await Send(id,left,right)).StatusCode);
        Assert.Equal(1,(await g.View()).Variants.Single().Available);
    }
}
