using Merchora.Domain;
using System.Text.Json.Serialization;

namespace Merchora.Application;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SaveDraft(int? ExpectedRevision, string? Name, bool ConfirmName, bool ReplaceConfirmedName, byte[]? Capture)
{
    public bool Valid => ExpectedRevision is >= 0 and < int.MaxValue &&
        Name is { Length: <= 120 } && !string.IsNullOrWhiteSpace(Name) && !Name.Any(char.IsControl) &&
        (Capture == null || ExpectedRevision == 0 && Capture.Length == 256 * 256 * 3);

    public ProductFact? Apply(ProductDraft draft)
    {
        if (!Valid) return null;
        var name = Name!.Trim();
        draft.Facts.TryGetValue("name", out var prior);
        if (prior?.Source == Provenance.UserConfirmed)
        {
            if (prior.Value == name) return prior;
            if (!ReplaceConfirmedName) return null;
        }
        draft.SetFact("name", new(name, ConfirmName ? Provenance.UserConfirmed : Provenance.UserEntered), ReplaceConfirmedName);
        return draft.Facts["name"];
    }
}

public sealed record DraftSummary(Guid Id, string Name, int Revision, bool HasPreview, bool Confirmed);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record GalleryQuery(int Page, string? Search, string Order = "nameAsc",
    bool? Confirmed = null, bool? HasPreview = null)
{
    public const int PageSize = 12;
    public bool Valid => Page is >= 1 and <= int.MaxValue / PageSize &&
        Order is "nameAsc" or "nameDesc" && Search is { Length: <= 120 } && !Search.Any(char.IsControl);
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DraftReference(Guid Id, int Revision);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record GallerySelection(DraftReference[]? Items)
{
    public const int Limit = 48;
    public bool Valid => Items is { Length: > 0 and <= Limit } &&
        Items.All(x => x != null && x.Id != Guid.Empty && x.Revision > 0) &&
        Items.DistinctBy(x => x.Id).Count() == Items.Length;
}

public sealed record GalleryPage(DraftSummary[] Items, int Page, int Total, int PageSize);
public sealed record DraftView(Guid Id, string Name, bool Confirmed, int Revision, byte[]? Capture, ProductFact? Suggestion, bool StorageEnabled = false, bool OriginalBound = false);
public interface ICaptureSuggestions
{
    ProductFact? Suggest(byte[]? rgb);
}

// A reproducible observation about the preview, never a claim about product identity.
public sealed class MockCaptureSuggestions : ICaptureSuggestions
{
    public ProductFact? Suggest(byte[]? rgb)
    {
        if (rgb == null) return null;
        var center = (128 * 256 + 128) * 3;
        return new("#" + Convert.ToHexString(rgb, center, 3), Provenance.AiSuggested, "mock-center-pixel-v1");
    }
}

public interface IStudio
{
    Task<DraftSummary[]?> ReviewSelection(IdentityKey actor, Guid tenant, Guid store, GallerySelection selection, CancellationToken ct);
    Task<GalleryPage?> Browse(IdentityKey actor, Guid tenant, Guid store, GalleryQuery query, CancellationToken ct);
    Task<byte[]?> Preview(IdentityKey actor, Guid tenant, Guid store, Guid id, bool thumbnail, CancellationToken ct);
    Task<DraftView?> Read(IdentityKey actor, Guid tenant, Guid store, Guid id, CancellationToken ct);
    Task<(bool Allowed, DraftView? Saved)> Save(IdentityKey actor, Guid tenant, Guid store, Guid id, SaveDraft input, CancellationToken ct);
}
