using System.Net;
using System.Net.Http.Json;
using Merchora.Application;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Merchora.Tests;

public sealed class StudioTests
{
    [Theory]
    [InlineData("jpeg")]
    [InlineData("webp")]
    public async Task QualityBindsReplayAndThumbnailsUseSavedVersions(string format)
    {
        await using var factory=new ApiFactory { SeedStore=true };
        using var client=factory.CreateClient();
        var path=$"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/drafts/{Guid.NewGuid()}";
        var versions=path+"/versions";
        var thumb=versions+"/1/thumbnail";
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync(thumb)).StatusCode);
        client.DefaultRequestHeaders.Add("X-Test-Identity","member");
        var rgb=new byte[256*256*3];
        new Random(42).NextBytes(rgb);
        (await client.PutAsJsonAsync(path,new SaveDraft(0,"Fabric",true,false,rgb))).EnsureSuccessStatusCode();
        var before=await client.GetStringAsync(path);
        var edit=new PhotoEdit(0,0,256,192,0,240,format,Quality:40);
        var input=new CreatePhotoVersion(Guid.NewGuid(),1,0,"preview",edit);
        foreach(var invalid in new[]{edit with { Quality=39 },edit with { Quality=96 },edit with { Format="png" }})
            Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync(versions,input with {Edit=invalid})).StatusCode);
        var saved=await client.PostAsJsonAsync(versions,input);
        saved.EnsureSuccessStatusCode();
        var info=await saved.Content.ReadFromJsonAsync<VersionInfo>();
        var first=await client.GetByteArrayAsync(versions+"/1");
        Assert.Equal(first.Length,info!.ByteCount);
        Assert.InRange(info.ByteCount,1,5_000_000);
        Assert.Equal((240,180,edit),(info.Width,info.Height,info.Edit));
        var high=input with {Edit=edit with {Quality=95}};
        Assert.Equal(HttpStatusCode.Conflict,(await client.PostAsJsonAsync(versions,high)).StatusCode);
        (await client.PostAsJsonAsync(versions,high with {Operation=Guid.NewGuid(),Head=1})).EnsureSuccessStatusCode();
        Assert.True(first.Length<(await client.GetByteArrayAsync(versions+"/2")).Length);
        var response=await client.GetAsync(thumb);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal("image/png",response.Content.Headers.ContentType?.MediaType);
        var bytes=await response.Content.ReadAsByteArrayAsync();
        Assert.InRange(bytes.Length,1,128_000);
        using var bitmap=SkiaSharp.SKBitmap.Decode(bytes);
        Assert.Equal((160,120),(bitmap.Width,bitmap.Height));
        Assert.Equal(first,await client.GetByteArrayAsync(versions+"/1"));
        Assert.Equal(before,await client.GetStringAsync(path));
    }

    [Fact]
    public async Task RestoreCopiesApprovedBytesExactlyAndNeverTransfersApproval()
    {
        await using var factory=new ApiFactory {SeedStore=true};
        using var client=factory.CreateClient();
        var path=$"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/drafts/{Guid.NewGuid()}";
        var versions=path+"/versions";
        var approvals=path+"/photo-approvals";
        var route=versions+"/restore";
        var request=new RestorePhoto(Guid.NewGuid(),1,2,1,true);
        async Task<HttpStatusCode> Post(RestorePhoto input) => (await client.PostAsJsonAsync(route,input)).StatusCode;
        Assert.Equal(HttpStatusCode.Unauthorized,await Post(request));
        client.DefaultRequestHeaders.Add("X-Test-Identity","member");
        var rgb=new byte[256*256*3];
        new Random(35).NextBytes(rgb);
        (await client.PutAsJsonAsync(path,new SaveDraft(0,"Bag",true,false,rgb))).EnsureSuccessStatusCode();
        var draft=await client.GetStringAsync(path);
        var edit=new PhotoEdit(4,8,120,100,90,96,"jpeg");
        var first=new CreatePhotoVersion(Guid.NewGuid(),1,0,"preview",edit);
        (await client.PostAsJsonAsync(versions,first)).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync(approvals,new ApprovePhoto(Guid.NewGuid(),1,1,1,true))).EnsureSuccessStatusCode();
        var previous=await client.GetStringAsync(approvals);
        var original=await client.GetByteArrayAsync(versions+"/1");
        Assert.Equal(HttpStatusCode.Conflict,await Post(request));
        (await client.PostAsJsonAsync(versions,new CreatePhotoVersion(Guid.NewGuid(),1,1,"preview"))).EnsureSuccessStatusCode();
        var second=await client.GetByteArrayAsync(versions+"/2");
        foreach(var bad in new[]{request with {Confirmed=false},request with {Number=2},request with {Number=0},
            request with {Head=50},request with {Operation=Guid.Empty}})
            Assert.Equal(HttpStatusCode.BadRequest,await Post(bad));
        Assert.Equal(HttpStatusCode.Conflict,await Post(request with {Revision=2}));
        Assert.Equal(HttpStatusCode.Conflict,await Post(request with {Operation=first.Operation}));
        Assert.Equal(HttpStatusCode.NotFound,(await client.PostAsJsonAsync(route.Replace(ApiFactory.Store.ToString(),Guid.NewGuid().ToString()),request)).StatusCode);
        using var scope=factory.Services.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var member=await db.StoreMembers.SingleAsync();
        member.CanApproveProducts=false;
        await db.SaveChangesAsync();
        var restored=await client.PostAsJsonAsync(route,request);
        restored.EnsureSuccessStatusCode();
        var info=(await restored.Content.ReadFromJsonAsync<VersionInfo>())!;
        Assert.Equal((3,"version-1","restore-v1",96,80,edit),(info.Number,info.Source,info.Method,info.Width,info.Height,info.Edit));
        var copy=await client.GetAsync(versions+"/3");
        Assert.Equal("image/jpeg",copy.Content.Headers.ContentType?.MediaType);
        Assert.Equal(original,await copy.Content.ReadAsByteArrayAsync());
        Assert.Equal(HttpStatusCode.Conflict,await Post(request with {Operation=Guid.NewGuid()}));
        Assert.Equal(HttpStatusCode.Conflict,await Post(request with {Head=3,Number=2}));
        Assert.Equal(HttpStatusCode.Conflict,(await client.PostAsJsonAsync(versions,
            new CreatePhotoVersion(request.Operation,1,2,"version-1",edit))).StatusCode);
        Assert.Equal(HttpStatusCode.OK,await Post(request with {Head=3,Number=2,Operation=Guid.NewGuid()}));
        Assert.Equal(info,await (await client.PostAsJsonAsync(route,request)).Content.ReadFromJsonAsync<VersionInfo>());
        Assert.Equal(4,(await client.GetFromJsonAsync<VersionInfo[]>(versions))!.Length);
        Assert.Equal(original,await client.GetByteArrayAsync(versions+"/1"));
        Assert.Equal(second,await client.GetByteArrayAsync(versions+"/2"));
        Assert.Equal(second,await client.GetByteArrayAsync(versions+"/4"));
        Assert.Equal(draft,await client.GetStringAsync(path));
        member.CanApproveProducts=true;
        await db.SaveChangesAsync();
        Assert.Equal(previous,await client.GetStringAsync(approvals));
        member.CanEditProducts=false;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound,await Post(request));
        Assert.Equal(HttpStatusCode.NotFound,await Post(request with {Operation=Guid.NewGuid(),Head=4}));
    }

    [Fact]
    public async Task PhotoApprovalsRequireFreshRightsAndRetainEveryPrivateApproval()
    {
        await using var factory=new ApiFactory {SeedStore=true};
        using var client=factory.CreateClient();
        var path=$"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/drafts/{Guid.NewGuid()}";
        var versions=path+"/versions";
        var route=path+"/photo-approvals";
        var request=new ApprovePhoto(Guid.NewGuid(),1,1,1,true);
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.PostAsJsonAsync(route,request)).StatusCode);
        client.DefaultRequestHeaders.Add("X-Test-Identity","member");
        (await client.PutAsJsonAsync(path,new SaveDraft(0,"Bag",true,false,new byte[256*256*3]))).EnsureSuccessStatusCode();
        var draft=await client.GetStringAsync(path);
        async Task Add(int head) => (await client.PostAsJsonAsync(versions,
            new CreatePhotoVersion(Guid.NewGuid(),1,head,"preview"))).EnsureSuccessStatusCode();
        async Task<HttpStatusCode> Post(ApprovePhoto input) => (await client.PostAsJsonAsync(route,input)).StatusCode;
        await Add(0);
        var bytes=await client.GetByteArrayAsync(versions+"/1");
        Assert.Equal(HttpStatusCode.BadRequest,await Post(request with {Confirmed=false}));
        Assert.Equal(HttpStatusCode.Conflict,await Post(request with {Revision=2}));
        Assert.Equal(HttpStatusCode.NotFound,(await client.PostAsJsonAsync(route.Replace(ApiFactory.Store.ToString(),Guid.NewGuid().ToString()),request)).StatusCode);
        using var scope=factory.Services.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var member=await db.StoreMembers.SingleAsync();
        Assert.True((await client.GetFromJsonAsync<PhotoReview>(route))!.CanApprove);
        member.CanApproveProducts=false;
        await db.SaveChangesAsync();
        Assert.False((await client.GetFromJsonAsync<PhotoReview>(route))!.CanApprove);
        Assert.Equal(HttpStatusCode.NotFound,await Post(request));
        member.CanApproveProducts=true;
        await db.SaveChangesAsync();
        await Add(1);
        Assert.Equal(HttpStatusCode.Conflict,await Post(request));
        request=request with {Head=2};
        Assert.Equal(HttpStatusCode.OK,await Post(request));
        Assert.Equal(HttpStatusCode.Conflict,await Post(request with {Number=2}));
        Assert.Equal(HttpStatusCode.Conflict,await Post(request with {Operation=Guid.NewGuid()}));
        Assert.Equal(HttpStatusCode.OK,await Post(request with {Number=2,Operation=Guid.NewGuid()}));
        await Add(2);
        Assert.Equal(HttpStatusCode.OK,await Post(request));
        var history=(await client.GetFromJsonAsync<PhotoReview>(route))!.History;
        Assert.Equal(new[]{2,1},history.Select(a=>a.Number));
        Assert.All(history,a=>Assert.True(a.ByYou));
        Assert.Equal(bytes,await client.GetByteArrayAsync(versions+"/1"));
        Assert.Equal(draft,await client.GetStringAsync(path));
        member.CanApproveProducts=false;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound,await Post(request));
        member.CanEditProducts=false;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(route)).StatusCode);
    }

    [Fact]
    public async Task EnhancedVersionsPreserveMaskAndParentAndBindEveryAdjustment()
    {
        await using var factory = new ApiFactory { SeedStore = true };
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Identity","member");
        var path = $"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/drafts/{Guid.NewGuid()}";
        var rgb = new byte[256*256*3];
        for (int y=50;y<200;y++)
            for (int x=50;x<200;x++) rgb[(y*256+x)*3]=150;
        rgb[(100*256+100)*3]=200;
        (await client.PutAsJsonAsync(path,new SaveDraft(0,"Case",true,false,rgb))).EnsureSuccessStatusCode();
        var before=await client.GetStringAsync(path);
        var versions=path+"/versions";
        var tones=new Enhancement(10,20,-100,50);
        var edit=new PhotoEdit(0,0,256,256,0,256,"png",new Cutout("transparent",0,10),tones);
        var request=new CreatePhotoVersion(Guid.NewGuid(),1,0,"preview",edit);
        foreach (var bad in new[]{tones with {Brightness=51},tones with {Contrast=-51},
            tones with {Saturation=-101},tones with {Sharpen=101}})
            Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync(versions,
                request with {Edit=edit with {Enhance=bad}})).StatusCode);
        (await client.PostAsJsonAsync(versions,request)).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync(versions,request)).EnsureSuccessStatusCode();
        foreach (var changed in new[]{tones with {Brightness=0},tones with {Contrast=0},
            tones with {Saturation=0},tones with {Sharpen=0}})
            Assert.Equal(HttpStatusCode.Conflict,(await client.PostAsJsonAsync(versions,
                request with {Edit=edit with {Enhance=changed}})).StatusCode);
        var png=await client.GetByteArrayAsync(versions+"/1");
        using var first=SkiaSharp.SKBitmap.Decode(png);
        Assert.Equal(0,first.GetPixel(10,10).Alpha);
        using var transparentThumb=SkiaSharp.SKBitmap.Decode(await client.GetByteArrayAsync(versions+"/1/thumbnail"));
        Assert.Equal(0,transparentThumb.GetPixel(5,5).Alpha);
        Assert.Equal(new SkiaSharp.SKColor(38,38,38),first.GetPixel(50,50));
        Assert.Equal(new SkiaSharp.SKColor(65,65,65),first.GetPixel(100,100));
        var solid=edit with {Cutout=new Cutout("#123456",0,10)};
        (await client.PostAsJsonAsync(versions,new CreatePhotoVersion(Guid.NewGuid(),1,1,"version-1",solid))).EnsureSuccessStatusCode();
        using var second=SkiaSharp.SKBitmap.Decode(await client.GetByteArrayAsync(versions+"/2"));
        Assert.Equal(new SkiaSharp.SKColor(18,52,86),second.GetPixel(10,10));
        var white=edit with { Cutout=new Cutout("#ffffff",0,10) };
        (await client.PostAsJsonAsync(versions,new CreatePhotoVersion(Guid.NewGuid(),1,2,"preview",white))).EnsureSuccessStatusCode();
        using var whiteThumb=SkiaSharp.SKBitmap.Decode(await client.GetByteArrayAsync(versions+"/3/thumbnail"));
        Assert.Equal(SkiaSharp.SKColors.White,whiteThumb.GetPixel(5,5));
        var history=(await client.GetFromJsonAsync<VersionInfo[]>(versions))!;
        Assert.Equal(new[]{white,solid,edit},history.Select(v=>v.Edit));
        Assert.Equal(png,await client.GetByteArrayAsync(versions+"/1"));
        Assert.Equal(before,await client.GetStringAsync(path));
        var longest=new PhotoEdit(4000,4000,4000,4000,270,1024,"webp",new Cutout("transparent",3,160),new Enhancement(-50,-50,-100,100),95);
        var json=System.Text.Json.JsonSerializer.Serialize(longest);
        Assert.True(json.Length<=256);
        Assert.Equal(longest,System.Text.Json.JsonSerializer.Deserialize<PhotoEdit>(json));
    }

    [Fact]
    public async Task EdgeCutoutsKeepEnclosedDetailsAndBindBackgroundToImmutableHistory()
    {
        await using var factory = new ApiFactory { SeedStore = true };
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Identity","member");
        var path = $"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/drafts/{Guid.NewGuid()}";
        var rgb = new byte[256*256*3];
        for (int y=50;y<200;y++)
            for (int x=50;x<200;x++)
                if (x<90 || x>150 || y<90 || y>150) rgb[(y*256+x)*3]=150;
        (await client.PutAsJsonAsync(path,new SaveDraft(0,"Ring",true,false,rgb))).EnsureSuccessStatusCode();
        var before=await client.GetStringAsync(path);
        var versions=path+"/versions";
        var mask=new Cutout("transparent",0,32);
        var edit=new PhotoEdit(0,0,256,256,0,256,"png",mask);
        var request=new CreatePhotoVersion(Guid.NewGuid(),1,0,"preview",edit);
        foreach (var bad in new[]{edit with {Format="jpeg"},edit with {Cutout=mask with {Corner=4}},
            edit with {Cutout=mask with {Background="#bad"}},edit with {Cutout=mask with {Tolerance=161}},
            edit with {Cutout=mask with {Tolerance=150}}})
            Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync(versions,request with {Edit=bad})).StatusCode);
        (await client.PostAsJsonAsync(versions,request)).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync(versions,request)).EnsureSuccessStatusCode();
        var png=await client.GetByteArrayAsync(versions+"/1");
        using var first=SkiaSharp.SKBitmap.Decode(png);
        Assert.Equal(0,first.GetPixel(10,10).Alpha);
        Assert.Equal(150,first.GetPixel(60,60).Red);
        Assert.Equal(SkiaSharp.SKColors.Black,first.GetPixel(120,120));
        var solid=edit with {Cutout=mask with {Background="#123456"}};
        Assert.Equal(HttpStatusCode.Conflict,(await client.PostAsJsonAsync(versions,request with {Edit=solid})).StatusCode);
        (await client.PostAsJsonAsync(versions,new CreatePhotoVersion(Guid.NewGuid(),1,1,"version-1",solid))).EnsureSuccessStatusCode();
        using var second=SkiaSharp.SKBitmap.Decode(await client.GetByteArrayAsync(versions+"/2"));
        Assert.Equal(new SkiaSharp.SKColor(18,52,86),second.GetPixel(10,10));
        Assert.Equal(first.GetPixel(60,60),second.GetPixel(60,60));
        var history=(await client.GetFromJsonAsync<VersionInfo[]>(versions))!;
        Assert.Equal(new[]{solid,edit},history.Select(v=>v.Edit));
        Assert.Equal(png,await client.GetByteArrayAsync(versions+"/1"));
        Assert.Equal(before,await client.GetStringAsync(path));
    }

    [Fact]
    public async Task EditsRotateBeforeCroppingAndBindTheExactRecipeToTheVersion()
    {
        await using var factory = new ApiFactory { SeedStore = true };
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Identity","member");
        var path = $"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/drafts/{Guid.NewGuid()}";
        var rgb = new byte[256*256*3];
        // The lower left patch moves to the top left after a clockwise turn.
        for (var y=192;y<256;y++)
            for (var x=0;x<96;x++) rgb[(y*256+x)*3]=255;
        (await client.PutAsJsonAsync(path,new SaveDraft(0,"Case",true,false,rgb))).EnsureSuccessStatusCode();
        var before = await client.GetStringAsync(path);
        var versions = path+"/versions";
        var edit = new PhotoEdit(8,16,48,64,90,32,"png");
        var request = new CreatePhotoVersion(Guid.NewGuid(),1,0,"preview",edit);
        foreach (var invalid in new[]{edit with { X=230 },edit with { Y=-1 },edit with { Rotation=91 },
            edit with { Width=0 },edit with { LongEdge=65 },edit with { Format="svg" }})
            Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync(versions,request with {Edit=invalid})).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync(versions,request with {Source="version-1"})).StatusCode);
        (await client.PostAsJsonAsync(versions,request)).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync(versions,request)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict,(await client.PostAsJsonAsync(versions,request with {Edit=edit with { X=7 }})).StatusCode);
        var png = await client.GetByteArrayAsync(versions+"/1");
        using var first = SkiaSharp.SKBitmap.Decode(png);
        Assert.Equal((24,32),(first.Width,first.Height));
        using var tiny=SkiaSharp.SKBitmap.Decode(await client.GetByteArrayAsync(versions+"/1/thumbnail"));
        Assert.Equal((24,32),(tiny.Width,tiny.Height));
        Assert.Equal(SkiaSharp.SKColors.Red,first.GetPixel(12,16));
        foreach (var (head,format) in new[]{(1,"jpeg"),(2,"webp")})
        {
            var next = new PhotoEdit(0,0,32,24,270,16,format);
            (await client.PostAsJsonAsync(versions,new CreatePhotoVersion(Guid.NewGuid(),1,head,"version-1",next)))
                .EnsureSuccessStatusCode();
            var image = await client.GetAsync(versions+"/"+(head+1));
            Assert.Equal("image/"+format,image.Content.Headers.ContentType?.MediaType);
            using var bitmap = SkiaSharp.SKBitmap.Decode(await image.Content.ReadAsByteArrayAsync());
            Assert.Equal((16,12),(bitmap.Width,bitmap.Height));
            Assert.True(bitmap.GetPixel(8,6).Red>240);
        }
        var history = (await client.GetFromJsonAsync<VersionInfo[]>(versions))!;
        Assert.Equal(3,history.Length);
        Assert.Equal(edit,history[^1].Edit);
        Assert.Equal(png,await client.GetByteArrayAsync(versions+"/1"));
        Assert.Equal(before,await client.GetStringAsync(path));
    }

    [Fact]
    public async Task PrivateVersionsAreScopedReplayableAndIndependentOfConfirmedDrafts()
    {
        await using var factory = new ApiFactory { SeedStore = true };
        using var client = factory.CreateClient();
        var list = $"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/drafts";
        var path = $"{list}/{Guid.NewGuid()}";
        var versions = path+"/versions";
        var request = new CreatePhotoVersion(Guid.NewGuid(),1,0,"preview");
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.PostAsJsonAsync(versions,request)).StatusCode);
        client.DefaultRequestHeaders.Add("X-Test-Identity","member");
        var rgb = new byte[256*256*3];
        rgb[0]=255;
        var draft = new SaveDraft(0,"Cup",true,false,rgb,
            [new("brand","Demo",true),new("category","Drinkware",true),new("model","M1",true),
             new("description","Small cup",true),new("sellerSku","C-1",true)]);
        (await client.PutAsJsonAsync(path,draft)).EnsureSuccessStatusCode();
        var before = await client.GetStringAsync(path);
        Assert.Empty((await client.GetFromJsonAsync<VersionInfo[]>(versions))!);
        foreach (var invalid in new[] {request with { Source="../preview" },request with { Head=null },
            request with { Operation=Guid.Empty },request with { Source="angle-7" },request with { Head=50 }})
            Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync(versions,invalid)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await client.PostAsJsonAsync(versions,request with { Source="original" })).StatusCode);
        var saved = await client.PostAsJsonAsync(versions,request);
        saved.EnsureSuccessStatusCode();
        var first = await saved.Content.ReadFromJsonAsync<VersionInfo>();
        Assert.Equal(1,first!.Number);
        var replay = await client.PostAsJsonAsync(versions,request);
        Assert.Equal(first,await replay.Content.ReadFromJsonAsync<VersionInfo>());
        foreach (var conflict in new[] {request with { Source="original" },request with { Operation=Guid.NewGuid() }})
            Assert.Equal(HttpStatusCode.Conflict,(await client.PostAsJsonAsync(versions,conflict)).StatusCode);
        var second = request with { Operation=Guid.NewGuid(), Head=1 };
        (await client.PostAsJsonAsync(versions,second)).EnsureSuccessStatusCode();
        Assert.Equal(new[]{2,1},(await client.GetFromJsonAsync<VersionInfo[]>(versions))!.Select(v=>v.Number));
        var image = await client.GetAsync(versions+"/1");
        Assert.True(image.Headers.CacheControl?.NoStore);
        Assert.Equal("image/png",image.Content.Headers.ContentType?.MediaType);
        using var decoded = SkiaSharp.SKBitmap.Decode(await image.Content.ReadAsByteArrayAsync());
        Assert.Equal(SkiaSharp.SKColors.Red,decoded.GetPixel(0,0));
        Assert.Equal(before,await client.GetStringAsync(path));
        Assert.True(Assert.Single((await client.GetFromJsonAsync<DraftSummary[]>(list))!).Ready);
        async Task Denied(string route)
        {
            Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(route)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(route+"/1")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(route+"/1/thumbnail")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,(await client.PostAsJsonAsync(route,request)).StatusCode);
        }
        await Denied(versions.Replace(ApiFactory.Store.ToString(),Guid.NewGuid().ToString()));
        await Denied(versions.Replace(ApiFactory.Tenant.ToString(),Guid.NewGuid().ToString()));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        (await db.StoreMembers.SingleAsync()).CanEditProducts=false;
        await db.SaveChangesAsync();
        await Denied(versions);
    }

    [Fact]
    public async Task ReadyDraftAcceptsOnePreviewAtCurrentRevisionWithoutChangingConfirmedFacts()
    {
        await using var factory = new ApiFactory { SeedStore = true };
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Identity", "member");
        var list = $"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/drafts";
        var path = $"{list}/{Guid.NewGuid()}";
        var create = new SaveDraft(0, "Test pouch", true, false, null,
            [new("brand","Demo",true), new("category","Bags",true), new("model","P1",true),
             new("description","Canvas pouch",true), new("sellerSku","DEMO-P1",true)]);
        (await client.PutAsJsonAsync(path,create)).EnsureSuccessStatusCode();
        var before = (await client.GetFromJsonAsync<DraftView>(path))!;
        Assert.Null(before.Capture);
        Assert.True(Assert.Single((await client.GetFromJsonAsync<DraftSummary[]>(list))!).Ready);
        var attach = new SaveDraft(1, before.Name, false, false, new byte[256 * 256 * 3]);
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PutAsJsonAsync(path,attach with { Capture = [1] })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await client.PutAsJsonAsync(path,attach with { Name = "Changed" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await client.PutAsJsonAsync(
            path.Replace(ApiFactory.Store.ToString(),Guid.NewGuid().ToString()),attach)).StatusCode);
        (await client.PutAsJsonAsync(path,attach)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict,(await client.PutAsJsonAsync(path,attach)).StatusCode);
        var replacement = new byte[256 * 256 * 3];
        replacement[0] = 255;
        Assert.Equal(HttpStatusCode.Conflict,(await client.PutAsJsonAsync(path,
            attach with { ExpectedRevision = 2, Capture = replacement })).StatusCode);
        var after = (await client.GetFromJsonAsync<DraftView>(path))!;
        Assert.Equal(2,after.Revision);
        Assert.Equal(before.Name,after.Name);
        Assert.True(after.Confirmed);
        Assert.Equal(before.Facts,after.Facts);
        Assert.Equal(attach.Capture,after.Capture);
        var item = Assert.Single((await client.GetFromJsonAsync<DraftSummary[]>(list))!);
        Assert.True(item.HasPreview && item.Ready);
        Assert.Equal(0,item.UnconfirmedCount);
    }

    [Fact]
    public async Task SaveIsExplicitScopedVersionedAndProtectsConfirmedFacts()
    {
        await using var factory = new ApiFactory { SeedStore = true };
        using var client = factory.CreateClient();
        var list = $"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/drafts";
        var path = $"{list}/{Guid.NewGuid()}";
        var capture = new byte[256 * 256 * 3];
        capture[(128 * 256 + 128) * 3] = 255;
        var create = new SaveDraft(0, "  Red mug  ", true, false, capture);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PutAsJsonAsync(path, create)).StatusCode);
        client.DefaultRequestHeaders.Add("X-Test-Identity", "member");
        Assert.Empty((await client.GetFromJsonAsync<DraftSummary[]>(list))!);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path)).StatusCode);
        foreach (var bad in new[] { create with { Capture = [1] }, create with { Name = " " },
            create with { Name = new string('a', 121) }, create with { ExpectedRevision = null } })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(path, bad)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(path, new { expectedRevision = 0, name = "test", publish = true })).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<DraftSummary[]>(list))!);
        var saved = await client.PutAsJsonAsync(path, create);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.True(saved.Headers.CacheControl?.NoStore);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync(path, create)).StatusCode);
        var edit = new SaveDraft(1, "Cup", false, false, null);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync(path, edit)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync(path, edit with { Capture = capture })).StatusCode);
        var row = (await client.GetFromJsonAsync<DraftView>(path))!;
        Assert.Equal("Red mug", row.Name);
        Assert.True(row.Confirmed);
        Assert.Equal(capture, row.Capture);
        Assert.Equal(new ProductFact("#FF0000", Provenance.AiSuggested, "mock-center-pixel-v1"), row.Suggestion);
        Assert.Equal(1, Assert.Single((await client.GetFromJsonAsync<DraftSummary[]>(list))!).Revision);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync(path, edit with { Name = row.Name })).StatusCode);
        Assert.True((await client.GetFromJsonAsync<DraftView>(path))!.Confirmed);
        var replace = edit with { ReplaceConfirmedName = true };
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync(path, replace)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync(path, replace with { ExpectedRevision = 2 })).StatusCode);
        var changed = (await client.GetFromJsonAsync<DraftView>(path))!;
        Assert.False(changed.Confirmed);
        Assert.Equal("Cup", changed.Name);
        Assert.Equal(row.Suggestion, changed.Suggestion);
        Assert.Equal(capture, changed.Capture);

        async Task Denied(string url)
        {
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(url)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync(url, create)).StatusCode);
        }
        await Denied(path.Replace(ApiFactory.Tenant.ToString(), Guid.NewGuid().ToString()));
        await Denied(path.Replace(ApiFactory.Store.ToString(), Guid.NewGuid().ToString()));
        client.DefaultRequestHeaders.Remove("X-Test-Identity");
        client.DefaultRequestHeaders.Add("X-Test-Identity", "stranger");
        await Denied(path);
        client.DefaultRequestHeaders.Remove("X-Test-Identity");
        client.DefaultRequestHeaders.Add("X-Test-Identity", "member");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        (await db.StoreMembers.SingleAsync()).CanEditProducts = false;
        await db.SaveChangesAsync();
        await Denied(path);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(list)).StatusCode);
        Assert.Equal(StorePublicationStatus.Unpublished, (await db.Stores.SingleAsync()).PublicationStatus);
    }
}
