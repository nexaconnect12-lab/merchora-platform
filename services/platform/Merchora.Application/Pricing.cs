using System.Globalization;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Merchora.Application;

public sealed record CostPin(Guid ShopId,int ShopRevision,int LinkRevision,int PurchaseRevision,string Currency,string Cost);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PriceInputs(string Shipping,string Handling,string Packaging,string Tax,string Promotion,
    string FeePercent,string Basis,string TargetPercent,string Override);

public sealed record PriceResult(string Currency,string UnitCost,string Suggested,string Selling,string Fee,string Profit,
    string? MarginPercent,string? MarkupPercent);
public sealed record VariantPrice(int Revision,int DraftRevision,int VariantRevision,CostPin Pin,PriceInputs Inputs,PriceResult Result);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SavePrice(Guid Id,int DraftRevision,int VariantRevision,[property: JsonRequired]int ExpectedRevision,
    CostPin Pin,PriceInputs Inputs)
{
    public bool Valid() => Id!=Guid.Empty && DraftRevision>0 && VariantRevision>0 && ExpectedRevision is >=0 and <int.MaxValue &&
        Pin!=null && Inputs!=null && Pricing.Calculate(Pin.Currency,Pin.Cost,Inputs)!=null;
}

public static class Pricing
{
    public static int Digits(string currency) => currency is "JPY" or "VND" ? 0 : 2;
    public static decimal? Parse(string? value,int digits) =>
        value is {Length:>0 and <=21} && Regex.IsMatch(value,digits==0?@"\A[0-9]{1,12}\z":
            digits==8?@"\A[0-9]{1,12}(\.[0-9]{1,8})?\z":@"\A[0-9]{1,12}(\.[0-9]{1,2})?\z")
            ? decimal.Parse(value,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture):null;
    public static string Format(decimal amount,int digits) => amount.ToString("F"+digits,CultureInfo.InvariantCulture);
    public static decimal Round(decimal amount,int digits) => decimal.Round(amount,digits,MidpointRounding.AwayFromZero);

    public static PriceResult? Calculate(string currency,string purchase,PriceInputs input)
    {
        if(!Merchora.Domain.StoreConfigurationInput.Currencies.Split(' ').Contains(currency)) return null;
        var digits=Digits(currency);
        string Money(decimal value)=>Format(value,digits);
        var costs=new[]{purchase,input.Shipping,input.Handling,input.Packaging,input.Tax,input.Promotion}
            .Select(value=>Parse(value,digits)).ToArray();
        if(costs.Any(c=>c==null) || Parse(input.FeePercent,2) is not decimal fee || fee>=100 ||
            Parse(input.TargetPercent,2) is not decimal target || target>10000 ||
            input.Basis is not ("margin" or "markup")) return null;
        var unit=costs.Sum(c=>c!.Value);
        var denominator=100m-fee-(input.Basis=="margin"?target:0m);
        if(denominator<=0) return null;
        var scale=digits==0?1m:100m;
        var suggestion=decimal.Ceiling(unit*(input.Basis=="markup"?100m+target:100m)*scale/denominator)/scale;
        var selling=input.Override=="" ? suggestion : Parse(input.Override,digits);
        if(selling is not decimal price || price<=0 || price>=1_000_000_000_000m || suggestion>=1_000_000_000_000m) return null;
        var commission=Round(price*fee/100m,digits);
        var profit=price-commission-unit;
        return new(currency,Money(unit),Money(suggestion),Money(price),Money(commission),Money(profit),
            Format(Round(profit*100m/price,2),2),unit==0?null:Format(Round(profit*100m/unit,2),2));
    }
}
