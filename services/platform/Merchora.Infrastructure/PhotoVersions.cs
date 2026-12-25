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
    public PhotoEdit? Edit { get; init; }
    public required byte[] Bytes { get; init; }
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
        v => new VersionInfo(v.Number,v.Revision,v.Source,v.Method,v.Width,v.Height,v.CreatedAt,v.Edit,v.Bytes.Length);

    public async Task<VersionInfo[]?> ListVersions(IdentityKey actor, Guid tenant, Guid store, Guid id, CancellationToken ct)
    {
        if (!await Scoped(actor,tenant,store).AnyAsync(d => d.Id == id,ct)) return null;
        return await Versions(actor,tenant,store,id).OrderByDescending(v => v.Number).Select(Metadata).ToArrayAsync(ct);
    }

    public async Task<OriginalFile?> VersionBytes(IdentityKey actor, Guid tenant, Guid store, Guid id, int number, CancellationToken ct)
    {
        var result = await Versions(actor,tenant,store,id).Where(v => v.Number == number)
            .Select(v => new { v.Bytes,v.Digest,v.Edit }).SingleOrDefaultAsync(ct);
        if (result == null || !SHA256.HashData(result.Bytes).SequenceEqual(result.Digest)) return null;
        return new(result.Bytes,"image/"+(result.Edit?.Format ?? "png"));
    }

    public async Task<OriginalFile?> VersionThumbnail(IdentityKey actor, Guid tenant, Guid store, Guid id, int number, CancellationToken ct)
    {
        // Bound concurrent reads as well as decoding. Recheck authority after queueing.
        await Decoders.WaitAsync(ct);
        try
        {
            var file = await VersionBytes(actor,tenant,store,id,number,ct);
            if (file == null) return null;
            var thumb = Render(file.Bytes,false,null,160);
            return thumb is { } image && image.Bytes.Length <= 128_000 ? new(image.Bytes,"image/png") : null;
        }
        finally { Decoders.Release(); }
    }

    private const string Restoration="restore-v1";

    public async Task<(OriginalResult Status,VersionInfo? Version)> RestoreVersion(IdentityKey actor,Guid tenant,
        Guid store,Guid id,RestorePhoto input,CancellationToken ct)
    {
        if (!input.Valid) return (OriginalResult.Invalid,null);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if (!await LockEditor(actor,tenant,store,ct)) return (OriginalResult.Missing,null);
        if (db.Database.IsNpgsql())
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM \"StudioDrafts\" WHERE \"TenantId\"={tenant} AND \"StoreId\"={store} AND \"Id\"={id} FOR UPDATE",ct);
        var revision=await Scoped(actor,tenant,store).Where(d=>d.Id==id).Select(d=>d.Revision).SingleOrDefaultAsync(ct);
        if (revision==0) return (OriginalResult.Missing,null);
        var versions=Versions(actor,tenant,store,id);
        var source=$"version-{input.Number}";
        var prior=await versions.Where(v=>v.Operation==input.Operation).Select(Metadata).SingleOrDefaultAsync(ct);
        if (prior!=null)
            return prior.Method==Restoration && prior.Source==source && prior.Revision==input.Revision && prior.Number==input.Head+1
                ? (OriginalResult.Saved,prior) : (OriginalResult.Conflict,null);
        if (revision!=input.Revision || await versions.CountAsync(ct)!=input.Head) return (OriginalResult.Conflict,null);
        var original=await versions.SingleOrDefaultAsync(v=>v.Number==input.Number,ct);
        if (original==null || !SHA256.HashData(original.Bytes).SequenceEqual(original.Digest))
            return (OriginalResult.Missing,null);
        // Copy encoded bytes exactly. The source recipe retains format metadata and is never rendered again.
        db.Add(new PhotoVersion {
            TenantId=tenant,StoreId=store,DraftId=id,Number=input.Head+1,Revision=revision,Operation=input.Operation,
            Source=source,SourceDigest=original.Digest,Method=Restoration,CreatedAt=DateTimeOffset.UtcNow,
            Width=original.Width,Height=original.Height,Edit=original.Edit,Bytes=original.Bytes,Digest=original.Digest
        });
        await db.SaveChangesAsync(ct);
        var saved=await versions.Where(v=>v.Operation==input.Operation).Select(Metadata).SingleAsync(ct);
        await tx.CommitAsync(ct);
        return (OriginalResult.Saved,saved);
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
            return prior.Method != Restoration && prior.Source == input.Source && prior.Revision == input.Revision && prior.Number == input.Head + 1 && prior.Edit == input.Edit
                ? (OriginalResult.Saved,prior) : (OriginalResult.Conflict,null);
        }
        if (await Existing() is { } replay) return replay;
        var draft = await Scoped(actor,tenant,store).AsNoTracking().SingleOrDefaultAsync(d => d.Id == id,ct);
        if (draft == null) return (OriginalResult.Missing,null);
        if (draft.Revision != input.Revision || await versions.CountAsync(ct) != input.Head)
            return (OriginalResult.Conflict,null);

        // No store locks during private object reads or decoding. The draft revision pins angle order.
        byte[]? bytes;
        if (input.Parent > 0) bytes = (await VersionBytes(actor,tenant,store,id,input.Parent,ct))?.Bytes;
        else if (input.Source == "preview") bytes = draft.Capture;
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
            var image = Render(bytes,input.Source == "preview",input.Edit);
            if (image == null) return (OriginalResult.Invalid,null);
            var (output,width,height) = image.Value;
            version = new PhotoVersion
            {
                TenantId = tenant, StoreId = store, DraftId = id, Number = input.Head!.Value + 1,
                Operation = input.Operation, Revision = input.Revision, Source = input.Source!,
                SourceDigest = SHA256.HashData(bytes), Edit = input.Edit,
                Method = input.Edit == null ? "fit-1024-png-v1" : input.Edit.Enhance != null ?
                    $"enhance-{input.Edit.Format}-v1" : input.Edit.Cutout != null ?
                    $"edge-cutout-{input.Edit.Format}-v1" : $"crop-fit-{input.Edit.Format}-v1",
                Width = width, Height = height, CreatedAt = DateTimeOffset.UtcNow,
                Bytes = output, Digest = SHA256.HashData(output)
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

    private static (byte[] Bytes,int Width,int Height)? Render(byte[] bytes, bool preview, PhotoEdit? edit, int defaultEdge=1024)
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
        int uprightWidth = swap?h:w, uprightHeight = swap?w:h;
        var turn = edit?.Rotation ?? 0;
        int rotatedWidth = turn%180 == 0 ? uprightWidth : uprightHeight;
        int rotatedHeight = turn%180 == 0 ? uprightHeight : uprightWidth;
        int x = edit?.X ?? 0, y = edit?.Y ?? 0;
        int cropWidth = edit?.Width ?? rotatedWidth, cropHeight = edit?.Height ?? rotatedHeight;
        if (x+cropWidth > rotatedWidth || y+cropHeight > rotatedHeight) return null;
        var scale = Math.Min(1d,(double)(edit?.LongEdge ?? defaultEdge)/Math.Max(cropWidth,cropHeight));
        int Size(int length) => Math.Max(1,(int)Math.Round(length*scale,MidpointRounding.AwayFromZero));
        int width = Size(cropWidth), height = Size(cropHeight);
        using var output = new SKBitmap(width,height,SKColorType.Rgba8888,SKAlphaType.Premul);
        using (var canvas = new SKCanvas(output))
        {
            canvas.Clear(edit is { Format:"jpeg", Cutout:null, Enhance:null } ? SKColors.White : SKColors.Transparent);
            canvas.Scale((float)width/cropWidth,(float)height/cropHeight);
            canvas.Translate(-x,-y);
            canvas.Translate(turn is 90 or 180 ? rotatedWidth : 0,turn is 180 or 270 ? rotatedHeight : 0);
            canvas.RotateDegrees(turn);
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
        if (edit?.Cutout is {} mask && !Isolate(output,mask)) return null;
        if (edit?.Enhance is {} settings) Enhance(output,settings);
        if (edit?.Cutout is { Background: not "transparent" } fill)
            Composite(output,SKColor.Parse(fill.Background));
        else if (edit is { Format:"jpeg", Enhance:not null }) Composite(output,SKColors.White);
        var format = edit?.Format switch
        {
            "jpeg" => SKEncodedImageFormat.Jpeg,
            "webp" => SKEncodedImageFormat.Webp,
            _ => SKEncodedImageFormat.Png
        };
        using var encoded = output.Encode(format,format == SKEncodedImageFormat.Png ? 100 : edit?.Quality ?? 90);
        return encoded == null || encoded.Size > 5_000_000 ? null : (encoded.ToArray(),width,height);
    }

    // Match the browser's four-connected edge fill. Only visit each output pixel once.
    private static bool Isolate(SKBitmap bitmap, Cutout mask)
    {
        int w=bitmap.Width, h=bitmap.Height;
        var pixels=bitmap.Pixels;
        var sample=pixels[(mask.Corner>=2 ? (h-1)*w : 0)+(mask.Corner%2)*(w-1)];
        var seen=new bool[pixels.Length];
        var queue=new int[pixels.Length];
        int count=0;
        void Visit(int i)
        {
            if (seen[i]) return;
            seen[i]=true;
            var p=pixels[i];
            if (p.Alpha==0 || (sample.Alpha!=0 && Math.Abs(p.Red-sample.Red)<=mask.Tolerance &&
                Math.Abs(p.Green-sample.Green)<=mask.Tolerance && Math.Abs(p.Blue-sample.Blue)<=mask.Tolerance))
                queue[count++]=i;
        }
        for (int x=0;x<w;x++) { Visit(x); Visit((h-1)*w+x); }
        for (int y=0;y<h;y++) { Visit(y*w); Visit(y*w+w-1); }
        for (int n=0;n<count;n++)
        {
            int i=queue[n];
            pixels[i]=SKColors.Transparent;
            if (i%w>0) Visit(i-1);
            if (i%w<w-1) Visit(i+1);
            if (i>=w) Visit(i-w);
            if (i<pixels.Length-w) Visit(i+w);
        }
        if (!pixels.Any(p=>p.Alpha!=0)) return false;
        bitmap.Pixels=pixels;
        return true;
    }

    private static void Composite(SKBitmap bitmap, SKColor color)
    {
        using var canvas=new SKCanvas(bitmap);
        canvas.DrawColor(color,SKBlendMode.DstOver);
    }

    // Keep rounding and operation order in sync with Seller web's enhance.ts.
    private static void Enhance(SKBitmap bitmap, Enhancement settings)
    {
        var pixels=bitmap.Pixels;
        int w=bitmap.Width;
        static byte Clip(double value) => (byte)Math.Clamp(Math.Floor(value+0.5),0,255);
        for (int i=0;i<pixels.Length;i++)
        {
            var p=pixels[i];
            if (p.Alpha==0) continue;
            int gray=(299*p.Red+587*p.Green+114*p.Blue+500)/1000;
            byte Tone(int c) => Clip(128+settings.Brightness+
                ((c-128)*100+(c-gray)*settings.Saturation)*(100+settings.Contrast)/10000d);
            pixels[i]=new SKColor(Tone(p.Red),Tone(p.Green),Tone(p.Blue),p.Alpha);
        }
        if (settings.Sharpen>0)
        {
            var source=(SKColor[])pixels.Clone();
            for (int i=w;i<source.Length-w;i++)
            {
                if (i%w==0 || i%w==w-1) continue;
                var p=source[i];
                var l=source[i-1]; var r=source[i+1]; var t=source[i-w]; var b=source[i+w];
                if (p.Alpha!=255 || l.Alpha!=255 || r.Alpha!=255 || t.Alpha!=255 || b.Alpha!=255) continue;
                byte Sharp(int c,int sum) => Clip(c+(4*c-sum)*settings.Sharpen/400d);
                pixels[i]=new SKColor(Sharp(p.Red,l.Red+r.Red+t.Red+b.Red),
                    Sharp(p.Green,l.Green+r.Green+t.Green+b.Green),Sharp(p.Blue,l.Blue+r.Blue+t.Blue+b.Blue));
            }
        }
        bitmap.Pixels=pixels;
    }
}
