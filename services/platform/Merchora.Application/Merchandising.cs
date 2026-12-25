using System.Text.Json.Serialization;

namespace Merchora.Application;

public sealed record VariantInfo(Guid Id,int Revision,string Size,string Color,string Sku,bool Archived);
public sealed record MerchandisingView(string Name,int DraftRevision,VariantInfo[] Variants);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SaveVariant(Guid Id,int DraftRevision,[property: JsonRequired]int ExpectedRevision,
    string Size,string Color,string Sku,[property: JsonRequired]bool Archived)
{
    public bool Valid() => Id != Guid.Empty && DraftRevision > 0 && ExpectedRevision is >= 0 and < int.MaxValue &&
        (ExpectedRevision != 0 || !Archived) && SourceText.Valid(Size,48) && SourceText.Valid(Color,48) &&
        Sku is { Length: > 0 } && FactEdit.ValidSku(Sku);
}

public interface IMerchandising
{
    Task<MerchandisingView?> Workspace(IdentityKey actor,Guid tenant,Guid store,Guid draft,CancellationToken ct);
    Task<SourceResult> ChangeVariant(IdentityKey actor,Guid tenant,Guid store,Guid draft,SaveVariant input,CancellationToken ct);
}
