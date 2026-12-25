using System.Text.Json.Serialization;
using Merchora.Domain;

namespace Merchora.Application;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record Angle(string Type, int Length, string Digest)
{
    [JsonIgnore]
    public bool Valid => Type is "image/jpeg" or "image/png" or "image/webp" &&
        Length is >= 12 and <= OriginalLimits.Bytes && Digest is { Length: 64 } && Digest.All(char.IsAsciiHexDigitLower);
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SyncRequest(string Action, int ExpectedRevision, string Name, Angle[] Photos,
    int Offset = 0, byte[]? Chunk = null, int? Primary = null)
{
    public const int Block = 1024 * 1024;
    public const int Limit = 32 * Block;
    [JsonIgnore]
    public bool Valid => new SaveDraft(ExpectedRevision, Name, false, false, null).Valid &&
        Photos is { Length: <= 6 } && Photos.All(p => p is { Valid: true }) &&
        (Primary == null || (Primary >= 0 && Primary < Math.Max(1,Photos.Length))) && Photos.Sum(p => p.Length) <= Limit && Photos.DistinctBy(p => p.Digest).Count() == Photos.Length &&
        (Action == "append" ? Offset is >= 0 and < Limit && Chunk is { Length: > 0 and <= Block } :
            Action is "probe" or "commit" or "discard" && Offset == 0 && Chunk == null);
}

public sealed record SyncReply(string State, int Offset = 0, int Revision = 0, string? CurrentName = null, int[]? Needed = null);
public interface IQuickSync
{
    Task<SyncReply> RetryDelivery(IdentityKey actor, Guid tenant, Guid store, DraftReference item, CancellationToken ct);
    Task<SyncReply> Transfer(IdentityKey actor, Guid tenant, Guid store, Guid id, SyncRequest request, CancellationToken ct);
    Task<OriginalFile?> Photo(IdentityKey actor, Guid tenant, Guid store, Guid id, int slot, CancellationToken ct);
}
