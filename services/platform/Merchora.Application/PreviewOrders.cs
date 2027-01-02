using System.Text.Json.Serialization;

namespace Merchora.Application;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RequestedLine(Guid Product,Guid Draft,Guid Variant,int Revision,int Listing,int Quantity,string Price,string Currency)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public Promotion? Discount {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? RegularPrice {get;init;}

    public RequestedLine Discounted(Promotion campaign)
    {
        var regular=decimal.Parse(Price,System.Globalization.CultureInfo.InvariantCulture);
        var amount=campaign.UnitPrice(regular);
        return amount<=0 || amount>=regular ? this : this with {Discount=campaign,RegularPrice=Price,
            Price=amount.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture)};
    }

    public bool Valid()=>Product!=Guid.Empty && Draft!=Guid.Empty && Variant!=Guid.Empty && Revision>0 && Listing>0 &&
        Quantity is >=1 and <=99 && Price is {Length:>0 and <=24} && Currency is {Length:3};
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PreviewRequest(Guid Id,string Address,RequestedLine[] Lines,bool Confirmed)
{
    public bool Valid()=>Id!=Guid.Empty && Confirmed && Address is "Demo home" or "Demo office" &&
        Lines is {Length:>=1 and <=10} && Lines.All(l=>l!=null && l.Valid()) &&
        Lines.Select(l=>l.Variant).Distinct().Count()==Lines.Length && Lines.Select(l=>l.Currency).Distinct().Count()==1;
}
public sealed record PreviewLine(RequestedLine Input,string Title,string Size,string Color);
public sealed record OrderEvent(string Status,DateTimeOffset At);
public sealed record PreviewReceipt(Guid Id,int Revision,string Address,string Mode,string Status,PreviewLine[] Lines,
    decimal Total,string Currency,OrderEvent[] History,string Tracking="",decimal? Quote=null,bool Mine=false,
    [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? HoldUntil=null)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool ReservedCheckout {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SellerPayment? Payment {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool SplitPayment {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? ReturnState {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int? ReturnRevision {get;init;}
}
public sealed record OrderDesk(bool CanConfirm,PreviewReceipt[] Orders);
public interface IPreviewOrders
{
    Task<SourceResult> Decide(IdentityKey actor,Guid tenant,Guid store,OrderDecision decision,CancellationToken ct);
    Task<OrderDesk?> Desk(IdentityKey actor,Guid tenant,Guid store,CancellationToken ct);
    Task<SourceResult> Request(IdentityKey actor,Guid tenant,Guid store,PreviewRequest request,CancellationToken ct);
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record OrderDecision(Guid Id,int Revision,string Action,bool Confirmed,string Amount="",string Tracking="")
{
    public bool Valid()=>Id!=Guid.Empty && Revision>0 && Confirmed &&
        (Action=="ship"?Tracking is {Length:>=6 and <=32} && Tracking.StartsWith("TEST-",StringComparison.Ordinal) &&
            Tracking.All(c=>char.IsAsciiLetterOrDigit(c)||c=='-'):Tracking=="") &&
        (Action=="quote" ? Amount is {Length:>0 and <=18} : Amount=="" && Action is "reserve" or "accept" or "cancel" or "decline" or "pay" or "refund" or "pack" or "ship" or "deliver" or "transit" or "return" or "approve-return" or "decline-return" or "receive-return");
}
