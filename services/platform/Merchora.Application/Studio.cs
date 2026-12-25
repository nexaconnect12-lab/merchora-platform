using Merchora.Domain;
using System.Text.Json.Serialization;

namespace Merchora.Application;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FactEdit(string Field, string Value, bool Confirm = false, bool ReplaceConfirmed = false,
    string? Origin = null, string? Evidence = null)
{
    internal bool Valid => ProductDraft.Details.Contains(Field) &&
        Value != null && Value.Length <= (Field == "description" ? 2000 : 120) &&
        !Value.Any(c => char.IsControl(c) && !(Field == "description" && c is '\r' or '\n')) &&
        (Field != "gtin" || Value.Trim().Length == 0 || Gtin.Valid(Value.Trim())) &&
        (!IsSku() || ValidSku(Value.Trim())) &&
        StudioDetails.Check(Field, Normalized, Origin, Evidence, Confirm) &&
        (!Confirm || !string.IsNullOrWhiteSpace(Value));

    public bool IsSku() => Field is "sellerSku" or "manufacturerSku";

    internal static bool ValidSku(string value) => value.Length == 0 ||
        (value.Length <= 64 && char.IsAsciiLetterOrDigit(value[0]) &&
         value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or '/'));

    private string Normalized => Value.ReplaceLineEndings("\n").Trim();

    internal bool CanApply(ProductDraft draft) => ReplaceConfirmed ||
        !draft.Facts.TryGetValue(Field, out var prior) || prior.Source != Provenance.UserConfirmed || (prior.Value == Normalized && Evidence == null);

    internal void Apply(ProductDraft draft)
    {
        var value = Normalized;
        if (draft.Facts.TryGetValue(Field, out var prior) &&
            prior.Source == Provenance.UserConfirmed && prior.Value == value) return;
        if (value.Length == 0) draft.ClearDetail(Field, ReplaceConfirmed);
        else draft.SetFact(Field, new(value, Confirm ? Provenance.UserConfirmed : Provenance.UserEntered), ReplaceConfirmed);
    }
}

public sealed record DraftSaveResult(bool Allowed, DraftView? Saved, string? DuplicateField = null);

public sealed record SavedFact(string Value, string Source);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SaveDraft(int? ExpectedRevision, string? Name, bool ConfirmName, bool ReplaceConfirmedName, byte[]? Capture,
    FactEdit[]? Changes = null, string? NameOrigin = null, string? Recognition = null)
{
    public bool Valid => ExpectedRevision is >= 0 and < int.MaxValue &&
        Name is { Length: <= 120 } && !string.IsNullOrWhiteSpace(Name) && !Name.Any(char.IsControl) &&
        Recognition is null or "matched" or "unknown" or "conflict" or "error" &&
        StudioDetails.Check("name",Name.Trim(),NameOrigin,null,ConfirmName) &&
        (Changes == null || (Changes.Length <= ProductDraft.Details.Count && Changes.All(edit => edit != null && edit.Valid) &&
            Changes.DistinctBy(edit => edit.Field).Count() == Changes.Length)) &&
        (Capture == null || Capture.Length == 256 * 256 * 3);

    public ProductFact? Apply(ProductDraft draft)
    {
        if (!Valid || !StudioDetails.Compatible(draft,Changes ?? []) || Changes?.Any(edit => !edit.CanApply(draft)) == true) return null;
        var name = Name!.Trim();
        draft.Facts.TryGetValue("name", out var prior);
        if (prior?.Source == Provenance.UserConfirmed && prior.Value != name && !ReplaceConfirmedName) return null;
        // Validate every protected change before mutating even the in-memory draft.
        foreach (var edit in Changes ?? []) edit.Apply(draft);
        if (prior?.Source == Provenance.UserConfirmed && prior.Value == name) return prior;
        draft.SetFact("name", new(name, ConfirmName ? Provenance.UserConfirmed : Provenance.UserEntered), ReplaceConfirmedName);
        return draft.Facts["name"];
    }
}

public sealed record DraftSummary
{
    public required Guid Id { get; init; }
    public required string Name { get; init; }
    public required int Revision { get; init; }
    public required string MediaStatus { get; init; }
    public required string TransferStatus { get; init; }
    public required string RecognitionStatus { get; init; }
    public required string ReviewStatus { get; init; }
    public required int PhotoHead { get; init; }
    public required int ApprovedPhoto { get; init; }
    public required string ProcessingStatus { get; init; }
    public required string ApprovalStatus { get; init; }
    public required bool HasPreview { get; init; }
    public required bool Confirmed { get; init; }
    public required bool Ready { get; init; }
    public required bool MissingBrand { get; init; }
    public required bool MissingCategory { get; init; }
    public required bool MissingModel { get; init; }
    public required bool MissingDescription { get; init; }
    public required bool MissingIdentifier { get; init; }
    public required int UnconfirmedCount { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record GalleryQuery(int Page, string? Search, string Order = "nameAsc",
    bool? Confirmed = null, bool? HasPreview = null, bool? Ready = null,
    string? MediaStatus = null, string? TransferStatus = null, string? RecognitionStatus = null, string? ReviewStatus = null,
    string? ProcessingStatus = null, string? ApprovalStatus = null)
{
    public const int PageSize = 12;
    public bool Valid => Page is >= 1 and <= int.MaxValue / PageSize &&
        MediaStatus is null or "none" or "preview" or "photos" &&
        TransferStatus is null or "none" or "pending" or "partial" or "original" or "stored" &&
        RecognitionStatus is null or "none" or "evidence" or "matched" or "unknown" or "conflict" or "error" &&
        ReviewStatus is null or "missing" or "confirm" or "complete" &&
        ProcessingStatus is null or "none" or "processed" or "isolated" or "enhanced" or "restored" &&
        ApprovalStatus is null or "none" or "pending" or "prior" or "approved" &&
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
public sealed record DraftView(Guid Id, string Name, bool Confirmed, int Revision, byte[]? Capture, ProductFact? Suggestion,
    Dictionary<string, SavedFact> Facts, bool StorageEnabled = false, bool OriginalBound = false, int AngleCount = 0, int PrimaryPhoto = 0,
    EvidenceEntry[]? History = null, string? Recognition = null);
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
    Task<DraftSaveResult> Save(IdentityKey actor, Guid tenant, Guid store, Guid id, SaveDraft input, CancellationToken ct);
}
