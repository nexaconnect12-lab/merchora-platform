using System.Text.Json.Serialization;

namespace Merchora.Application;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SupplyCommand(Guid Id,int DraftRevision,int VariantRevision,int ExpectedRevision,
    string Action,[property:JsonRequired]int Units,bool Confirmed)
{
    public bool Valid()=>Confirmed && Id!=Guid.Empty && DraftRevision>0 && VariantRevision>0 &&
        ExpectedRevision>0 && Action=="threshold" && Units is >=0 and <=1000000;
}
