using System.Text.Json.Serialization;

namespace Merchora.Application;

public sealed record Promotion(Guid Id,int ListingRevision,int Percent,string Coupon,DateTimeOffset Starts,DateTimeOffset Ends)
{
    public bool Active(int listing,DateTimeOffset now)=>listing==ListingRevision && Starts<=now && now<Ends;
    public decimal UnitPrice(decimal regular)=>decimal.Round(regular*(100-Percent)/100,2,MidpointRounding.AwayFromZero);
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PromotionCommand(Guid Id,int DraftRevision,int VariantRevision,int ExpectedRevision,
    int ListingRevision,int Percent,string Coupon,int Hours,bool Stop,bool Confirmed)
{
    public bool Valid()=>Confirmed && Id!=Guid.Empty && DraftRevision>0 && VariantRevision>0 && ExpectedRevision>0 &&
        (Stop ? Percent==0 && Hours==0 && Coupon=="" :
         ListingRevision>0 && Percent is >=1 and <=90 && Hours is >=1 and <=720 &&
         (Coupon=="" || Coupon is {Length:>=3 and <=20} && Coupon.All(c=>char.IsAsciiLetterUpper(c)||char.IsAsciiDigit(c))));
}
