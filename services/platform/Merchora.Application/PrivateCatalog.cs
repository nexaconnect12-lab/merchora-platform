using System.Text.Json.Serialization;

namespace Merchora.Application;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CatalogQuery(int Page,string Search,string Status,string Photo,string Order)
{
    public bool Valid() => Page is >=1 and <=1000000 && SourceText.Valid(Search,120) &&
        Status is "all" or "active" or "archived" && Photo is "all" or "with" or "without" &&
        Order is "asc" or "desc";
}
public sealed record CatalogCard(Guid Id,Guid DraftId,string Name,int Revision,bool Archived,int Photo,string[] Skus);
public sealed record CatalogPage(CatalogCard[] Items,int Total,int Page,int PageSize);
public sealed record CatalogRef(Guid Id,int Revision);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CatalogBatch(CatalogRef[] Items,[property:JsonRequired]bool Archived,bool Confirmed)
{
    public bool Valid() => Confirmed && Items is {Length:>=1 and <=50} &&
        Items.All(r=>r!=null && r.Id!=Guid.Empty && r.Revision>0) && Items.Select(r=>r.Id).Distinct().Count()==Items.Length;
}
public interface IPrivateCatalog
{
    Task<ShopWindow?> PreviewShop(IdentityKey actor,Guid tenant,Guid store,ShopQuery query,CancellationToken ct);
    Task<CatalogPage?> SearchCatalog(IdentityKey actor,Guid tenant,Guid store,CatalogQuery input,CancellationToken ct);
    Task<SourceResult> BatchCatalog(IdentityKey actor,Guid tenant,Guid store,CatalogBatch input,CancellationToken ct);
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ShopQuery(int Page,string Search="",string Category="",string Mode="",string Sort="asc",Guid? Product=null)
{
    public bool Valid()=>Page is >=1 and <=1000000 && SourceText.Valid(Search,120) && SourceText.Valid(Category,120)
        && Mode is "" or "ready-stock" or "pre-order" or "personal-shopper" && Sort is "asc" or "desc"
        && Product!=Guid.Empty;
}
public sealed record ShopOption(Guid Id,string Size,string Color,string Price,string Currency,int? Available)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public Promotion? Campaign {get;init;}
}
public sealed record ShopItem(Guid Id,Guid DraftId,int Revision,int ListingRevision,string Title,string Description,
    string Brand,string Category,string Model,string Mode,int Photo,ShopOption[] Options);
public sealed record ShopWindow(string Name,string Slug,ShopItem[] Items,bool More);
