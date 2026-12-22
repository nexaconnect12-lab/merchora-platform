using System.Net;
using System.Net.Http.Json;
using Merchora.Application;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using Xunit;

namespace Merchora.Tests;

public sealed class GalleryTests
{
    [Fact]
    public async Task ImagesAreRateLimitedSeparatelyFromSellerCommands()
    {
        await using var factory = new ApiFactory { SeedStore = true };
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Identity", "member");
        var root = $"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/drafts";
        var path = $"{root}/{Guid.NewGuid()}";
        for (var i = 0; i < 60; i++)
        {
            using var response = await client.GetAsync(path + "/thumbnail");
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync(path + "/preview")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync(path, new SaveDraft(0, "Cup", false, false, null))).StatusCode);
    }

    [Fact]
    public async Task GalleryScopesSearchPagesAndBothImageSizesToCurrentEditor()
    {
        await using var factory = new ApiFactory { SeedStore = true };
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var sibling = await StoreTestData.Seed(db, new("test-issuer", "member"));
        var foreign = await StoreTestData.Seed(db, new("test-issuer", "other"));
        var id = Guid.NewGuid();
        var rgb = new byte[256 * 256 * 3];
        rgb[0] = 255;
        void Add(Guid tenant, Guid store, Guid key, string name, byte[]? image = null)
            => db.Add(new StudioDraft { TenantId = tenant, StoreId = store, Id = key, Name = name,
                Revision = 1, Capture = image, Confirmed = image != null });
        Add(ApiFactory.Tenant, ApiFactory.Store, id, "A mug 50%_off", rgb);
        for (int i = 0; i < 13; i++) Add(ApiFactory.Tenant, ApiFactory.Store, Guid.NewGuid(), "Blue mug");
        Add(sibling.TenantId, sibling.StoreId, id, "Sibling secret");
        Add(foreign.TenantId, foreign.StoreId, id, "Foreign secret", rgb);
        await db.SaveChangesAsync();

        static string Root(Guid tenant, Guid store) => $"/api/tenants/{tenant}/stores/{store}/studio/drafts";
        var root = Root(ApiFactory.Tenant, ApiFactory.Store);
        async Task Denied(string path, HttpStatusCode expected)
        {
            Assert.Equal(expected, (await client.PostAsJsonAsync(path + "/gallery", new GalleryQuery(1, ""))).StatusCode);
            foreach (var size in new[] { "thumbnail", "preview" })
                Assert.Equal(expected, (await client.GetAsync($"{path}/{id}/{size}")).StatusCode);
        }
        async Task<GalleryPage> Browse(int page, string search, string order = "nameAsc", bool? confirmed = null, bool? preview = null)
        {
            using var response = await client.PostAsJsonAsync(root + "/gallery", new GalleryQuery(page, search, order, confirmed, preview));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            Assert.DoesNotContain("capture", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
            return (await response.Content.ReadFromJsonAsync<GalleryPage>())!;
        }

        var service = scope.ServiceProvider.GetRequiredService<IStudio>();
        var differentIssuer = new IdentityKey("other-issuer", "member");
        Assert.Null(await service.Browse(differentIssuer, ApiFactory.Tenant, ApiFactory.Store, new(1, ""), default));
        Assert.Null(await service.Preview(differentIssuer, ApiFactory.Tenant, ApiFactory.Store, id, false, default));
        await Denied(root, HttpStatusCode.Unauthorized);
        client.DefaultRequestHeaders.Add("X-Test-Identity","member");
        foreach (var bad in new[] { new GalleryQuery(0,""), new(int.MaxValue,""), new(1,"bad\n"), new(1,null), new(1,new string('a',121)) })
            Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync(root+"/gallery",bad)).StatusCode);
        foreach (var bad in new object[] {
            new {page=1, search="", order="revision"}, new {page=1, search="", order=(string?)null},
            new {page=1, search="", confirmed="false"}, new {page=1, search="", hasPreview=1},
            new {page=1, search="", storeId=foreign.StoreId} })
            Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync(root+"/gallery",bad)).StatusCode);
        var first = await Browse(1," mUG ");
        var second = await Browse(2,"mug");
        var descending = await Browse(1,"mug","nameDesc");
        var tail = await Browse(2,"mug","nameDesc");
        Assert.Equal(id, tail.Items.Last().Id);
        Assert.Equal(first.Items.Concat(second.Items).Skip(1), descending.Items.Concat(tail.Items).SkipLast(1));
        var filtered = await Browse(1,"MUG","nameDesc",false,false);
        Assert.Equal(13,filtered.Total);
        Assert.Equal(descending.Items,filtered.Items);
        Assert.Equal(tail.Items[0], Assert.Single((await Browse(2,"mug","nameDesc",false,false)).Items));
        Assert.Equal(id,Assert.Single((await Browse(1,"50%","nameAsc",true,true)).Items).Id);
        Assert.Empty((await Browse(1,"mug","nameAsc",true,false)).Items);
        Assert.Empty((await Browse(1,"mug","nameAsc",false,true)).Items);
        Assert.Equal(0,(await Browse(1,"secret","nameDesc",true,true)).Total);
        Assert.Equal(14,first.Total);
        Assert.Equal(12,first.Items.Length);
        Assert.Equal(2,second.Items.Length);
        Assert.Equal(14,first.Items.Concat(second.Items).Select(x=>x.Id).Distinct().Count());
        Assert.Equal(first.Items,(await Browse(1,"")).Items);
        Assert.Equal(12,(await client.GetFromJsonAsync<DraftSummary[]>(root))!.Length);
        Assert.Empty((await Browse(3,"")).Items);
        Assert.Empty((await Browse(1,"secret")).Items);
        var hit = Assert.Single((await Browse(1,"%_")).Items);
        Assert.True(hit.HasPreview && hit.Confirmed);
        Assert.Equal(id,hit.Id);
        foreach (var (size, pixels) in new[] { ("thumbnail",128), ("preview",256) })
        {
            using var image = await client.GetAsync($"{root}/{id}/{size}");
            Assert.Equal(HttpStatusCode.OK,image.StatusCode);
            Assert.True(image.Headers.CacheControl?.NoStore);
            Assert.Equal("image/png",image.Content.Headers.ContentType?.MediaType);
            using var decoded = SKBitmap.Decode(await image.Content.ReadAsByteArrayAsync());
            Assert.Equal(pixels,decoded.Width);
            Assert.Equal(pixels,decoded.Height);
            if (pixels == 256) Assert.Equal(SKColors.Red,decoded.GetPixel(0,0));
            Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync($"{Root(sibling.TenantId,sibling.StoreId)}/{id}/{size}")).StatusCode);
        }
        await Denied(Root(foreign.TenantId,foreign.StoreId),HttpStatusCode.NotFound);
        await Denied(Root(foreign.TenantId,ApiFactory.Store),HttpStatusCode.NotFound);
        client.DefaultRequestHeaders.Remove("X-Test-Identity");
        client.DefaultRequestHeaders.Add("X-Test-Identity","other");
        await Denied(root,HttpStatusCode.NotFound);
        client.DefaultRequestHeaders.Remove("X-Test-Identity");
        client.DefaultRequestHeaders.Add("X-Test-Identity","member");
        (await db.StoreMembers.SingleAsync(m=>m.StoreId == ApiFactory.Store)).CanEditProducts = false;
        await db.SaveChangesAsync();
        await Denied(root,HttpStatusCode.NotFound);
        Assert.Equal(16,await db.Set<StudioDraft>().CountAsync());
        Assert.All(await db.Set<StudioDraft>().AsNoTracking().ToListAsync(), d => Assert.Equal(1,d.Revision));
    }
}
