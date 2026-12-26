using System.Net;
using System.Net.Http.Json;
using Merchora.Application;
using Merchora.Infrastructure;
using Merchora.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using Xunit;

namespace Merchora.Tests;

public sealed class GalleryTests
{
    [Fact]
    public async Task GalleryFiltersLatestPrivateVersionsAndRefreshesApprovalsAcrossPages()
    {
        await using var factory=new ApiFactory { SeedStore=true };
        using var client=factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Identity","member");
        var root=$"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/drafts";
        var ids=Enumerable.Range(0,14).Select(_=>Guid.NewGuid()).ToArray();
        var rgb=new byte[256*256*3];
        rgb[3*32896]=255;
        var edit=new PhotoEdit(0,0,256,256,0,256,"png",Enhance:new Enhancement(5,0,0,0));
        async Task Add(int i,int head,PhotoEdit recipe) =>
            (await client.PostAsJsonAsync($"{root}/{ids[i]}/versions",
                new CreatePhotoVersion(Guid.NewGuid(),1,head,"preview",recipe))).EnsureSuccessStatusCode();
        for(int i=0;i<ids.Length;i++)
        {
            var draft=new SaveDraft(0,$"Mug {i:D2}",true,false,rgb,
                [new("brand","Demo",true),new("category","Drinkware",true),new("model","M1",true),
                 new("description","Private details",true),new("sellerSku",$"C-{i}",true)]);
            (await client.PutAsJsonAsync($"{root}/{ids[i]}",draft)).EnsureSuccessStatusCode();
            if(i>0) await Add(i,0,edit);
        }
        async Task<GalleryPage> Browse(GalleryQuery q)
        {
            var response=await client.PostAsJsonAsync(root+"/gallery",q);
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<GalleryPage>())!;
        }
        var query=new GalleryQuery(2,"mug",Confirmed:true,HasPreview:true,Ready:true,
            ProcessingStatus:"enhanced",ApprovalStatus:"pending");
        var page=await Browse(query);
        Assert.Equal(13,page.Total);
        Assert.Equal(ids[13],Assert.Single(page.Items).Id);
        var path=$"{root}/{ids[13]}";
        var before=await client.GetStringAsync(path);
        (await client.PostAsJsonAsync(path+"/photo-approvals",new ApprovePhoto(Guid.NewGuid(),1,1,1,true))).EnsureSuccessStatusCode();
        Assert.Empty((await Browse(query)).Items);
        Assert.Equal(ids[13],Assert.Single((await Browse(query with {Page=1,ApprovalStatus="approved"})).Items).Id);
        await Add(13,1,edit with {Enhance=null,Cutout=new Cutout("transparent",0,5)});
        Assert.Single((await Browse(query with {Page=1,ProcessingStatus="isolated",ApprovalStatus="prior"})).Items);
        (await client.PostAsJsonAsync(path+"/versions/restore",new RestorePhoto(Guid.NewGuid(),1,2,1,true))).EnsureSuccessStatusCode();
        var restored=Assert.Single((await Browse(query with {Page=1,ProcessingStatus="restored",ApprovalStatus="prior"})).Items);
        Assert.Equal((3,1),(restored.PhotoHead,restored.ApprovedPhoto));
        var batch=await client.PostAsJsonAsync(root+"/gallery/review",new GallerySelection([new(ids[13],1),new(ids[0],1)]));
        var items=(await batch.Content.ReadFromJsonAsync<DraftSummary[]>())!;
        Assert.All(items,item=>Assert.True(item.Ready));
        var json=await batch.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Private details",json);
        Assert.DoesNotContain("digest",json,StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("brightness",json,StringComparison.OrdinalIgnoreCase);
        Assert.Equal(restored,items[0]);
        Assert.Equal(("none","none"),(items[1].ProcessingStatus,items[1].ApprovalStatus));
        Assert.Equal(before,await client.GetStringAsync(path));
        foreach(var bad in new[]{query with {ProcessingStatus="running"},query with {ApprovalStatus="published"}})
            Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync(root+"/gallery",bad)).StatusCode);
        using var scope=factory.Services.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var sibling=await StoreTestData.Seed(db,new("test-issuer","member"));
        db.Add(new StudioDraft { TenantId=sibling.TenantId,StoreId=sibling.StoreId,Id=ids[13],Revision=1,Name="Sibling" });
        await db.SaveChangesAsync();
        var other=$"/api/tenants/{sibling.TenantId}/stores/{sibling.StoreId}/studio/drafts";
        var isolated=Assert.Single((await client.GetFromJsonAsync<DraftSummary[]>(other))!);
        Assert.Equal((0,0,"none","none"),(isolated.PhotoHead,isolated.ApprovedPhoto,isolated.ProcessingStatus,isolated.ApprovalStatus));
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync($"{other}/{ids[13]}/versions/3/thumbnail")).StatusCode);
    }

    [Fact]
    public async Task ReviewRequiresCurrentScopedRevisionsAndCannotWriteConfirmedFacts()
    {
        await using var factory = new ApiFactory { SeedStore = true };
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var sibling = await StoreTestData.Seed(db, new("test-issuer", "member"));
        var foreign = await StoreTestData.Seed(db, new("test-issuer", "other"));
        var root = $"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/drafts";
        var url = root + "/gallery/review";
        var refs = Enumerable.Range(0, GallerySelection.Limit).Select(_ => new DraftReference(Guid.NewGuid(), 1)).ToArray();
        var batch = new GallerySelection(refs);
        foreach (var item in refs)
            db.Add(new StudioDraft { TenantId = ApiFactory.Tenant, StoreId = ApiFactory.Store, Id = item.Id,
                Revision = 1, Name = "Confirmed mug", Confirmed = true });
        var otherId = Guid.NewGuid();
        foreach (var member in new[] { sibling, foreign })
            db.Add(new StudioDraft { TenantId = member.TenantId, StoreId = member.StoreId, Id = otherId,
                Revision = 1, Name = "Private" });
        await db.SaveChangesAsync();
        async Task Reject(object body, HttpStatusCode status)
        {
            using var reply = await client.PostAsJsonAsync(url, body);
            Assert.Equal(status, reply.StatusCode);
            Assert.DoesNotContain("mug", await reply.Content.ReadAsStringAsync());
            Assert.DoesNotContain("Private", await reply.Content.ReadAsStringAsync());
        }
        await Reject(batch, HttpStatusCode.Unauthorized);
        client.DefaultRequestHeaders.Add("X-Test-Identity", "member");
        foreach (var invalid in new object[] {
            new GallerySelection(null), new GallerySelection([]), new GallerySelection([null!]),
            new GallerySelection([new(Guid.Empty,1)]), new GallerySelection([new(refs[0].Id,0)]),
            new GallerySelection([refs[0], new(refs[0].Id,2)]),
            new GallerySelection([..refs, new(Guid.NewGuid(),1)]),
            new { items = new[] { new { refs[0].Id, revision = 1, confirmed = false, name = "Change" } } },
            new { items = refs, publish = true } })
            await Reject(invalid, HttpStatusCode.BadRequest);
        await Reject(new GallerySelection([refs[0],new(otherId,1)]), HttpStatusCode.NotFound);
        await Reject(new GallerySelection([refs[0],new(Guid.NewGuid(),1)]), HttpStatusCode.NotFound);
        var service = scope.ServiceProvider.GetRequiredService<IStudio>();
        Assert.Null(await service.ReviewSelection(new("wrong","member"),ApiFactory.Tenant,ApiFactory.Store,batch,default));
        using var response = await client.PostAsJsonAsync(url,batch);
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var rows = (await response.Content.ReadFromJsonAsync<DraftSummary[]>())!;
        Assert.Equal(refs.Select(x=>x.Id), rows.Select(x=>x.Id));
        Assert.All(rows, row => Assert.True(row.Confirmed));
        var current = await db.Set<StudioDraft>().SingleAsync(d => d.Id == refs[0].Id);
        current.Revision = 2;
        await db.SaveChangesAsync();
        await Reject(batch,HttpStatusCode.Conflict);
        (await db.StoreMembers.SingleAsync(m=>m.StoreId == ApiFactory.Store)).CanEditProducts = false;
        await db.SaveChangesAsync();
        await Reject(batch,HttpStatusCode.NotFound);
        var stored = await db.Set<StudioDraft>().AsNoTracking().Where(d=>d.StoreId == ApiFactory.Store).ToListAsync();
        Assert.Equal(refs.Length,stored.Count);
        Assert.All(stored, d => {
            Assert.True(d.Confirmed);
            Assert.Equal("Confirmed mug",d.Name);
            Assert.Equal(d.Id == refs[0].Id ? 2 : 1,d.Revision);
        });
    }

    [Fact]
    public async Task ReadinessFiltersBeforePagingAndReviewReturnsOnlyScopedSavedIndicators()
    {
        await using var factory = new ApiFactory { SeedStore = true };
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Identity","member");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var sibling = await StoreTestData.Seed(db, new("test-issuer", "member"));
        var root = $"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/drafts/gallery";
        var ids = Enumerable.Range(0, 17).Select(_ => Guid.NewGuid()).ToArray();
        for (var i = 0; i < ids.Length; i++)
        {
            var draft = new StudioDraft { TenantId = ApiFactory.Tenant, StoreId = ApiFactory.Store, Id = ids[i],
                Name = $"Cup {i:D2}", Revision = 1, Confirmed = i != 13 };
            foreach (var key in new[] { "brand", "category", "model", "description", "manufacturerSku" })
            {
                if (i == 14 && key == "model" || i == 15 && key == "manufacturerSku") continue;
                draft.Facts.Add(new StudioFact { Field = key, Value = $"private-{i}", Source = Provenance.UserConfirmed });
            }
            if (i == 16) draft.Facts.Add(new StudioFact { Field = "gtin", Value = "96385074", Source = Provenance.UserEntered });
            db.Add(draft);
        }
        var outside = new StudioDraft { TenantId = sibling.TenantId, StoreId = sibling.StoreId, Id = ids[14],
            Revision = 1, Name = "Other", Confirmed = true };
        outside.Facts.Add(new StudioFact { Field = "model", Value = "private-other", Source = Provenance.UserConfirmed });
        db.Add(outside);
        await db.SaveChangesAsync();

        async Task<GalleryPage> Browse(bool ready, int page)
        {
            using var result = await client.PostAsJsonAsync(root,new GalleryQuery(page,"cup",Ready:ready));
            result.EnsureSuccessStatusCode();
            Assert.DoesNotContain("private-",await result.Content.ReadAsStringAsync());
            return (await result.Content.ReadFromJsonAsync<GalleryPage>())!;
        }
        var filter = new GalleryQuery(2,"cup",MediaStatus:"none",TransferStatus:"none",RecognitionStatus:"none",ReviewStatus:"complete");
        using var filtered = await client.PostAsJsonAsync(root,filter);
        var workflow = await filtered.Content.ReadFromJsonAsync<GalleryPage>();
        Assert.Equal(13,workflow!.Total);
        Assert.Equal(ids[12],Assert.Single(workflow.Items).Id);
        foreach (var bad in new[] { filter with { MediaStatus="all" },filter with { TransferStatus="failed" },
            filter with { RecognitionStatus="verified" }, filter with { ReviewStatus="published" } })
            Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync(root,bad)).StatusCode);
        var ready = await Browse(true,2);
        Assert.Equal(13,ready.Total);
        Assert.Equal(ids[12],Assert.Single(ready.Items).Id);
        Assert.True(ready.Items[0].Ready);
        var incomplete = await Browse(false,1);
        Assert.Equal(4,incomplete.Total);
        Assert.Equal(1,incomplete.Items[0].UnconfirmedCount);
        Assert.True(incomplete.Items[1].MissingModel);
        Assert.True(incomplete.Items[2].MissingIdentifier);
        Assert.Equal(1,incomplete.Items[3].UnconfirmedCount);
        using var batch = await client.PostAsJsonAsync(root + "/review",
            new GallerySelection(incomplete.Items.Select(d=>new DraftReference(d.Id,d.Revision)).ToArray()));
        var json = await batch.Content.ReadAsStringAsync();
        Assert.DoesNotContain("private-",json);
        Assert.DoesNotContain("96385074",json);
        Assert.Equal(incomplete.Items,await batch.Content.ReadFromJsonAsync<DraftSummary[]>());
    }

    [Fact]
    public async Task RecordedRecognitionCanBeRetriedWithoutCompletingSellerReview()
    {
        await using var factory = new ApiFactory { SeedStore=true };
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Identity","member");
        var root = $"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/drafts";
        var path = root+"/"+Guid.NewGuid();
        var save = new SaveDraft(0,"Test",true,false,null,[new("brand","Private brand",true)],Recognition:"error");
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PutAsJsonAsync(path,save with { Recognition="verified" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await client.PutAsJsonAsync(path,save)).StatusCode);
        async Task<GalleryPage> Filter(string state)
        {
            using var response = await client.PostAsJsonAsync(root+"/gallery",new GalleryQuery(1,"",RecognitionStatus:state));
            Assert.DoesNotContain("Private brand",await response.Content.ReadAsStringAsync());
            return (await response.Content.ReadFromJsonAsync<GalleryPage>())!;
        }
        var failed = Assert.Single((await Filter("error")).Items);
        var retry = save with { ExpectedRevision=1, Recognition="matched", Changes=null };
        Assert.Equal(HttpStatusCode.OK,(await client.PutAsJsonAsync(path,retry)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await client.PutAsJsonAsync(path,retry)).StatusCode);
        Assert.Empty((await Filter("error")).Items);
        var updated = Assert.Single((await Filter("matched")).Items);
        Assert.False(updated.Ready);
        Assert.Equal("missing",updated.ReviewStatus);
        Assert.Equal(failed.Revision+1,updated.Revision);
        Assert.Equal("UserConfirmed",(await client.GetFromJsonAsync<DraftView>(path))!.Facts["brand"].Source);
    }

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
            new {page=1, search="", ready="false"}, new {page=1, search="", confirmed="false"}, new {page=1, search="", hasPreview=1},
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
