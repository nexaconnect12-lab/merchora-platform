using System.Security.Cryptography;
using Merchora.Application;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;

namespace Merchora.Infrastructure;

public sealed class StudioOriginal
{
    public required Guid TenantId { get; init; }
    public required Guid StoreId { get; init; }
    public required Guid DraftId { get; init; }
    public Guid ObjectId { get; init; } = Guid.NewGuid();
    public required string Type { get; init; }
    public required int Length { get; init; }
    public required byte[] Digest { get; init; }

    public bool Matches(byte[] bytes) => bytes.Length == Length && SHA256.HashData(bytes).SequenceEqual(Digest);
}

public sealed partial class Studio
{
    private static readonly SemaphoreSlim Decoders = new(2, 2);

    internal static bool ValidImage(string type, byte[] bytes)
    {
        if (bytes.Length is < 12 or > OriginalLimits.Bytes) return false;
        var format = type switch
        {
            "image/jpeg" when bytes[^2] == 255 && bytes[^1] == 217 => SKEncodedImageFormat.Jpeg,
            "image/png" when bytes.AsSpan().EndsWith(new byte[] {0,0,0,0,73,69,78,68,174,66,96,130}) => SKEncodedImageFormat.Png,
            "image/webp" when System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4)) == bytes.Length - 8 => SKEncodedImageFormat.Webp,
            _ => (SKEncodedImageFormat?)null
        };
        if (format == null) return false;
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        if (codec == null || codec.EncodedFormat != format) return false;
        var info = codec.Info;
        if (info.Width is < 1 or > 8192 || info.Height is < 1 or > 8192 ||
            (long)info.Width * info.Height > 16_000_000 || codec.FrameCount > 1) return false;
        using var bitmap = new SKBitmap(info.Width, info.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        return codec.GetPixels(bitmap.Info, bitmap.GetPixels()) == SKCodecResult.Success;
    }

    private IQueryable<StudioOriginal> Originals(IdentityKey actor, Guid tenant, Guid store, Guid id)
    {
        var drafts = Scoped(actor, tenant, store);
        return db.Set<StudioOriginal>().AsNoTracking().Where(o => o.TenantId == tenant && o.StoreId == store &&
            o.DraftId == id && drafts.Any(d => d.Id == id));
    }

    public async Task<OriginalResult> Attach(IdentityKey actor, Guid tenant, Guid store, Guid id, int revision,
        string type, byte[] bytes, CancellationToken ct)
    {
        if (!objects.Enabled) return OriginalResult.Unavailable;
        if (!await Scoped(actor, tenant, store).AnyAsync(d => d.Id == id, ct)) return OriginalResult.Missing;
        if (!await Decoders.WaitAsync(0, ct)) return OriginalResult.Unavailable;
        try { if (!ValidImage(type, bytes)) return OriginalResult.Invalid; }
        finally { Decoders.Release(); }

        // Persist the exact binding first. A lost PUT reply can only be retried with identical bytes.
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            if (!await LockEditor(actor, tenant, store, ct)) return OriginalResult.Missing;
            var current = await Scoped(actor, tenant, store).Where(d => d.Id == id).Select(d => d.Revision).SingleOrDefaultAsync(ct);
            if (current == 0) return OriginalResult.Missing;
            if (current != revision) return OriginalResult.Conflict;
            var prior = await Originals(actor, tenant, store, id).SingleOrDefaultAsync(ct);
            if (prior == null)
            {
                db.Add(new StudioOriginal { TenantId = tenant, StoreId = store, DraftId = id, Length = bytes.Length,
                    Digest = SHA256.HashData(bytes), Type = type });
                await db.SaveChangesAsync(ct);
            }
            else if (prior.Type != type || !prior.Matches(bytes)) return OriginalResult.Conflict;
            await tx.CommitAsync(ct);
        }

        var slot = await Originals(actor, tenant, store, id).SingleOrDefaultAsync(ct);
        if (slot == null) return OriginalResult.Missing;
        if (!await objects.CreateOnly(slot.ObjectId, bytes, ct))
        {
            var stored = await objects.Get(slot.ObjectId, slot.Length, ct);
            if (stored == null || !slot.Matches(stored)) return OriginalResult.Unavailable;
        }
        // Keep the immutable binding untouched. Legacy bindings remain unconfirmed until an exact retry.
        if (await Scoped(actor, tenant, store).Where(d => d.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(d => d.OriginalDelivered,true),ct) != 1)
            return OriginalResult.Missing;
        return OriginalResult.Saved;
    }

    public async Task<(OriginalResult Status, OriginalFile? File)> Download(IdentityKey actor, Guid tenant, Guid store, Guid id, CancellationToken ct)
    {
        if (!objects.Enabled) return (OriginalResult.Unavailable, null);
        var slot = await Originals(actor, tenant, store, id).SingleOrDefaultAsync(ct);
        if (slot == null) return (OriginalResult.Missing, null);
        var bytes = await objects.Get(slot.ObjectId, slot.Length, ct);
        if (bytes == null || !slot.Matches(bytes)) return (OriginalResult.Unavailable, null);
        if (!await Originals(actor, tenant, store, id).AnyAsync(o => o.ObjectId == slot.ObjectId, ct))
            return (OriginalResult.Missing, null);
        return (OriginalResult.Saved, new(bytes, slot.Type));
    }
}
