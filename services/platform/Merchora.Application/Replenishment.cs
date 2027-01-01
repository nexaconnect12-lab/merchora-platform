using System.Text.Json.Serialization;

namespace Merchora.Application;

public sealed record GoodsReceipt(string Reference,int Units);
public sealed record PurchaseLot(string Reference,Guid Supplier,string Name,int Ordered,int Received=0,bool Closed=false)
{
    public GoodsReceipt[] Receipts {get;init;}=[];
    public int Outstanding=>Closed?0:Ordered-Received;
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SupplyCommand(Guid Id,int DraftRevision,int VariantRevision,int ExpectedRevision,
    string Action,[property:JsonRequired]int Units,bool Confirmed,string Reference="",StockPin? Pin=null,string Delivery="")
{
    public bool Valid()=>Confirmed && Id!=Guid.Empty && DraftRevision>0 && VariantRevision>0 &&
        ExpectedRevision>0 && (Action=="receive" || Delivery=="") && Units is >=0 and <=1000000 && (Action switch {
            "increase" or "decrease"=>Reference is {Length:>0 and <=160} && !string.IsNullOrWhiteSpace(Reference) && !Reference.Any(char.IsControl) && Units>0 && Pin==null,
            "threshold"=>Reference=="" && Pin==null,
            "order"=>ValidReference && Units>0 && Pin!=null,
            "receive"=>ValidReference && Code(Delivery) && Units>0,
            "cancel"=>ValidReference && Units==0 && Pin==null,
            _=>false
        });

    private bool ValidReference=>Code(Reference);
    private static bool Code(string value)=>value is {Length:>0 and <=40} &&
        value.All(ch=>char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_');
}
