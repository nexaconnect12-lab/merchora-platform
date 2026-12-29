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

    public static bool Matches(SellerPayment payment,decimal orderTotal)
    {
        var entries=payment.Entries;
        if(entries is not {Length:>=1 and <=102} || entries[0].Action!="capture" ||
            entries[0].Cents!=payment.Captured || payment.Captured!=orderTotal*100 ||
            payment.Captured is <=0 or >99999999999999 ||
            entries.Any(e=>e.Operation==Guid.Empty || e.Cents<=0 || string.IsNullOrWhiteSpace(e.Binding)) ||
            entries.Select(e=>e.Operation).Distinct().Count()!=entries.Length)return false;
        var refund=0L;
        for(var i=1;i<entries.Length;i++)
        {
            var entry=entries[i];
            if(entry.Action=="settle" && i==entries.Length-1)break;
            if(entry.Action!="refund" || entry.Cents>payment.Captured-refund)return false;
            refund+=entry.Cents;
        }
        if(refund!=payment.Refunded || payment.Settled!=(entries[^1].Action=="settle"))return false;
        if(!payment.Settled)return payment.Net==0 && payment.Fee==0;
        var balance=payment.Captured-refund;
        return balance>0 && payment.Fee==(balance*2+50)/100 &&
            payment.Net==balance-payment.Fee && entries[^1].Cents==payment.Net;
    }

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
