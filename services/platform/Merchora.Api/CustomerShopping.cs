using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Merchora.Application;
using Merchora.Infrastructure;

namespace Merchora.Api;

internal static class CustomerShopping
{
    public static void Map(WebApplication app,bool enabled)
    {
        var section=app.Configuration.GetSection("CustomerShopping");
        if(section["Mode"]==null)return;
        var subjects=section.GetSection("Subjects").Get<string[]>()??[];
        if(!enabled||section["Mode"]!="Isolated"||
            !(app.Environment.IsDevelopment()||app.Environment.IsStaging())||
            !Guid.TryParse(section["Tenant"],out var tenant)||tenant==Guid.Empty||
            !Guid.TryParse(section["Store"],out var store)||store==Guid.Empty||
            string.IsNullOrWhiteSpace(section["SellerIssuer"])||string.IsNullOrWhiteSpace(section["SellerSubject"])||
            section["SellerIssuer"]==app.Configuration["CustomerIdentity:Issuer"]||
            subjects.Length is <1 or >100||subjects.Any(string.IsNullOrWhiteSpace))
            throw new InvalidOperationException("Invalid isolated customer shopping configuration.");
        var binding=new CustomerStore(tenant,store,new(section["SellerIssuer"]!,section["SellerSubject"]!));
        var group=app.MapGroup("/api/customer").RequireAuthorization("Customer").RequireRateLimiting("api");
        group.AddEndpointFilter(async (context,next)=>{
            var http=context.HttpContext;
            if(!IdentityClaims.TryRead(http.User,out var id)||!subjects.Contains(id.Subject,StringComparer.Ordinal))
                return Results.StatusCode(403);
            http.Items[typeof(CustomerStore)]=id;
            return await next(context);
        });
        group.MapGet("/catalog",async (HttpContext http,IPreviewOrders orders,CancellationToken ct)=>{
            var result=await Browse((Studio)orders,binding,Buyer(http),ct);
            return result==null?Results.StatusCode(403):Results.Ok(result);
        });
    }

    static IdentityKey Buyer(HttpContext http)=>(IdentityKey)http.Items[typeof(CustomerStore)]!;
    static long Cents(string price)=>checked((long)(decimal.Parse(price,CultureInfo.InvariantCulture)*100));
    static string Pin(CustomerStore store,IdentityKey buyer,RequestedLine line)=>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new {
            domain="customer-catalog-v1",store.Tenant,store.Store,buyer,line=line with {Quantity=1}
        })));

    sealed record Option(string Id,string Label,long Cents,int? Stock);
    sealed record Product(string Store,string Title,string Category,string Description,byte[] Image,Option[] Options,string Currency);
    sealed record Catalog(string Name,bool More,List<Product> Products);

    static async Task<Catalog?> Browse(Studio studio,CustomerStore store,IdentityKey buyer,CancellationToken ct)
    {
        var shop=await studio.PreviewShop(store.Sponsor,store.Tenant,store.Store,new(1),ct);
        if(shop==null)return null;
        var products=new List<Product>();
        foreach(var item in shop.Items)
        {
            if(item.Options.Any(v=>v.Currency!="THB"))continue;
            var image=await studio.VersionThumbnail(store.Sponsor,store.Tenant,store.Store,item.DraftId,item.Photo,ct);
            if(image==null)continue;
            var options=item.Options.Select(v=>{
                var line=new RequestedLine(item.Id,item.DraftId,v.Id,item.Revision,item.ListingRevision,1,v.Price,v.Currency);
                return new Option(Pin(store,buyer,line),v.Size+" · "+v.Color,Cents(v.Price),v.Available);
            }).ToArray();
            products.Add(new(shop.Slug,item.Title,item.Category,item.Description,image.Bytes,options,"THB"));
        }
        return new(shop.Name,shop.More,products);
    }
}
