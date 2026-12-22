using System.Net;
using System.Net.Http.Json;
using Merchora.Application;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Merchora.Tests;

public sealed class StudioGtinTests
{
    [Theory]
    [InlineData("96385074")]
    [InlineData("036000291452")]
    [InlineData("4006381333931")]
    [InlineData("10012345000017")]
    public void RejectsEverySingleDigitError(string value)
    {
        Assert.True(Gtin.Valid(value));
        for (int i = 0; i < value.Length; i++)
            foreach (char digit in "0123456789")
                if (digit != value[i]) Assert.False(Gtin.Valid(value[..i] + digit + value[(i+1)..]));
    }

    [Fact]
    public async Task PaddedCodesShareOneStoreReservationAndProtectConfirmedValues()
    {
        await using var factory = new ApiFactory { SeedStore = true };
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Identity","member");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var sibling = await StoreTestData.Seed(db,new("test-issuer","member"));
        var foreign = await StoreTestData.Seed(db,new("test-issuer","other"));
        static string Root(Guid tenant, Guid store) => $"/api/tenants/{tenant}/stores/{store}/studio/drafts";
        var root = Root(ApiFactory.Tenant,ApiFactory.Store);
        var first = root + "/" + Guid.NewGuid();
        var second = root + "/" + Guid.NewGuid();
        static SaveDraft Code(string value,int revision=0,bool confirm=false,bool replace=false)
            => new(revision,"Mug",false,false,null,[new("gtin",value,confirm,replace)]);
        async Task Put(string path, SaveDraft body, HttpStatusCode expected)
        {
            using var response = await client.PutAsJsonAsync(path,body);
            Assert.Equal(expected,response.StatusCode);
        }
        foreach (var invalid in new[]{"00000000","96385073","96385 074","９6385074","03600029145","4006381333930","100123450000170"})
            await Put(first,Code(invalid),HttpStatusCode.BadRequest);
        await Put(first,Code("",confirm:true),HttpStatusCode.BadRequest);
        await Put(first,Code("036000291452"),HttpStatusCode.OK);
        var initial = (await client.GetFromJsonAsync<DraftView>(first))!;
        Assert.Equal(new SavedFact("036000291452","UserEntered"),initial.Facts["gtin"]);
        using var duplicate = await client.PutAsJsonAsync(second,Code("00036000291452"));
        Assert.Equal(HttpStatusCode.Conflict,duplicate.StatusCode);
        Assert.Equal("{\"error\":\"duplicate_gtin\",\"field\":\"gtin\"}",await duplicate.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(second)).StatusCode);
        await Put(Root(sibling.TenantId,sibling.StoreId)+"/"+Guid.NewGuid(),Code("0036000291452"),HttpStatusCode.OK);
        await Put(Root(foreign.TenantId,foreign.StoreId)+"/"+Guid.NewGuid(),Code("036000291452"),HttpStatusCode.NotFound);
        await Put(first,Code("036000291452",1,true),HttpStatusCode.OK);
        await Put(first,Code("0036000291452",2),HttpStatusCode.Conflict);
        await Put(first,Code("",2),HttpStatusCode.Conflict);
        await Put(second,Code("96385074"),HttpStatusCode.OK);
        await Put(first,Code("00000096385074",2,true,true) with {Name="Rejected"},HttpStatusCode.Conflict);
        var unchanged = (await client.GetFromJsonAsync<DraftView>(first))!;
        Assert.Equal(2,unchanged.Revision);
        Assert.Equal("Mug",unchanged.Name);
        Assert.Equal(new SavedFact("036000291452","UserConfirmed"),unchanged.Facts["gtin"]);
        await Put(first,Code("4006381333931",1,false,true),HttpStatusCode.Conflict);
        await Put(first,Code("4006381333931",2,false,true),HttpStatusCode.OK);
        Assert.Equal("UserEntered",(await client.GetFromJsonAsync<DraftView>(first))!.Facts["gtin"].Source);
        await Put(second,Code("00036000291452",1,true),HttpStatusCode.OK);
        await Put(second,Code("",2,false,true),HttpStatusCode.OK);
        Assert.False((await client.GetFromJsonAsync<DraftView>(second))!.Facts.ContainsKey("gtin"));
        Assert.DoesNotContain("4006381333931",await client.GetStringAsync(root));
        (await db.StoreMembers.SingleAsync(m=>m.StoreId==ApiFactory.Store)).CanEditProducts=false;
        await db.SaveChangesAsync();
        await Put(second,Code("4006381333931",3),HttpStatusCode.NotFound);
    }
}
