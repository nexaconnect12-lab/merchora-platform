using System.Net;
using System.Net.Http.Json;
using Merchora.Application;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Merchora.Tests;

public sealed class SourcingTests
{
    [Fact]
    public async Task SharedShopsKeepDraftNotesPrivateAndPreserveReadyApprovedProducts()
    {
        await using var factory = new ApiFactory { SeedStore = true };
        using var client = factory.CreateClient();
        var root = $"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/drafts";
        var a = root + "/" + Guid.NewGuid();
        var b = root + "/" + Guid.NewGuid();
        var path = a + "/sourcing";
        var shops = path + "/shops";
        var other = b + "/sourcing";
        var shop = new SaveShop(Guid.NewGuid(),0,"Central","CentralWorld","TH","THB");
        var link = new SaveSource(shop.Id,1,1,0,"BKK-001","Third floor");
        async Task<HttpStatusCode> Post(string url, object input) => (await client.PostAsJsonAsync(url,input)).StatusCode;
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,await Post(shops,shop));
        client.DefaultRequestHeaders.Add("X-Test-Identity","member");
        Assert.Equal(HttpStatusCode.NotFound,await Post(shops,shop));
        (await client.PutAsJsonAsync(a,new SaveDraft(0,"Mug",true,false,new byte[256*256*3],
            [new("brand","Orchard",true),new("category","Kitchen",true),new("model","M1",true),
             new("description","Tea mug",true),new("sellerSku","MUG-1",true)]))).EnsureSuccessStatusCode();
        (await client.PutAsJsonAsync(b,new SaveDraft(0,"Bag",false,false,null))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK,await Post(a+"/versions",new CreatePhotoVersion(Guid.NewGuid(),1,0,"preview",
            new PhotoEdit(0,0,256,256,0,256,"png"))));
        Assert.Equal(HttpStatusCode.OK,await Post(a+"/photo-approvals",new ApprovePhoto(Guid.NewGuid(),1,1,1,true)));
        async Task<string> Snapshot()
        {
            var gallery = await client.PostAsJsonAsync(root+"/gallery",new GalleryQuery(1,"mug",Ready:true,ApprovalStatus:"approved"));
            Assert.Single((await gallery.Content.ReadFromJsonAsync<GalleryPage>())!.Items);
            return string.Join("|",await client.GetStringAsync(a),await client.GetStringAsync(a+"/photo-approvals"),
                Convert.ToBase64String(await client.GetByteArrayAsync(a+"/versions/1")),await gallery.Content.ReadAsStringAsync());
        }
        var before = await Snapshot();
        Assert.Equal(HttpStatusCode.NotFound,await Post(path,link));
        Assert.Equal(HttpStatusCode.OK,await Post(shops,shop));
        Assert.Equal(HttpStatusCode.Conflict,await Post(shops,shop));
        Assert.Equal(HttpStatusCode.Conflict,await Post(shops,shop with { Id=Guid.NewGuid() }));
        Assert.Equal(HttpStatusCode.OK,await Post(path,link));
        Assert.Equal(HttpStatusCode.Conflict,await Post(path,link));
        Assert.Equal(HttpStatusCode.Conflict,await Post(other,link with { DraftRevision=2 }));
        var view = await client.GetFromJsonAsync<SourcingView>(other);
        Assert.Null(view!.Source);
        Assert.Equal(shop.Id,Assert.Single(view.Shops).Id);
        Assert.Equal(HttpStatusCode.OK,await Post(other,link with { Notes="Personal shopper",SupplierReference="" }));
        Assert.Equal(HttpStatusCode.OK,await Post(other+"/shops",shop with { ExpectedRevision=1,Branch="Bangkok" }));
        Assert.Equal(HttpStatusCode.Conflict,await Post(path,link with { ExpectedRevision=1 }));
        var response = await client.GetAsync(path);
        Assert.True(response.Headers.CacheControl!.NoStore);
        var saved = (await response.Content.ReadFromJsonAsync<SourcingView>())!;
        Assert.Equal("Bangkok",Assert.Single(saved.Shops).Branch);
        Assert.Equal(new DraftSource(shop.Id,1,"BKK-001","Third floor"),saved.Source);
        Assert.Equal(HttpStatusCode.OK,await Post(path,link with { ExpectedRevision=1,ShopRevision=2,Notes="Updated" }));
        Assert.Equal(before,await Snapshot());

        foreach (var foreign in new[]{ApiFactory.Tenant,ApiFactory.Store})
        {
            var denied = path.Replace(foreign.ToString(),Guid.NewGuid().ToString());
            Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(denied)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,await Post(denied,link));
            Assert.Equal(HttpStatusCode.NotFound,await Post(denied+"/shops",shop));
        }
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        (await db.StoreMembers.SingleAsync()).CanEditProducts=false;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,await Post(path,link));
        Assert.Equal(HttpStatusCode.NotFound,await Post(shops,shop));
    }

    [Fact]
    public async Task RejectsInvalidCodesControlCharactersAndInventoryClaims()
    {
        await using var factory = new ApiFactory { SeedStore=true };
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Identity","member");
        var path = $"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/drafts/{Guid.NewGuid()}/sourcing";
        var shop = new SaveShop(Guid.NewGuid(),0,"Shop","","TH","THB");
        foreach(var invalid in new[]{shop with { Country="XX" },shop with { Currency="XXX" },shop with { Name=" " },
            shop with { Branch="A\0B" },shop with { Id=Guid.Empty },shop with { ExpectedRevision=-1 }})
            Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync(path+"/shops",invalid)).StatusCode);
        var link = new SaveSource(shop.Id,1,1,0,"",new string('a',1001));
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync(path,link)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync(path,new {
            link.ShopId,link.ShopRevision,link.DraftRevision,link.ExpectedRevision,link.SupplierReference,Notes="",Stock=10
        })).StatusCode);
    }
}
