using System.Text.Json.Serialization;

namespace Merchora.Application;

public sealed record StockPin(Guid ShopId,int LinkRevision,int AvailabilityRevision);
public sealed record InventoryItem(int Revision,int Quantity,long CountedAt,int VariantRevision,StockPin? Pin)
{
    public Promotion? Campaign {get;init;}
    public PurchaseLot[] Purchases {get;init;}=[];
    public int? ReorderAt {get;init;}
    public InventoryMovement[] Movements {get;init;}=[];
    public int Damaged=>Movements.Sum(m=>m.DamageDelta);
    // Keep the verified count pin separate from physical shipment revisions.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int? CountRevision {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public int Dispatched {get;init;}
}
public sealed record VariantInfo(Guid Id,int Revision,string Size,string Color,string Sku,bool Archived,
    InventoryItem? Stock,int VerifiedQuantity,VariantPrice? Price,bool PriceCurrent,ChannelPrice[] Quotes)
{
    public ReturnLot[] Returns {get;init;}=[];
    public int Allocated {get;init;}
    public int Available=>Math.Max(0,VerifiedQuantity-Allocated);
    public int Shortage=>Math.Max(0,Allocated-VerifiedQuantity);
}
public sealed record MerchandisingView(string Name,int DraftRevision,VariantInfo[] Variants,
    StockPin? Verification,long? ExpiresAt,CostPin? Cost,ConversionView Conversion,ListingPanel? Listings)
{
    public bool CanApproveStock {get;init;}
    public ShopInfo? Supplier {get;init;}
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CountStock(Guid Id,int DraftRevision,int VariantRevision,[property: JsonRequired]int ExpectedRevision,
    [property: JsonRequired]int Quantity,bool Counted,StockPin? Pin)
{
    public bool Valid() => Id!=Guid.Empty && DraftRevision>0 && VariantRevision>0 && Counted &&
        ExpectedRevision is >=0 and <int.MaxValue && Quantity is >=0 and <=1000000 && (Quantity==0 || Pin!=null);
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SaveVariant(Guid Id,int DraftRevision,[property: JsonRequired]int ExpectedRevision,
    string Size,string Color,string Sku,[property: JsonRequired]bool Archived)
{
    public bool Valid() => Id != Guid.Empty && DraftRevision > 0 && ExpectedRevision is >= 0 and < int.MaxValue &&
        (ExpectedRevision != 0 || !Archived) && SourceText.Valid(Size,48) && SourceText.Valid(Color,48) &&
        Sku is { Length: > 0 } && FactEdit.ValidSku(Sku);
}

public interface IMerchandising
{
    Task<MerchandisingView?> Workspace(IdentityKey actor,Guid tenant,Guid store,Guid draft,CancellationToken ct);
    Task<SourceResult> ReviewListing(IdentityKey actor,Guid tenant,Guid store,Guid draft,ListingCommand input,CancellationToken ct);
    Task<SourceResult> ConvertDraft(IdentityKey actor,Guid tenant,Guid store,Guid draft,ConvertProduct input,CancellationToken ct);
    Task<SourceResult> RecordQuote(IdentityKey actor,Guid tenant,Guid store,Guid draft,SaveQuote input,CancellationToken ct);
    Task<SourceResult> RecordPrice(IdentityKey actor,Guid tenant,Guid store,Guid draft,SavePrice input,CancellationToken ct);
    Task<SourceResult> Promote(IdentityKey actor,Guid tenant,Guid store,Guid draft,PromotionCommand input,CancellationToken ct);
    Task<SourceResult> Supply(IdentityKey actor,Guid tenant,Guid store,Guid draft,SupplyCommand input,CancellationToken ct);
    Task<SourceResult> InspectReturn(IdentityKey actor,Guid tenant,Guid store,Guid draft,ReturnAction input,CancellationToken ct);
    Task<SourceResult> RecordStock(IdentityKey actor,Guid tenant,Guid store,Guid draft,CountStock input,CancellationToken ct);
    Task<SourceResult> ChangeVariant(IdentityKey actor,Guid tenant,Guid store,Guid draft,SaveVariant input,CancellationToken ct);
}
