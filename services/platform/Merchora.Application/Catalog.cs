using System.Text.Json.Serialization;

namespace Merchora.Application;

public sealed record CatalogVariant(Guid Id,int Revision,string Sku,string Size,string Color);
public sealed record ProductSnapshot(int DraftRevision,long VariantRevision,int ApprovedPhoto,
    Dictionary<string,string> Attributes,CatalogVariant[] Variants);
public sealed record ProductInfo(Guid Id,string Name,int Revision,ProductSnapshot Snapshot,bool Archived);
public sealed record ConversionView(bool Ready,long VariantRevision,int ApprovedPhoto,ProductInfo? Product)
{
    public bool Matches(int revision) => Product is {} p && p.Snapshot.DraftRevision==revision &&
        p.Snapshot.VariantRevision==VariantRevision && p.Snapshot.ApprovedPhoto==ApprovedPhoto;
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ConvertProduct(int DraftRevision,long VariantRevision,[property: JsonRequired]int ApprovedPhoto,
    [property: JsonRequired]int ExpectedRevision,bool Confirmed)
{
    public bool Valid() => DraftRevision>0 && VariantRevision>0 && ApprovedPhoto is >=0 and <=50 &&
        ExpectedRevision is >=0 and <int.MaxValue && Confirmed;
}
