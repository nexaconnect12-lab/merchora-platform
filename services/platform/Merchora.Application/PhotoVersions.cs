using System.Text.Json.Serialization;

namespace Merchora.Application;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PhotoEdit(
    [property: JsonRequired] int X, [property: JsonRequired] int Y, int Width, int Height,
    [property: JsonRequired] int Rotation, int LongEdge, string Format)
{
    [JsonIgnore]
    public bool Valid => X is >= 0 and < 8192 && Y is >= 0 and < 8192 &&
        Width is > 0 and <= 8192 && Height is > 0 and <= 8192 && Rotation is 0 or 90 or 180 or 270 &&
        LongEdge is > 0 and <= 1024 && LongEdge <= Math.Max(Width,Height) && Format is "png" or "jpeg" or "webp";
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CreatePhotoVersion(Guid Operation, int Revision, int? Head, string? Source, PhotoEdit? Edit = null)
{
    public int Parent => Source != null && Source.StartsWith("version-",StringComparison.Ordinal) &&
        int.TryParse(Source.AsSpan(8),out int n) && n > 0 && n <= Head && Source == $"version-{n}" ? n : 0;

    public bool Valid => Operation != Guid.Empty && Revision > 0 && Head is >= 0 and < 50 &&
        Edit is not { Valid:false } && (Parent > 0 ||
        Source is "preview" or "original" or "angle-1" or "angle-2" or "angle-3" or "angle-4" or "angle-5" or "angle-6");
}

public sealed record VersionInfo(int Number, int Revision, string Source, string Method,
    int Width, int Height, DateTimeOffset CreatedAt, PhotoEdit? Edit);

public interface IPhotoVersions
{
    Task<VersionInfo[]?> ListVersions(IdentityKey actor, Guid tenant, Guid store, Guid id, CancellationToken ct);
    Task<(OriginalResult Status, VersionInfo? Version)> CreateVersion(IdentityKey actor, Guid tenant, Guid store,
        Guid id, CreatePhotoVersion input, CancellationToken ct);
    Task<OriginalFile?> VersionBytes(IdentityKey actor, Guid tenant, Guid store, Guid id, int number, CancellationToken ct);
}
