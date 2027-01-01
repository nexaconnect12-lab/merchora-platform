using System.Text.Json.Serialization;

namespace Merchora.Application;

public sealed record PurchaseLot(string Reference,Guid Supplier,string Name,int Ordered,int Received=0,bool Closed=false)
{
    public int Outstanding=>Closed?0:Ordered-Received;
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SupplyCommand(Guid Id,int DraftRevision,int VariantRevision,int ExpectedRevision,
    string Action,[property:JsonRequired]int Units,bool Confirmed,string Reference="",StockPin? Pin=null)
{
    public bool Valid()=>Confirmed && Id!=Guid.Empty && DraftRevision>0 && VariantRevision>0 &&
        ExpectedRevision>0 && Units is >=0 and <=1000000 && (Action switch {
            "threshold"=>Reference=="" && Pin==null,
            "order"=>ValidReference && Units>0 && Pin!=null,
            "cancel"=>ValidReference && Units==0 && Pin==null,
            _=>false
        });

    private bool ValidReference=>Reference is {Length:>0 and <=40} &&
        Reference.All(ch=>char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_');
}
