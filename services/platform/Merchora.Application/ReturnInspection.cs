using System.Text.Json.Serialization;

namespace Merchora.Application;

public sealed record InventoryMovement(int Revision,DateTimeOffset At,Guid Actor,string Sku,Guid? Order,
    string Action,int Units,int Before,int After,int DamageDelta,string Grade="",string Note="");

public sealed record ReturnLot(Guid Order,int Quantity,int Uninspected,int Pending,int Damaged,bool SameCount,bool CanApprove);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ReturnAction(Guid Id,Guid Order,int DraftRevision,int VariantRevision,int ExpectedRevision,
    string Action,int Units,string Grade,string Note,bool Confirmed)
{
    public bool Valid()=>Confirmed && Id!=Guid.Empty && Order!=Guid.Empty && DraftRevision>0 && VariantRevision>0 &&
        ExpectedRevision is >0 and <int.MaxValue && Units is >=1 and <=99 &&
        Note is {Length:>0 and <=240} && !string.IsNullOrWhiteSpace(Note) && !Note.Any(char.IsControl) &&
        (Action=="inspect" ? Grade is "like-new" or "good" or "damaged" :
            Grade=="" && Action is "restock" or "write-off" or "reconcile");
}
