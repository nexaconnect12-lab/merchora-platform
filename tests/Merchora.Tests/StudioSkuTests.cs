using System.Net;
using System.Net.Http.Json;
using Merchora.Application;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Merchora.Tests;

public sealed class StudioSkuTests
{
    [Theory]
    [InlineData("sellerSku","manufacturerSku")]
    [InlineData("manufacturerSku","sellerSku")]
    public async Task IdentifiersArePrivateIndependentAndReservedWithinStore(string field,string other)
    {
        await using var factory = new ApiFactory { SeedStore = true };
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Identity","member");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var sibling = await StoreTestData.Seed(db,new("test-issuer","member"));
        var foreign = await StoreTestData.Seed(db,new("test-issuer","other"));
        string Root(Guid tenant,Guid store) => $"/api/tenants/{tenant}/stores/{store}/studio/drafts";
        var root = Root(ApiFactory.Tenant,ApiFactory.Store);
        var first = root + "/" + Guid.NewGuid();
        var second = root + "/" + Guid.NewGuid();
        var create = new SaveDraft(0,"Cup",true,false,null,[new(field,"  001-Ab.c_9/Z  ",true)]);
        async Task Put(string path,SaveDraft body,HttpStatusCode expected)
        {
            using var response = await client.PutAsJsonAsync(path,body);
            Assert.Equal(expected,response.StatusCode);
        }
        async Task Duplicate(string path,SaveDraft body)
        {
            using var response = await client.PutAsJsonAsync(path,body);
            Assert.Equal(HttpStatusCode.Conflict,response.StatusCode);
            Assert.Equal($"{{\"error\":\"duplicate_sku\",\"field\":\"{field}\"}}",await response.Content.ReadAsStringAsync());
        }
        foreach (var invalid in new[]{"-bad","bad value","x\ny","!","商品",new string('A',65)})
            await Put(first,create with { Changes=[new(field,invalid)] },HttpStatusCode.BadRequest);
        await Put(first,create,HttpStatusCode.OK);
        var current = (await client.GetFromJsonAsync<DraftView>(first))!;
        Assert.Equal(new SavedFact("001-Ab.c_9/Z","UserConfirmed"),current.Facts[field]);
        var duplicate = create with { Changes=[new(field,"001-aB.C_9/z")] };
        await Duplicate(second,duplicate);
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(second)).StatusCode);
        await Put(Root(sibling.TenantId,sibling.StoreId)+"/"+Guid.NewGuid(),duplicate,HttpStatusCode.OK);
        await Put(Root(foreign.TenantId,foreign.StoreId)+"/"+Guid.NewGuid(),duplicate,HttpStatusCode.NotFound);
        await Put(second,create with { Changes=[new(other,"001-ab.c_9/z"),new(field,"Other")] },HttpStatusCode.OK);
        await Duplicate(second,duplicate with { ExpectedRevision=1, Changes=[new("brand","Rejected"),new(field,"001-ab.c_9/z")] });
        var unchanged = (await client.GetFromJsonAsync<DraftView>(second))!;
        Assert.Equal(1,unchanged.Revision);
        Assert.False(unchanged.Facts.ContainsKey("brand"));
        Assert.Equal("Other",unchanged.Facts[field].Value);
        await Put(first,create with { ExpectedRevision=1, Changes=[new(field,"")] },HttpStatusCode.Conflict);
        await Put(first,create with { ExpectedRevision=1, Changes=[new(field,"other",true,true)] },HttpStatusCode.Conflict);
        await Put(first,create with { ExpectedRevision=1, Changes=[new(field,"",false,true)] },HttpStatusCode.OK);
        await Put(second,duplicate with { ExpectedRevision=1 },HttpStatusCode.OK);
        await Put(second,duplicate with { ExpectedRevision=2, Changes=[new(field,"001-aB.C_9/z",true)] },HttpStatusCode.OK);
        var saved = (await client.GetFromJsonAsync<DraftView>(second))!;
        Assert.Equal("UserConfirmed",saved.Facts[field].Source);
        Assert.Equal("UserEntered",saved.Facts[other].Source);
        Assert.DoesNotContain("001-",await client.GetStringAsync(root));
        (await db.StoreMembers.SingleAsync(m=>m.StoreId==ApiFactory.Store)).CanEditProducts=false;
        await db.SaveChangesAsync();
        await Put(first,duplicate with { ExpectedRevision=2 },HttpStatusCode.NotFound);
    }
}
