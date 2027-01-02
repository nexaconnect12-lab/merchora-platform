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
}
