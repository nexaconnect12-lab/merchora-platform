using System.Net;
using System.Net.Http.Json;
using Merchora.Application;
using Merchora.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using Xunit;

namespace Merchora.Tests;

// The process-wide decoder limit can reject a request before it reaches the storage fault.
[CollectionDefinition("Private originals", DisableParallelization = true)]
public sealed class OriginalCollection { }

[Collection("Private originals")]
public sealed class OriginalTests
{
    private sealed class Objects : IPrivateObjects
    {
        public bool Enabled => true;
        public Dictionary<Guid, byte[]> Data { get; } = [];
        public bool LoseReply { get; set; }
        public int Calls { get; private set; }

        public Task<bool> CreateOnly(Guid key, byte[] bytes, CancellationToken ct)
        {
            Calls++;
            var created = Data.TryAdd(key, bytes);
            if (LoseReply) throw new IOException();
            return Task.FromResult(created);
        }

        public Task<byte[]?> Get(Guid key, int expectedLength, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(Data.GetValueOrDefault(key));
        }
    }

    private static byte[] Image(SKEncodedImageFormat format, int width = 3, int height = 2)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.Red);
        using var data = bitmap.Encode(format, 90);
        return data.ToArray();
    }

    [Fact]
    public async Task ListingProfilesRenderExactSizesWithoutChangingOrRereadingOriginalForThumbnails()
    {
        var storage = new Objects();
        await using var factory = new ApiFactory { SeedStore = true };
        await using var host = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IPrivateObjects>(storage)));
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Identity","member");
        var draft = $"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/drafts/{Guid.NewGuid()}";
        (await client.PutAsJsonAsync(draft,new SaveDraft(0,"Cup",true,false,null))).EnsureSuccessStatusCode();
        var original=Image(SKEncodedImageFormat.Png,1600,1600);
        using var content=new ByteArrayContent(original);
        content.Headers.ContentType=new("image/png");
        content.Headers.Add("X-Draft-Revision","1");
        (await client.PutAsync(draft+"/original",content)).EnsureSuccessStatusCode();
        var head=0;
        foreach(var (width,height,cw,ch) in new[]{(1024,1024,1600,1600),(800,1000,1280,1600),
            (960,720,1600,1200),(640,640,1600,1600),(256,256,1600,1600)})
        {
            var edit=new PhotoEdit((1600-cw)/2,(1600-ch)/2,cw,ch,0,Math.Max(width,height),"jpeg",Quality:80);
            var request=new CreatePhotoVersion(Guid.NewGuid(),1,head,"original",edit);
            (await client.PostAsJsonAsync(draft+"/versions",request)).EnsureSuccessStatusCode();
            var path=draft+"/versions/"+(++head);
            var bytes=await client.GetByteArrayAsync(path);
            Assert.InRange(bytes.Length,1,5_000_000);
            using var photo=SKBitmap.Decode(bytes);
            Assert.Equal((width,height),(photo.Width,photo.Height));
            var reads=storage.Calls;
            using var thumb=SKBitmap.Decode(await client.GetByteArrayAsync(path+"/thumbnail"));
            Assert.Equal(160,Math.Max(thumb.Width,thumb.Height));
            Assert.Equal(width*thumb.Height,height*thumb.Width);
            Assert.Equal(reads,storage.Calls);
        }
        Assert.Equal(original,await client.GetByteArrayAsync(draft+"/original"));
    }

    [Fact]
    public async Task SyncResumesReplaysAndRechecksScopeWithoutReplacingPhotos()
    {
        var storage = new Objects();
        await using var factory = new ApiFactory { SeedStore = true };
        await using var host = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IPrivateObjects>(storage)));
        using var client = host.CreateClient();
        var id = Guid.NewGuid();
        var root = $"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/drafts/{id}";
        static Angle Describe(byte[] bytes) => new("image/png",bytes.Length,Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes)));
        using var bitmap = new SKBitmap(900,600);
        new Random(17).NextBytes(bitmap.GetPixelSpan());
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Png,90);
        var first=encoded.ToArray();
        var second=Image(SKEncodedImageFormat.Png);
        byte[] bytes=[..first,..second];
        Assert.InRange(bytes.Length,SyncRequest.Block+1,SyncRequest.Block*2);
        var plan=new SyncRequest("probe",0,"Cup",[Describe(first),Describe(second)]);
        async Task<SyncReply?> Send(SyncRequest input,HttpStatusCode status=HttpStatusCode.OK)
        {
            using var reply=await client.PostAsJsonAsync(root+"/sync",input);
            Assert.Equal(status,reply.StatusCode);
            return status==HttpStatusCode.OK ? await reply.Content.ReadFromJsonAsync<SyncReply>() : null;
        }
        await Send(plan,HttpStatusCode.Unauthorized);
        client.DefaultRequestHeaders.Add("X-Test-Identity","member");
        await Send(plan with { Photos=[Describe(second),Describe(second)] },HttpStatusCode.BadRequest);
        var append=plan with { Action="append", Chunk=bytes[..SyncRequest.Block] };
        var commit=plan with { Action="commit" };
        await Send(append);
        await Send(append,HttpStatusCode.Conflict);
        await Send(commit,HttpStatusCode.Conflict);
        Assert.Equal(SyncRequest.Block,(await Send(plan))!.Offset);
        await Send(plan with { Name="Different" },HttpStatusCode.Conflict);
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(root)).StatusCode);
        await Send(plan with { Action="discard" });
        Assert.Equal(0,(await Send(plan))!.Offset);
        await Send(append);
        var tail=append with { Offset=SyncRequest.Block,Chunk=bytes[SyncRequest.Block..] };
        tail.Chunk![^1]^=1;
        await Send(tail);
        await Send(commit,HttpStatusCode.BadRequest);
        Assert.Empty(storage.Data);
        await Send(append);
        await Send(tail with { Chunk=bytes[SyncRequest.Block..] });
        storage.LoseReply=true;
        await Send(commit,HttpStatusCode.ServiceUnavailable);
        var drafts = root[..root.LastIndexOf('/')];
        async Task<DraftSummary> Status(string state)
        {
            using var page = await client.PostAsJsonAsync(drafts+"/gallery",
                new GalleryQuery(1,"cup",MediaStatus:"photos",TransferStatus:state,ReviewStatus:"missing"));
            return Assert.Single((await page.Content.ReadFromJsonAsync<GalleryPage>())!.Items);
        }
        async Task Retry(int revision,HttpStatusCode expected)
        {
            using var response = await client.PostAsJsonAsync(drafts+"/retry-transfer",new DraftReference(id,revision));
            Assert.Equal(expected,response.StatusCode);
        }
        Assert.Equal(id,(await Status("pending")).Id);
        var calls = storage.Calls;
        await Retry(2,HttpStatusCode.Conflict);
        Assert.Equal(calls,storage.Calls);
        await Retry(1,HttpStatusCode.ServiceUnavailable);
        Assert.Equal(1,(await Status("pending")).Revision);
        storage.LoseReply=false;
        await Retry(1,HttpStatusCode.OK);
        calls = storage.Calls;
        await Retry(1,HttpStatusCode.OK);
        Assert.Equal(calls,storage.Calls);
        Assert.Equal(1,(await Status("stored")).Revision);
        Assert.Equal(1,(await Send(plan))!.Revision);
        Assert.Equal(1,(await Send(commit))!.Revision);
        Assert.Equal(2,storage.Data.Count);
        Assert.Equal(first,await client.GetByteArrayAsync(root+"/angles/0"));
        Assert.Equal(second,await client.GetByteArrayAsync(root+"/angles/1"));
        Assert.Equal(2,(await client.GetFromJsonAsync<DraftView>(root))!.AngleCount);
        await Send(plan with { ExpectedRevision=1,Photos=[Describe(second)] },HttpStatusCode.Conflict);
        Assert.Equal(HttpStatusCode.OK,(await client.PutAsJsonAsync(root,new SaveDraft(1,"Verified",true,false,null))).StatusCode);
        await Send(commit with { ExpectedRevision=1 },HttpStatusCode.Conflict);
        await Send(commit with { ExpectedRevision=2 },HttpStatusCode.Conflict);
        Assert.Equal(1,(await Send(commit))!.Revision);
        Assert.Equal("Verified",(await client.GetFromJsonAsync<DraftView>(root))!.Name);
        using var scope=host.Services.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.Empty(await db.Set<StudioBlock>().ToListAsync());
        Assert.All(await db.Set<StudioAngle>().ToListAsync(),a=>Assert.Null(a.Pending));
        Assert.Single(await db.Set<StudioReceipt>().ToListAsync());
        var reorder = commit with { Name="Verified", ExpectedRevision=2, Primary=1,
            Photos=[Describe(second),Describe(first)] };
        Assert.Equal(3,(await Send(reorder))!.Revision);
        Assert.Equal(3,(await Send(reorder))!.Revision);
        Assert.Equal(1,(await client.GetFromJsonAsync<DraftView>(root))!.PrimaryPhoto);
        Assert.Equal(second,await client.GetByteArrayAsync(root+"/angles/0"));
        Assert.Equal(2,storage.Data.Count);
        await Send(reorder with { Primary=2 },HttpStatusCode.BadRequest);
        await Send(reorder with { Primary=0 },HttpStatusCode.Conflict);
        var angleVersion = new CreatePhotoVersion(Guid.NewGuid(),3,0,"angle-1");
        var created = await client.PostAsJsonAsync(root+"/versions",angleVersion);
        Assert.Equal(HttpStatusCode.OK,created.StatusCode);
        Assert.Equal(3,(await created.Content.ReadFromJsonAsync<VersionInfo>())!.Width);
        var snapshot = await client.GetByteArrayAsync(root+"/versions/1");
        var third=Image(SKEncodedImageFormat.Jpeg);
        var replace=reorder with { ExpectedRevision=3, Primary=0,
            Photos=[Describe(third) with { Type="image/jpeg" },Describe(first)] };
        Assert.Equal(new[]{0},(await Send(replace with { Action="probe" }))!.Needed);
        await Send(replace with { Action="append",Chunk=third });
        Assert.Equal(4,(await Send(replace))!.Revision);
        Assert.Equal(third,await client.GetByteArrayAsync(root+"/angles/0"));
        Assert.Equal(snapshot,await client.GetByteArrayAsync(root+"/versions/1"));
        Assert.Equal(HttpStatusCode.Conflict,(await client.PostAsJsonAsync(root+"/versions",
            angleVersion with { Operation=Guid.NewGuid(),Head=1 })).StatusCode);
        Assert.Equal(3,storage.Data.Count);
        Assert.Equal(5,(await Send(reorder with { ExpectedRevision=4 }))!.Revision);
        Assert.Equal(second,await client.GetByteArrayAsync(root+"/angles/0"));
        Assert.Equal(first,await client.GetByteArrayAsync(root+"/angles/1"));
        Assert.Equal(3,storage.Data.Count);
        (await db.StoreMembers.SingleAsync(m=>m.StoreId==ApiFactory.Store)).CanEditProducts=false;
        await db.SaveChangesAsync();
        await Send(commit,HttpStatusCode.NotFound);
        await Retry(5,HttpStatusCode.NotFound);
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(root+"/angles/0")).StatusCode);
    }

    [Theory]
    [InlineData(SKEncodedImageFormat.Png, "image/png")]
    [InlineData(SKEncodedImageFormat.Jpeg, "image/jpeg")]
    [InlineData(SKEncodedImageFormat.Webp, "image/webp")]
    public async Task PrivateOriginalIsCreateOnlyAndRecoverable(SKEncodedImageFormat format, string type)
    {
        var storage = new Objects();
        await using var factory = new ApiFactory { SeedStore = true };
        await using var host = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IPrivateObjects>(storage)));
        using var client = host.CreateClient();
        var draft = $"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/drafts/{Guid.NewGuid()}";
        var path = draft + "/original";
        var photo = Image(format);
        async Task<HttpStatusCode> Put(string url, byte[] bytes, string? mime = null, int revision = 1)
        {
            using var content = new ByteArrayContent(bytes);
            content.Headers.ContentType = new(mime ?? type);
            content.Headers.Add("X-Draft-Revision", revision.ToString());
            using var response = await client.PutAsync(url, content);
            return response.StatusCode;
        }

        Assert.Equal(HttpStatusCode.Unauthorized, await Put(path, photo));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(path)).StatusCode);
        client.DefaultRequestHeaders.Add("X-Test-Identity","member");
        Assert.Equal(HttpStatusCode.NotFound, await Put(path, photo));
        Assert.True((await client.PutAsJsonAsync(draft, new SaveDraft(0,"Cup",true,false,null))).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, await Put(path, photo[..^5]));
        Assert.Equal(HttpStatusCode.BadRequest, await Put(path, [..photo,0]));
        Assert.Equal(HttpStatusCode.BadRequest, await Put(path, Image(format,8193)));
        Assert.Equal(HttpStatusCode.BadRequest, await Put(path, photo, type == "image/png" ? "image/jpeg" : "image/png"));
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, await Put(path, photo,"image/svg+xml"));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, await Put(path, new byte[OriginalLimits.Bytes+1]));
        Assert.Equal(HttpStatusCode.Conflict, await Put(path, photo,revision:2));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(0,storage.Calls);

        storage.LoseReply = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await Put(path,photo));
        Assert.Single(storage.Data);
        storage.LoseReply = false;
        Assert.Equal(HttpStatusCode.Conflict, await Put(path, Image(format,5)));
        Assert.Equal(HttpStatusCode.NoContent, await Put(path,photo));
        var entry = Assert.Single(storage.Data);
        using var download = await client.GetAsync(path);
        Assert.True(download.Headers.CacheControl?.NoStore);
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal(type, download.Content.Headers.ContentType?.MediaType);
        Assert.Equal(photo, await download.Content.ReadAsByteArrayAsync());
        var row = (await client.GetFromJsonAsync<DraftView>(draft))!;
        Assert.True(row.OriginalBound && row.Confirmed);
        Assert.Equal(1,row.Revision);
        var version = new CreatePhotoVersion(Guid.NewGuid(),1,0,"original");
        (await client.PostAsJsonAsync(draft+"/versions",version)).EnsureSuccessStatusCode();
        var png = await client.GetByteArrayAsync(draft+"/versions/1");
        using var rendered = SKBitmap.Decode(png);
        Assert.Equal(3,rendered.Width);
        Assert.Equal(photo,storage.Data[entry.Key]);
        storage.Data[entry.Key][0] ^= 1;
        Assert.Equal(HttpStatusCode.ServiceUnavailable,(await client.PostAsJsonAsync(draft+"/versions",
            version with { Operation=Guid.NewGuid(),Head=1 })).StatusCode);
        Assert.Equal(png,await client.GetByteArrayAsync(draft+"/versions/1"));
        Assert.Single((await client.GetFromJsonAsync<VersionInfo[]>(draft+"/versions"))!);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync(path)).StatusCode);
        storage.Data.Clear();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, await Put(path,Image(format,5)));
        Assert.Equal(HttpStatusCode.NoContent, await Put(path,photo));
        Assert.Equal(photo,storage.Data[entry.Key]);

        var calls = storage.Calls;
        async Task Denied(string url)
        {
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(url)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, await Put(url,photo));
            Assert.Equal(calls,storage.Calls);
        }
        await Denied(path.Replace(ApiFactory.Tenant.ToString(),Guid.NewGuid().ToString()));
        await Denied(path.Replace(ApiFactory.Store.ToString(),Guid.NewGuid().ToString()));
        client.DefaultRequestHeaders.Remove("X-Test-Identity");
        client.DefaultRequestHeaders.Add("X-Test-Identity","stranger");
        await Denied(path);
        client.DefaultRequestHeaders.Remove("X-Test-Identity");
        client.DefaultRequestHeaders.Add("X-Test-Identity","member");
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.Equal(entry.Key,(await db.Set<StudioOriginal>().SingleAsync()).ObjectId);
        var sibling = await StoreTestData.Seed(db, new("test-issuer", "member"));
        var foreign = await StoreTestData.Seed(db, new("test-issuer", "stranger"));
        var siblingDraft = draft.Replace(ApiFactory.Store.ToString(), sibling.StoreId.ToString());
        Assert.True((await client.PutAsJsonAsync(siblingDraft, new SaveDraft(0,"Sibling",false,false,null))).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(siblingDraft + "/original")).StatusCode);
        var foreignPath = path.Replace(ApiFactory.Store.ToString(), foreign.StoreId.ToString())
            .Replace(ApiFactory.Tenant.ToString(), foreign.TenantId.ToString());
        await Denied(foreignPath);
        (await db.StoreMembers.SingleAsync(m => m.StoreId == ApiFactory.Store)).CanEditProducts = false;
        await db.SaveChangesAsync();
        await Denied(path);
    }
}
