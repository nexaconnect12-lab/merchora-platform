using System.Text.Json.Serialization;

namespace Merchora.Application;

// All amounts are THB minor units. No external provider or customer payment instrument.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ChargePart(Guid Child,int Revision,long Cents);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SplitCharge(Guid Operation,ChargePart[] Parts,long Total,bool Confirmed);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SellerAdjustment(Guid Operation,Guid Child,int Revision,string Action,long Cents,bool Confirmed);

public sealed record ProviderEntry(Guid Operation,string Binding,string Action,long Cents,DateTimeOffset At);
public sealed record SellerPayment(long Captured,long Refunded,long Fee,long Net,bool Settled,ProviderEntry[] Entries);

public static class IsolatedPayments
{
    public static bool Valid(SplitCharge charge)=>
        charge.Confirmed && charge.Operation!=Guid.Empty && charge.Parts is {Length:>=1 and <=5} &&
        charge.Parts.All(p=>p!=null && p.Child!=Guid.Empty && p.Revision>0 && p.Cents is >0 and <=99999999999999) &&
        charge.Parts.Select(p=>p.Child).Distinct().Count()==charge.Parts.Length &&
        charge.Total==charge.Parts.Sum(p=>p.Cents);

    public static SellerPayment Capture(Guid operation,string binding,long cents,DateTimeOffset now)
    {
        if(operation==Guid.Empty || cents is <=0 or >99999999999999)throw new ArgumentException();
        return new(cents,0,0,0,false,[new(operation,binding,"capture",cents,now)]);
    }

    public static SellerPayment? Apply(SellerPayment prior,string status,SellerAdjustment input,string binding,DateTimeOffset now)
    {
        if(!input.Confirmed || input.Operation==Guid.Empty || prior.Settled ||
            prior.Entries.Any(e=>e.Operation==input.Operation))return null;
        var balance=prior.Captured-prior.Refunded;
        if(balance<=0)return null;
        var entry=new ProviderEntry(input.Operation,binding,input.Action,input.Cents,now);
        if(input.Action=="refund" && status is ("Paid (mock)" or "Packing" or "Delivered") &&
            input.Cents>0 && input.Cents<=balance && prior.Entries.Length<=100)
            return prior with {Refunded=prior.Refunded+input.Cents,Entries=[..prior.Entries,entry]};
        if(input.Action!="settle" || status!="Delivered")return null;
        // Match the existing isolated statement policy, rounding once per seller.
        var fee=(long)decimal.Round(balance*0.02m,0,MidpointRounding.AwayFromZero);
        if(input.Cents!=balance-fee)return null;
        return prior with {Fee=fee,Net=balance-fee,Settled=true,Entries=[..prior.Entries,entry]};
    }
}
