using System.Text.Json.Serialization;
using Merchora.Domain;

namespace Merchora.Application;

public sealed record ShopInfo(Guid Id, int Revision, string Name, string Branch, string Country, string Currency);
public sealed record DraftSource(Guid ShopId, int Revision, string SupplierReference, string Notes);
public sealed record SourcingView(string Name, int DraftRevision, ShopInfo[] Shops, DraftSource? Source);

internal static class SourceText
{
    public static bool Valid(string? text, int limit, bool multiline = false) =>
        text != null && text.Length <= limit && text.Trim() == text &&
        !text.Any(c => char.IsControl(c) && !(multiline && c == '\n'));
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SaveShop(Guid Id, [property: JsonRequired] int ExpectedRevision, string Name,
    string Branch, string Country, string Currency)
{
    public bool Valid() => Id != Guid.Empty && ExpectedRevision is >= 0 and < int.MaxValue &&
        SourceText.Valid(Name,120) && Name.Length > 0 && SourceText.Valid(Branch,120) &&
        StoreConfigurationInput.Countries.Split(' ').Contains(Country) &&
        StoreConfigurationInput.Currencies.Split(' ').Contains(Currency);
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SaveSource(Guid ShopId, int ShopRevision, int DraftRevision,
    [property: JsonRequired] int ExpectedRevision, string SupplierReference, string Notes)
{
    public bool Valid() => ShopId != Guid.Empty && ShopRevision > 0 && DraftRevision > 0 &&
        ExpectedRevision is >= 0 and < int.MaxValue &&
        SourceText.Valid(SupplierReference,120) && SourceText.Valid(Notes,1000,true);
}

public enum SourceResult { Saved, Missing, Conflict }

public interface ISourcing
{
    Task<SourcingView?> Sourcing(IdentityKey actor, Guid tenant, Guid store, Guid draft, CancellationToken ct);
    Task<SourceResult> SaveShop(IdentityKey actor, Guid tenant, Guid store, Guid draft, SaveShop input, CancellationToken ct);
    Task<SourceResult> SaveSource(IdentityKey actor, Guid tenant, Guid store, Guid draft, SaveSource input, CancellationToken ct);
}
