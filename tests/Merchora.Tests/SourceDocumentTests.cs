using System.Net;
using System.Net.Http.Json;
using System.Text;
using Merchora.Application;
using Merchora.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using Xunit;

namespace Merchora.Tests;

[Collection("Private originals")]
public sealed class SourceDocumentTests
{
    private sealed class Objects : IPrivateObjects
    {
        public bool Enabled => true;
        public readonly Dictionary<Guid,byte[]> Data = [];
        public bool LoseReply;
        public int Reads;
        public Task<bool> CreateOnly(Guid key, byte[] bytes, CancellationToken ct)
        {
            var created = Data.TryAdd(key,bytes);
            if (LoseReply) throw new IOException();
            return Task.FromResult(created);
        }
        public Task<byte[]?> Get(Guid key, int expectedLength, CancellationToken ct)
        {
            Reads++;
            return Task.FromResult(Data.GetValueOrDefault(key));
        }
    }

    private static byte[] Pdf(string extra="")
    {
        var body = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        void Add(string obj)
        {
            offsets.Add(body.Length);
            body.Append($"{offsets.Count} 0 obj\n<< {obj} >>\nendobj\n");
        }
        Add("/Type /Catalog /Pages 2 0 R "+extra);
        Add("/Type /Pages /Kids [3 0 R] /Count 1");
        Add("/Type /Page /Parent 2 0 R /MediaBox [0 0 100 100]");
        var offset=body.Length;
        body.Append("xref\n0 4\n0000000000 65535 f \n");
        foreach(var position in offsets) body.Append($"{position:D10} 00000 n \n");
        body.Append($"trailer\n<< /Root 1 0 R /Size 4 >>\nstartxref\n{offset}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(body.ToString());
    }

    [Fact]
    public async Task ScopedEvidenceRequiresExactRetryCurrentLinkAndLiveEditor()
    {
        var storage = new Objects();
        await using var factory = new ApiFactory { SeedStore=true };
        await using var host = factory.WithWebHostBuilder(b=>b.ConfigureTestServices(s=>
            s.AddKeyedSingleton<IPrivateObjects>("evidence",storage)));
        using var client = host.CreateClient();
        var draft=$"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/drafts/{Guid.NewGuid()}";
        var source=draft+"/sourcing";
        var list=source+"/documents";
        var id=Guid.NewGuid();
        var path=list+"/"+id;
        var shop=new SaveShop(Guid.NewGuid(),0,"Outlet","","TH","THB");
        var link=new SaveSource(shop.Id,1,1,0,"","Notes");
        var scope=new DocumentScope(shop.Id,1,1,1);
        using var bitmap=new SKBitmap(5,5);
        bitmap.Erase(SKColors.Green);
        using var png=bitmap.Encode(SKEncodedImageFormat.Png,100);
        var bytes=png.ToArray();
        async Task<HttpStatusCode> Put(string url, byte[] data, string kind="receipt", string type="image/png")
        {
            using var file=new ByteArrayContent(data);
            file.Headers.ContentType=new(type);
            file.Headers.Add("X-Shop-Id",scope.ShopId.ToString());
            file.Headers.Add("X-Shop-Revision",scope.ShopRevision.ToString());
            file.Headers.Add("X-Draft-Revision",scope.DraftRevision.ToString());
            file.Headers.Add("X-Source-Revision",scope.SourceRevision.ToString());
            file.Headers.Add("X-Document-Kind",kind);
            return (await client.PutAsync(url,file)).StatusCode;
        }
        async Task<HttpStatusCode> Post(string url,object body) => (await client.PostAsJsonAsync(url,body)).StatusCode;
        async Task<DocumentInfo> Only() => Assert.Single((await client.GetFromJsonAsync<DocumentsView>(list))!.Items);
        Assert.Equal(HttpStatusCode.Unauthorized,await Put(path,bytes));
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync(path)).StatusCode);
        client.DefaultRequestHeaders.Add("X-Test-Identity","member");
        (await client.PutAsJsonAsync(draft,new SaveDraft(0,"Bag",true,false,new byte[256*256*3]))).EnsureSuccessStatusCode();
        var before=await client.GetStringAsync(draft);
        Assert.Equal(HttpStatusCode.OK,await Post(source+"/shops",shop));
        Assert.Equal(HttpStatusCode.Conflict,await Put(path,bytes));
        Assert.Equal(HttpStatusCode.OK,await Post(source,link));
        var sourceBefore=await client.GetStringAsync(source);
        Assert.Equal(HttpStatusCode.BadRequest,await Put(path,bytes[..^1]));
        Assert.Equal(HttpStatusCode.BadRequest,await Put(path,bytes,"verified"));
        Assert.Equal(HttpStatusCode.UnsupportedMediaType,await Put(path,bytes,"receipt","text/html"));
        Assert.Equal(HttpStatusCode.BadRequest,await Put(path,bytes,"receipt","application/pdf"));
        Assert.Equal(HttpStatusCode.BadRequest,await Put(path,Pdf("/OpenAction 1 0 R"),"supporting","application/pdf"));
        Assert.Equal(HttpStatusCode.BadRequest,await Put(path,Pdf()[..^8],"supporting","application/pdf"));
        var invalidOffset=Encoding.ASCII.GetBytes(Encoding.ASCII.GetString(Pdf()).Replace("startxref\n","startxref\n9"));
        Assert.Equal(HttpStatusCode.BadRequest,await Put(path,invalidOffset,"supporting","application/pdf"));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge,await Put(path,new byte[OriginalLimits.Bytes+1]));
        Assert.Empty(storage.Data);

        storage.LoseReply=true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable,await Put(path,bytes));
        var key=Assert.Single(storage.Data).Key;
        storage.LoseReply=false;
        Assert.False((await Only()).Delivered);
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,await Put(path,bytes,"authenticity"));
        Assert.Equal(HttpStatusCode.Conflict,await Put(path,Pdf(),"receipt","application/pdf"));
        Assert.Equal(HttpStatusCode.NoContent,await Put(path,bytes));
        Assert.Equal(HttpStatusCode.NoContent,await Put(path,bytes));
        Assert.Equal(HttpStatusCode.Conflict,await Put(list+"/"+Guid.NewGuid(),bytes));
        Assert.Single(storage.Data);
        var item=await Only();
        Assert.True(item.Delivered);
        Assert.DoesNotContain(key.ToString(),await client.GetStringAsync(list));
        var response=await client.GetAsync(path);
        Assert.Equal(bytes,await response.Content.ReadAsByteArrayAsync());
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal("attachment",response.Content.Headers.ContentDisposition!.DispositionType);
        storage.Data[key][0]^=1;
        Assert.Equal(HttpStatusCode.ServiceUnavailable,(await client.GetAsync(path)).StatusCode);
        storage.Data[key][0]^=1;

        var archive=new SetArchive(scope,id,item.Revision,true);
        Assert.Equal(HttpStatusCode.OK,await Post(list+"/archive",archive));
        Assert.Equal(HttpStatusCode.Conflict,await Post(list+"/archive",archive));
        Assert.Equal(HttpStatusCode.Conflict,await Put(path,bytes));
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,await Post(list+"/archive",archive with { Archived=false,Revision=item.Revision+1 }));
        Assert.Equal(bytes,await client.GetByteArrayAsync(path));
        var pdf=list+"/"+Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NoContent,await Put(pdf,Pdf(),"supporting","application/pdf"));
        Assert.Equal(Pdf(),await client.GetByteArrayAsync(pdf));
        Assert.Equal(HttpStatusCode.NoContent,await Put(list+"/"+Guid.NewGuid(),Pdf("/Version /1.4"),"authenticity","application/pdf"));
        Assert.Equal(before,await client.GetStringAsync(draft));
        Assert.Equal(sourceBefore,await client.GetStringAsync(source));
        var reads=storage.Reads;
        var second=Guid.NewGuid();
        Assert.Equal(HttpStatusCode.OK,await Post(source+"/shops",shop with { Id=second,Branch="B" }));
        Assert.Equal(HttpStatusCode.OK,await Post(source,link with { ShopId=second,ExpectedRevision=1 }));
        Assert.Empty((await client.GetFromJsonAsync<DocumentsView>(list))!.Items);
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,await Put(path,bytes));
        scope=new(second,1,2,1);
        Assert.Equal(HttpStatusCode.Conflict,await Put(path,bytes));
        Assert.Equal(HttpStatusCode.OK,await Post(source,link with { ExpectedRevision=2 }));
        foreach(var foreign in new[]{ApiFactory.Tenant,ApiFactory.Store})
        {
            var denied=path.Replace(foreign.ToString(),Guid.NewGuid().ToString());
            Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(denied)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,await Put(denied,bytes));
        }
        using var services=host.Services.CreateScope();
        var db=services.ServiceProvider.GetRequiredService<PlatformDbContext>();
        (await db.StoreMembers.SingleAsync()).CanEditProducts=false;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(list)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,await Post(list+"/archive",archive));
        Assert.Equal(HttpStatusCode.NotFound,await Put(path,bytes));
        Assert.Equal(reads,storage.Reads);
    }
}
