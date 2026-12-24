using System.Text.Json.Serialization;

namespace Merchora.Application;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CreatePhotoVersion(Guid Operation, int Revision, int? Head, string? Source)
{
    public bool Valid => Operation != Guid.Empty && Revision > 0 && Head is >= 0 and < 50 &&
        Source is "preview" or "original" or "angle-1" or "angle-2" or "angle-3" or "angle-4" or "angle-5" or "angle-6";
}

public sealed record VersionInfo(int Number, int Revision, string Source, string Method,
    int Width, int Height, DateTimeOffset CreatedAt);

public interface IPhotoVersions
{
    Task<VersionInfo[]?> ListVersions(IdentityKey actor, Guid tenant, Guid store, Guid id, CancellationToken ct);
    Task<(OriginalResult Status, VersionInfo? Version)> CreateVersion(IdentityKey actor, Guid tenant, Guid store,
        Guid id, CreatePhotoVersion input, CancellationToken ct);
    Task<byte[]?> VersionBytes(IdentityKey actor, Guid tenant, Guid store, Guid id, int number, CancellationToken ct);
}
