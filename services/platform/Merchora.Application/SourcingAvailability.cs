using System.Text.Json.Serialization;

namespace Merchora.Application;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SaveAvailability(Guid ShopId, int ShopRevision, int DraftRevision, int SourceRevision,
    [property: JsonRequired] int ExpectedRevision, string Mode, string PurchaseStatus, string Availability,
    [property: JsonRequired] bool PurchaseConfirmed, [property: JsonRequired] bool CheckedNow)
{
    public bool Valid() =>
        ShopId != Guid.Empty && ShopRevision > 0 && DraftRevision > 0 && SourceRevision > 0 &&
        ExpectedRevision is >= 0 and < int.MaxValue &&
        Mode is "ready-stock" or "pre-order" or "personal-shopper" &&
        PurchaseStatus is "not-purchased" or "ordered" or "purchased" or "returned" &&
        Availability is "unknown" or "available" or "unavailable" &&
        PurchaseConfirmed == (PurchaseStatus == "purchased") &&
        CheckedNow == (Availability != "unknown") &&
        (Mode != "ready-stock" || Availability != "available" || PurchaseConfirmed);
}

public sealed record AvailabilityInfo(int Revision, string Mode, string PurchaseStatus, string Availability,
    long? LastCheckedAt, long? ExpiresAt, bool ContextChanged, bool CheckCurrent, bool EligibleForInventoryReview)
{
    public static AvailabilityInfo Evaluate(int revision, string mode, string purchase, string availability,
        long? lastCheckedAt, bool contextChanged, long now)
    {
        var expires = availability == "unknown" ? null : lastCheckedAt + 86400;
        var current = !contextChanged && lastCheckedAt <= now && now < expires;
        var eligible = current && mode == "ready-stock" && purchase == "purchased" && availability == "available";
        return new(revision,mode,purchase,current ? availability : "unknown",lastCheckedAt,expires,
            contextChanged,current,eligible);
    }
}

public sealed record AvailabilityView(string Name, int DraftRevision, int SourceRevision, ShopInfo Shop, AvailabilityInfo? Configuration);
public interface ISourcingAvailability
{
    Task<AvailabilityView?> ReadAvailability(IdentityKey actor, Guid tenant, Guid store, Guid draft, CancellationToken ct);
    Task<(SourceResult Status, AvailabilityInfo? Configuration)> SaveAvailability(IdentityKey actor,
        Guid tenant, Guid store, Guid draft, SaveAvailability input, CancellationToken ct);
}
