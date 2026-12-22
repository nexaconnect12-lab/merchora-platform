using System.Net;
using System.Net.Http.Json;
using Merchora.Application;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Merchora.Tests;

public sealed class StructuredFactTests
{
    [Fact]
    public void BlockedEditsPreserveAllFactsAndApproval()
    {
        var draft = new ProductDraft(Guid.NewGuid(),Guid.NewGuid());
        draft.SetFact("name",new("Mug",Provenance.UserConfirmed));
        draft.SetFact("brand",new("Example",Provenance.UserConfirmed));
        draft.Approve();
        var save = new SaveDraft(1,"Mug",false,false,null,[new("category","Home"),new("brand","")]);
        Assert.Null(save.Apply(draft));
        Assert.Null((save with { Name="Cup", Changes=[new("category","Home")] }).Apply(draft));
        Assert.False(draft.Facts.ContainsKey("category"));
        Assert.Equal(DraftStatus.Approved,draft.Status);
        Assert.Throws<InvalidOperationException>(()=>draft.ClearDetail("brand"));
        draft.ClearDetail("brand",true);
        Assert.Equal(DraftStatus.Draft,draft.Status);
    }

    [Fact]
    public async Task ChangesAreScopedExplicitAtomicAndRevisionBound()
    {
        await using var factory = new ApiFactory { SeedStore = true };
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Identity","member");
        var root = $"/api/tenants/{ApiFactory.Tenant}/stores/{ApiFactory.Store}/studio/drafts";
        var path = $"{root}/{Guid.NewGuid()}";
        var create = new SaveDraft(0,"Mug",true,false,null,[
            new("brand","  Example  ",true),new("category","Kitchen"),
            new("model","M-01"),new("description","Line one\r\nLine two",true)]);
        async Task<DraftView> Read() => (await client.GetFromJsonAsync<DraftView>(path))!;
        async Task Put(SaveDraft input,HttpStatusCode expected)
        {
            using var result = await client.PutAsJsonAsync(path,input);
            Assert.Equal(expected,result.StatusCode);
        }
        foreach (var invalid in new FactEdit[][] {
            [new("brand","",true)], [new("name","wrong")],
            [new("model","x"),new("model","y")], [new("description",new string('x',2001))],
            [new("category",new string('x',121))], [new("brand","bad\nvalue")],
            [new("description","bad\0text")], [null!] })
            await Put(create with { Changes = invalid },HttpStatusCode.BadRequest);
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PutAsJsonAsync(path,new {
            expectedRevision=0,name="Mug",changes=new[]{new {field="brand",value="X",source="ReferenceVerified"}} })).StatusCode);
        await Put(create,HttpStatusCode.OK);
        var first = await Read();
        Assert.Equal(new SavedFact("Mug","UserConfirmed"),first.Facts["name"]);
        Assert.Equal(new SavedFact("Example","UserConfirmed"),first.Facts["brand"]);
        Assert.Equal(new SavedFact("Kitchen","UserEntered"),first.Facts["category"]);
        Assert.Equal(new SavedFact("M-01","UserEntered"),first.Facts["model"]);
        Assert.Equal(new SavedFact("Line one\nLine two","UserConfirmed"),first.Facts["description"]);
        var update = new SaveDraft(1,"Mug",false,false,null);
        await Put(update with { Changes = [new("model","M-02"),new("brand","Other")] },HttpStatusCode.Conflict);
        await Put(update with { Changes = [new("description","")] },HttpStatusCode.Conflict);
        Assert.Equal(1,(await Read()).Revision);
        await Put(update,HttpStatusCode.OK);
        var preserved = await Read();
        Assert.Equal(first.Facts.OrderBy(x=>x.Key),preserved.Facts.OrderBy(x=>x.Key));
        var edit = update with { Changes = [new("brand","Other",false,true),new("category","Kitchen",true),
            new("description","",false,true),new("model","")] };
        await Put(edit,HttpStatusCode.Conflict);
        await Put(edit with { ExpectedRevision = 2 },HttpStatusCode.OK);
        var changed = await Read();
        Assert.Equal(3,changed.Revision);
        Assert.Equal(3,changed.Facts.Count);
        Assert.Equal(new SavedFact("Other","UserEntered"),changed.Facts["brand"]);
        Assert.Equal(new SavedFact("Kitchen","UserConfirmed"),changed.Facts["category"]);
        Assert.True(changed.Confirmed);
        await Put(update with { ExpectedRevision=3, Changes=[new("brand","Other",true),new("model","M-03",true)] },HttpStatusCode.OK);
        var final = await Read();
        Assert.Equal("UserConfirmed",final.Facts["brand"].Source);
        Assert.Equal("UserConfirmed",final.Facts["model"].Source);
        Assert.DoesNotContain("Kitchen",await client.GetStringAsync(root));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var sibling = await StoreTestData.Seed(db,new("test-issuer","member"));
        var other = path.Replace(ApiFactory.Store.ToString(),sibling.StoreId.ToString());
        Assert.True((await client.PutAsJsonAsync(other, create with {Changes=null})).IsSuccessStatusCode);
        Assert.Single((await client.GetFromJsonAsync<DraftView>(other))!.Facts);
        (await db.StoreMembers.SingleAsync(x=>x.StoreId==ApiFactory.Store)).CanEditProducts = false;
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(path)).StatusCode);
        await Put(edit with {ExpectedRevision=4},HttpStatusCode.NotFound);
        Assert.Equal(3,await db.Set<StudioFact>().CountAsync());
    }
}
