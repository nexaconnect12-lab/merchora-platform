using System.Net;
using System.Net.Http.Json;
using Merchora.Application;
using Merchora.Domain;
using Xunit;

namespace Merchora.Tests.Live;

internal static class PreviewAcceptance
{
    internal static async Task Prepare(LiveStack stack,StoreMember store,string token,string other)
    {
        var root=$"{stack.Bases[1]}/api/tenants/{store.TenantId}/stores/{store.StoreId}/studio/drafts";
        var draft=root+"/"+Guid.NewGuid();
        var workspace=draft+"/merchandising";
        var route=root+"/catalog/rehearsals";
        async Task<HttpResponseMessage> Call(string url,object? input=null,string? bearer=null)
        {
            using var message=new HttpRequestMessage(input==null?HttpMethod.Get:url==draft?HttpMethod.Put:HttpMethod.Post,url);
            message.Headers.Authorization=new("Bearer",bearer??token);
            if(input!=null) message.Content=JsonContent.Create(input,input.GetType());
            return await stack.Http.SendAsync(message);
        }
        async Task Write(string url,object input)
        {
            using var response=await Call(url,input);
            Assert.True(response.IsSuccessStatusCode,$"Fixture {input.GetType().Name} failed ({(int)response.StatusCode})");
        }
        await Write(draft,new SaveDraft(0,"Test canvas bag",true,false,new byte[256*256*3],
            [new("sellerSku","BAG",true),new("category","Bag",true),new("brand","Demo",true),
            new("model","M1",true),new("description","Cotton",true)]));
        var id=Guid.NewGuid();
        await Write(workspace+"/variant",new SaveVariant(id,1,0,"M","Navy","NV-M",false));
        var shop=Guid.NewGuid();
        await Write(draft+"/sourcing/shops",new SaveShop(shop,0,"Private outlet","","TH","THB"));
        await Write(draft+"/sourcing",new SaveSource(shop,1,1,0,"SUPPLIER-PRIVATE",""));
        await Write(draft+"/sourcing/availability",new SaveAvailability(shop,1,1,1,0,"ready-stock","purchased","available",true,true));
        await Write(draft+"/sourcing/purchase",new SavePurchase(shop,1,1,1,0,"THB","90","60","60"));
        async Task<MerchandisingView> View()
        {
            using var response=await Call(workspace);
            return (await response.Content.ReadFromJsonAsync<MerchandisingView>())!;
        }
        await Write(workspace+"/price",new SavePrice(id,1,1,0,(await View()).Cost!,new("5","2","1","1","1","10","margin","20","")));
        await Write(draft+"/versions",new CreatePhotoVersion(Guid.NewGuid(),1,0,"preview",new PhotoEdit(0,0,256,256,0,256,"png")));
        await Write(draft+"/photo-approvals",new ApprovePhoto(Guid.NewGuid(),1,1,1,true));
        await Write(workspace+"/convert",new ConvertProduct(1,1,1,0,true));
        await Write(workspace+"/quote",new SaveQuote(id,1,1,0,"store","THB","1",""));
        await Write(workspace+"/stock",new CountStock(id,1,1,0,3,true,(await View()).Verification));
        foreach(var action in new[]{"save","submit","approve"})
        {
            var c=(await View()).Listings!.Channels.Single(l=>l.Channel=="store");
            await Write(workspace+"/listing",new ListingCommand(1,1,"store",c.Revision,c.Binding,action,"Test canvas bag","Cotton",true));
        }
        async Task<ShopItem> Read()
        {
            using var response=await Call(root+"/catalog/preview",new ShopQuery(1,"canvas"));
            return Assert.Single((await response.Content.ReadFromJsonAsync<ShopWindow>())!.Items);
        }
        var item=await Read();
        var option=Assert.Single(item.Options);
        var first=new PreviewRequest(Guid.NewGuid(),"Demo home",[new(item.Id,item.DraftId,id,1,3,2,option.Price,option.Currency)],true);
        var second=first with {Id=Guid.NewGuid()};
        await Write(route,first);
        await Write(route,second);
        using var denied=await Call(route,null,other);
        Assert.Equal(HttpStatusCode.NotFound,denied.StatusCode);
        var decisions=await Task.WhenAll(new[]{first,second}.Select(async r=>{
            using var response=await Call(route+"/decision",new OrderDecision(r.Id,1,"reserve",true));
            return (r.Id,response.StatusCode);
        }));
        var winner=Assert.Single(decisions,r=>r.StatusCode==HttpStatusCode.OK);
        Assert.Single(decisions,r=>r.StatusCode==HttpStatusCode.Conflict);
        Assert.Equal(1,(await Read()).Options[0].Available);
        foreach(var result in decisions)
            await Write(route+"/decision",new OrderDecision(result.Id,result.Id==winner.Id?2:1,"cancel",true));
        Assert.Equal(3,(await Read()).Options[0].Available);
    }
}
