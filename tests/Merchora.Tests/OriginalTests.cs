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

    private static byte[] Image(SKEncodedImageFormat format, int width = 3)
    {
        using var bitmap = new SKBitmap(width, 2);
        bitmap.Erase(SKColors.Red);
        using var data = bitmap.Encode(format, 90);
        return data.ToArray();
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
        storage.Data[entry.Key][0] ^= 1;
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
