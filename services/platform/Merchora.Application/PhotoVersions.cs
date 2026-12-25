using System.Text.Json.Serialization;

namespace Merchora.Application;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record Cutout(string Background, [property: JsonRequired] int Corner, [property: JsonRequired] int Tolerance)
{
    public bool Accepts(string format) => Corner is >= 0 and <= 3 && Tolerance is >= 0 and <= 160 &&
        (Background == "transparent" ? format != "jpeg" :
            Background is {Length:7} && Background[0]=='#' && Background.Skip(1).All(char.IsAsciiHexDigit));
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record Enhancement([property: JsonRequired] int Brightness, [property: JsonRequired] int Contrast,
    [property: JsonRequired] int Saturation, [property: JsonRequired] int Sharpen)
{
    [JsonIgnore]
    public bool Valid => Brightness is >= -50 and <= 50 && Contrast is >= -50 and <= 50 &&
        Saturation is >= -100 and <= 50 && Sharpen is >= 0 and <= 100;
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PhotoEdit(
    [property: JsonRequired] int X, [property: JsonRequired] int Y, int Width, int Height,
    [property: JsonRequired] int Rotation, int LongEdge, string Format, Cutout? Cutout = null, Enhancement? Enhance = null,
    int? Quality = null)
{
    [JsonIgnore]
    public bool Valid => X is >= 0 and < 8192 && Y is >= 0 and < 8192 &&
        Width is > 0 and <= 8192 && Height is > 0 and <= 8192 && Rotation is 0 or 90 or 180 or 270 &&
        LongEdge is > 0 and <= 1024 && LongEdge <= Math.Max(Width,Height) && Format is "png" or "jpeg" or "webp" &&
        (Quality == null || (Format != "png" && Quality is >= 40 and <= 95)) &&
        (Cutout == null || Cutout.Accepts(Format)) && Enhance is not { Valid:false };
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
    int Width, int Height, DateTimeOffset CreatedAt, PhotoEdit? Edit, int ByteCount);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ApprovePhoto(Guid Operation, int Revision, int Head, int Number, bool Confirmed)
{
    [JsonIgnore]
    public bool Valid => Confirmed && Operation!=Guid.Empty && Revision>0 && Head is >=1 and <=50 && Number>=1 && Number<=Head;
}

public sealed record ApprovalInfo(int Number,int Revision,DateTimeOffset ApprovedAt,bool ByYou);
public sealed record PhotoReview(bool CanApprove,ApprovalInfo[] History);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RestorePhoto(Guid Operation,int Revision,int Head,int Number,bool Confirmed)
{
    [JsonIgnore]
    public bool Valid => Confirmed && Operation!=Guid.Empty && Revision>0 && Head is >=2 and <50 && Number>=1 && Number<Head;
}

public interface IPhotoVersions
{
    Task<OriginalFile?> VersionThumbnail(IdentityKey actor, Guid tenant, Guid store, Guid id, int number, CancellationToken ct);
    Task<(OriginalResult Status,VersionInfo? Version)> RestoreVersion(IdentityKey actor,Guid tenant,Guid store,
        Guid id,RestorePhoto input,CancellationToken ct);
    Task<PhotoReview?> ReviewPhotos(IdentityKey actor, Guid tenant, Guid store, Guid id, CancellationToken ct);
    Task<(OriginalResult Status,ApprovalInfo? Approval)> Approve(IdentityKey actor, Guid tenant, Guid store,
        Guid id, ApprovePhoto input, CancellationToken ct);
    Task<VersionInfo[]?> ListVersions(IdentityKey actor, Guid tenant, Guid store, Guid id, CancellationToken ct);
    Task<(OriginalResult Status, VersionInfo? Version)> CreateVersion(IdentityKey actor, Guid tenant, Guid store,
        Guid id, CreatePhotoVersion input, CancellationToken ct);
    Task<OriginalFile?> VersionBytes(IdentityKey actor, Guid tenant, Guid store, Guid id, int number, CancellationToken ct);
}
