namespace Merchora.Application;

public static class OriginalLimits
{
    public const int Bytes = 10_000_000;
}

public interface IPrivateObjects
{
    bool Enabled { get; }
    Task<bool> CreateOnly(Guid key, byte[] bytes, CancellationToken ct);
    Task<byte[]?> Get(Guid key, int expectedLength, CancellationToken ct);
}

public enum OriginalResult { Saved, Missing, Invalid, Conflict, Unavailable }
public sealed record OriginalFile(byte[] Bytes, string Type);
public interface IOriginals
{
    Task<OriginalResult> Attach(IdentityKey actor, Guid tenant, Guid store, Guid id, int revision,
        string type, byte[] bytes, CancellationToken ct);
    Task<(OriginalResult Status, OriginalFile? File)> Download(IdentityKey actor, Guid tenant, Guid store, Guid id, CancellationToken ct);
}
