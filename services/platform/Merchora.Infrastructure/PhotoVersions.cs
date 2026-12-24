using System.Security.Cryptography;
using Merchora.Application;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;

namespace Merchora.Infrastructure;

internal sealed class PhotoVersion
{
    public Guid TenantId { get; init; }
    public Guid StoreId { get; init; }
    public Guid DraftId { get; init; }
    public int Number { get; init; }
    public int Revision { get; init; }
    public Guid Operation { get; init; }
    public required string Source { get; init; }
    public required byte[] SourceDigest { get; init; }
    public required string Method { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public required byte[] Png { get; init; }
    public required byte[] Digest { get; init; }
}

public sealed partial class Studio : IPhotoVersions
{
    private IQueryable<PhotoVersion> Versions(IdentityKey actor, Guid tenant, Guid store, Guid id)
    {
        var draft = Scoped(actor,tenant,store).Where(d => d.Id == id);
        return db.Set<PhotoVersion>().AsNoTracking().Where(v => v.TenantId == tenant && v.StoreId == store &&
            v.DraftId == id && draft.Any());
    }

    private static readonly System.Linq.Expressions.Expression<Func<PhotoVersion,VersionInfo>> Metadata =
        v => new VersionInfo(v.Number,v.Revision,v.Source,v.Method,v.Width,v.Height,v.CreatedAt);

    public async Task<VersionInfo[]?> ListVersions(IdentityKey actor, Guid tenant, Guid store, Guid id, CancellationToken ct)
    {
        if (!await Scoped(actor,tenant,store).AnyAsync(d => d.Id == id,ct)) return null;
        return await Versions(actor,tenant,store,id).OrderByDescending(v => v.Number).Select(Metadata).ToArrayAsync(ct);
    }

    public async Task<byte[]?> VersionBytes(IdentityKey actor, Guid tenant, Guid store, Guid id, int number, CancellationToken ct)
    {
        var result = await Versions(actor,tenant,store,id).Where(v => v.Number == number)
            .Select(v => new { v.Png,v.Digest }).SingleOrDefaultAsync(ct);
        return result != null && SHA256.HashData(result.Png).SequenceEqual(result.Digest) ? result.Png : null;
    }

    public async Task<(OriginalResult Status, VersionInfo? Version)> CreateVersion(IdentityKey actor, Guid tenant,
        Guid store, Guid id, CreatePhotoVersion input, CancellationToken ct)
    {
        if (!input.Valid) return (OriginalResult.Invalid,null);
        var versions = Versions(actor,tenant,store,id);
        async Task<(OriginalResult,VersionInfo?)?> Existing()
        {
            var prior = await versions.Where(v => v.Operation == input.Operation).Select(Metadata).SingleOrDefaultAsync(ct);
            if (prior == null) return null;
            return prior.Source == input.Source && prior.Revision == input.Revision && prior.Number == input.Head + 1
                ? (OriginalResult.Saved,prior) : (OriginalResult.Conflict,null);
        }
        if (await Existing() is { } replay) return replay;
        var draft = await Scoped(actor,tenant,store).AsNoTracking().SingleOrDefaultAsync(d => d.Id == id,ct);
        if (draft == null) return (OriginalResult.Missing,null);
        if (draft.Revision != input.Revision || await versions.CountAsync(ct) != input.Head)
            return (OriginalResult.Conflict,null);

        // No store locks during private object reads or decoding. The draft revision pins angle order.
        byte[]? bytes;
        if (input.Source == "preview") bytes = draft.Capture;
        else if (input.Source == "original")
        {
            if (!draft.OriginalDelivered) return (OriginalResult.Missing,null);
            var result = await Download(actor,tenant,store,id,ct);
            if (result.File == null) return (result.Status,null);
            bytes = result.File.Bytes;
        }
        else
        {
            var angle = await Photo(actor,tenant,store,id,input.Source![^1]-'1',ct);
            bytes = angle?.Bytes;
        }
        if (bytes == null) return (OriginalResult.Missing,null);
        if (!await Decoders.WaitAsync(0,ct)) return (OriginalResult.Unavailable,null);
        PhotoVersion version;
        try
        {
            var image = Render(bytes,input.Source == "preview");
            if (image == null) return (OriginalResult.Invalid,null);
            var (png,width,height) = image.Value;
            version = new PhotoVersion
            {
                TenantId = tenant, StoreId = store, DraftId = id, Number = input.Head!.Value + 1,
                Operation = input.Operation, Revision = input.Revision, Source = input.Source!,
                SourceDigest = SHA256.HashData(bytes), Method = "fit-1024-png-v1",
                Width = width, Height = height, CreatedAt = DateTimeOffset.UtcNow,
                Png = png, Digest = SHA256.HashData(png)
            };
        }
        finally { Decoders.Release(); }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await LockEditor(actor,tenant,store,ct)) return (OriginalResult.Missing,null);
        if (db.Database.IsNpgsql())
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM \"StudioDrafts\" WHERE \"TenantId\"={tenant} AND \"StoreId\"={store} AND \"Id\"={id} FOR UPDATE",ct);
        if (await Existing() is { } concurrent) return concurrent;
        if (!await Scoped(actor,tenant,store).AnyAsync(d => d.Id == id && d.Revision == input.Revision,ct)
            || await versions.CountAsync(ct) != input.Head) return (OriginalResult.Conflict,null);
        db.Add(version);
        await db.SaveChangesAsync(ct);
        var saved = await versions.Where(v => v.Operation == input.Operation).Select(Metadata).SingleAsync(ct);
        await tx.CommitAsync(ct);
        return (OriginalResult.Saved,saved);
    }

    private static (byte[] Png,int Width,int Height)? Render(byte[] bytes, bool preview)
    {
        using var data = preview ? null : SKData.CreateCopy(bytes);
        using var codec = data == null ? null : SKCodec.Create(data);
        if (preview ? bytes.Length != 256 * 256 * 3 : codec == null) return null;
        int w = codec?.Info.Width ?? 256, h = codec?.Info.Height ?? 256;
        if (w < 1 || h < 1 || (long)w*h > 16_000_000 || codec?.FrameCount > 1) return null;
        using var source = new SKBitmap(w,h,SKColorType.Rgba8888,SKAlphaType.Premul);
        if (codec == null)
        {
            var pixels = source.GetPixelSpan();
            for (int i=0,j=0;i<bytes.Length;i+=3,j+=4)
            {
                bytes.AsSpan(i,3).CopyTo(pixels.Slice(j,3));
                pixels[j+3]=255;
            }
        }
        else if (codec.GetPixels(source.Info,source.GetPixels()) != SKCodecResult.Success) return null;

        // Normalize all eight EXIF orientations before dropping source metadata.
        var origin = codec?.EncodedOrigin ?? SKEncodedOrigin.TopLeft;
        var swap = (int)origin >= 5;
        var scale = Math.Min(1d,1024d/Math.Max(w,h));
        int width = Math.Max(1,(int)Math.Round((swap?h:w)*scale)), height = Math.Max(1,(int)Math.Round((swap?w:h)*scale));
        using var output = new SKBitmap(width,height,SKColorType.Rgba8888,SKAlphaType.Premul);
        using (var canvas = new SKCanvas(output))
        {
            canvas.Clear(SKColors.Transparent);
            canvas.Scale((float)width/(swap?h:w),(float)height/(swap?w:h));
            if (origin is SKEncodedOrigin.TopRight or SKEncodedOrigin.BottomRight or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom)
            {
                canvas.Translate(swap?h:w,0);
                canvas.Scale(-1,1);
            }
            if (origin is SKEncodedOrigin.BottomLeft or SKEncodedOrigin.BottomRight or SKEncodedOrigin.LeftBottom or SKEncodedOrigin.RightBottom)
            {
                canvas.Translate(0,swap?w:h);
                canvas.Scale(1,-1);
            }
            if (swap) { canvas.RotateDegrees(90); canvas.Scale(1,-1); }
            using var image = SKImage.FromBitmap(source);
            canvas.DrawImage(image,0,0,new SKSamplingOptions(SKFilterMode.Linear));
        }
        using var encoded = output.Encode(SKEncodedImageFormat.Png,100);
        return encoded == null || encoded.Size > 5_000_000 ? null : (encoded.ToArray(),width,height);
    }
}
