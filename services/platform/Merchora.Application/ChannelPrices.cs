using System.Text.Json.Serialization;
using Merchora.Domain;

namespace Merchora.Application;

public sealed record ChannelPrice(string Channel,int Revision,int PriceRevision,string Currency,string Rate,
    string Converted,string Override,string Selling,string Profit,long SavedAt);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SaveQuote(Guid Id,int DraftRevision,int PriceRevision,[property: JsonRequired]int ExpectedRevision,
    string Channel,string Currency,string Rate,string Override)
{
    public bool Valid() => Id!=Guid.Empty && DraftRevision>0 && PriceRevision>0 &&
        ExpectedRevision is >=0 and <int.MaxValue && Channel is "store" or "shopee" or "lazada" or "tiktok" &&
        StoreConfigurationInput.Currencies.Split(' ').Contains(Currency) && Pricing.Parse(Rate,8)>0 &&
        (Override=="" || Pricing.Parse(Override,Pricing.Digits(Currency))>0);

    public ChannelPrice? ConvertPrice(VariantPrice price,long now)
    {
        if(!Valid() || PriceRevision!=price.Revision) return null;
        var rate=Pricing.Parse(Rate,8)!.Value;
        if(price.Result.Currency==Currency && rate!=1m) return null;
        var digits=Pricing.Digits(Currency);
        var converted=Pricing.Round(Pricing.Parse(price.Result.Selling,2)!.Value*rate,digits);
        var cost=Pricing.Round(decimal.Parse(price.Result.UnitCost,System.Globalization.CultureInfo.InvariantCulture)*rate,digits);
        var selling=Override==""?converted:Pricing.Parse(Override,digits)!.Value;
        if(converted<=0 || converted>=1_000_000_000_000m || cost>=1_000_000_000_000m) return null;
        var fee=Pricing.Round(selling*Pricing.Parse(price.Inputs.FeePercent,2)!.Value/100m,digits);
        return new(Channel,ExpectedRevision+1,price.Revision,Currency,Rate,Pricing.Format(converted,digits),
            Override,Pricing.Format(selling,digits),Pricing.Format(selling-cost-fee,digits),now);
    }
}
