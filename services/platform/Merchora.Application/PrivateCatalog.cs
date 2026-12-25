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
    Task<CatalogPage?> SearchCatalog(IdentityKey actor,Guid tenant,Guid store,CatalogQuery input,CancellationToken ct);
    Task<SourceResult> BatchCatalog(IdentityKey actor,Guid tenant,Guid store,CatalogBatch input,CancellationToken ct);
}
