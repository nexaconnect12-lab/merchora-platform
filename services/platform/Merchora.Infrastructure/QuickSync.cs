using System.Security.Cryptography;
using System.Text.Json;
using Merchora.Application;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed partial class Studio : IQuickSync
{
    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    public async Task<SyncReply> Transfer(IdentityKey actor, Guid tenant, Guid store, Guid id, SyncRequest request, CancellationToken ct)
    {
        if (id == Guid.Empty || !request.Valid) return new("invalid");
        var result = await Stage(actor, tenant, store, id, request, ct);
        if (result.State != "saved") return result;

        return await Deliver(actor, tenant, store, id, result, ct);
    }

    public async Task<SyncReply> RetryDelivery(IdentityKey actor, Guid tenant, Guid store, DraftReference item, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await LockEditor(actor,tenant,store,ct)) return new("missing");
        var revision = await Scoped(actor,tenant,store).Where(d => d.Id == item.Id)
            .Select(d => d.Revision).SingleOrDefaultAsync(ct);
        if (revision == 0) return new("missing");
        if (revision != item.Revision) return new("conflict");
        if (!await Angles(actor,tenant,store,item.Id).AnyAsync(ct)) return new("conflict");
        var result = await Deliver(actor,tenant,store,item.Id,new("saved",Revision:revision),ct);
        if (result.State == "saved") await tx.CommitAsync(ct);
        return result;
    }

    private async Task<SyncReply> Deliver(IdentityKey actor, Guid tenant, Guid store, Guid id, SyncReply result, CancellationToken ct)
    {
        // The receipt and immutable bindings commit together. A lost storage response
        // leaves a recoverable copy, never an object without a database owner.
        var pending = await Angles(actor, tenant, store, id).AsTracking()
            .Where(a => a.Pending != null).OrderBy(a => a.Slot).ToListAsync(ct);
        foreach (var angle in pending)
        {
            if (!objects.Enabled) return new("unavailable");
            if (!await Editors(actor, tenant, store).AnyAsync(ct)) return new("missing");
            if (Hash(angle.Pending!) != angle.Digest) return new("unavailable");
            if (!await objects.CreateOnly(angle.ObjectId, angle.Pending!, ct))
            {
                var stored = await objects.Get(angle.ObjectId, angle.Length, ct);
                if (stored == null || Hash(stored) != angle.Digest) return new("unavailable");
            }
            angle.Pending = null;
            await db.SaveChangesAsync(ct);
        }
        if (!await Editors(actor, tenant, store).AnyAsync(ct)) return new("missing");
        return result;
    }

    private async Task<SyncReply> Stage(IdentityKey actor, Guid tenant, Guid store, Guid id, SyncRequest r, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await LockEditor(actor, tenant, store, ct)) return new("missing");
        var profile = (await profiles.FindAsync(actor, ct))!.Id;
        var manifest = r.Primary == null
            ? Hash(JsonSerializer.SerializeToUtf8Bytes(new { r.ExpectedRevision, r.Name, r.Photos }))
            : Hash(JsonSerializer.SerializeToUtf8Bytes(new { r.ExpectedRevision, r.Name, r.Photos, r.Primary }));
        var receipts = db.Set<StudioReceipt>().Where(x => x.TenantId == tenant && x.StoreId == store &&
            x.DraftId == id && x.ProfileId == profile);
        var row = await Scoped(actor, tenant, store).AsTracking().SingleOrDefaultAsync(d => d.Id == id, ct);
        var revision = row?.Revision ?? 0;
        if (await receipts.AnyAsync(x => x.Revision == r.ExpectedRevision + 1 && x.Manifest == manifest, ct))
            return new("saved", Revision:r.ExpectedRevision + 1);

        var blocks = db.Set<StudioBlock>().Where(b => b.TenantId == tenant && b.StoreId == store && b.ProfileId == profile);
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        await blocks.Where(b => b.Expires <= now).ExecuteDeleteAsync(ct);
        var parts = blocks.Where(b => b.DraftId == id);
        if (r.Action == "discard")
        {
            await parts.ExecuteDeleteAsync(ct);
            await tx.CommitAsync(ct);
            return new("discarded");
        }
        if (revision != r.ExpectedRevision || (row != null && !await receipts.AnyAsync(ct)))
        {
            await parts.Where(b => b.Manifest == manifest).ExecuteDeleteAsync(ct);
            await tx.CommitAsync(ct);
            if (row?.PhotoRevision > r.ExpectedRevision) return new("layoutChanged");
            return new("conflict", Revision:revision, CurrentName:row?.Name);
        }
        if (row is { Confirmed:true } && row.Name != r.Name.Trim()) return new("confirmed", Revision:revision, CurrentName:row.Name);
        if (r.Photos.Length > 0 && !objects.Enabled) return new("unavailable");

        // Slots identify immutable originals. The editable layout only references slots.
        var originals = await Angles(actor, tenant, store, id).OrderBy(a => a.Slot)
            .Select(a => new Angle(a.Type,a.Length,a.Digest)).ToArrayAsync(ct);
        var order = row?.OrderedSlots(originals.Length) ?? [];
        var bound = order.Select(i => originals[i]).ToArray();
        if (r.Primary == null && !r.Photos.Take(bound.Length).SequenceEqual(bound)) return new("immutable");
        var slots = r.Photos.Select(p => Array.IndexOf(originals,p)).ToArray();
        var needed = Enumerable.Range(0,slots.Length).Where(i => slots[i] < 0).ToArray();
        if (needed.Any(i => originals.Any(p => p.Digest == r.Photos[i].Digest))) return new("invalid");
        var primary = r.Primary ?? row?.PrimaryPhoto ?? 0;
        var changed = !bound.SequenceEqual(r.Photos) || primary != (row?.PrimaryPhoto ?? 0);
        var prefix = r.Primary == null ? bound.Sum(p => p.Length) : 0;
        var total = prefix + needed.Sum(i => r.Photos[i].Length);
        var existing = await parts.OrderBy(b => b.Offset)
            .Select(b => new { b.Manifest, b.Offset, Size=b.Bytes.Length, b.Expires }).ToListAsync(ct);
        if (existing.Any(b => b.Manifest != manifest)) return new("different");
        var offset = prefix + existing.Sum(b => b.Size);
        if (r.Action == "probe")
        {
            await tx.CommitAsync(ct);
            return new("resume",offset,Needed:r.Primary == null ? null : needed);
        }
        if (r.Action == "append")
        {
            if (r.Offset != offset || r.Chunk!.Length != Math.Min(SyncRequest.Block,total-offset))
                return new("offset",offset);
            if (await blocks.SumAsync(b => (long)b.Bytes.Length,ct) + r.Chunk.Length > SyncRequest.Limit)
                return new("quota");
            db.Add(new StudioBlock { TenantId=tenant, StoreId=store, DraftId=id, ProfileId=profile,
                Manifest=manifest, Offset=offset, Bytes=r.Chunk, Expires=existing.FirstOrDefault()?.Expires ?? now+86400 });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new("resume",offset+r.Chunk.Length);
        }
        if (offset != total) return new("offset",offset);
        if (row != null && !changed && row.Name == r.Name.Trim())
            return new("saved",Revision:revision);

        if (!await Decoders.WaitAsync(0,ct)) return new("unavailable");
        try
        {
            var bytes = new byte[total-prefix];
            await foreach (var part in parts.AsNoTracking().OrderBy(b => b.Offset).AsAsyncEnumerable().WithCancellation(ct))
                part.Bytes.CopyTo(bytes,part.Offset-prefix);
            var additions = new List<StudioAngle>();
            var start = 0;
            foreach (var index in needed)
            {
                var slot = slots[index] = originals.Length + additions.Count;
                var photo = r.Photos[index];
                var data = bytes.AsSpan(start,photo.Length).ToArray();
                if (Hash(data) != photo.Digest || !ValidImage(photo.Type,data))
                {
                    await parts.ExecuteDeleteAsync(ct);
                    await tx.CommitAsync(ct);
                    return new("invalid");
                }
                additions.Add(new StudioAngle { TenantId=tenant, StoreId=store, DraftId=id, Slot=slot,
                    Type=photo.Type, Length=photo.Length, Digest=photo.Digest, Pending=data });
                start+=photo.Length;
            }
            db.AddRange(additions);
        }
        finally { Decoders.Release(); }
        if (row == null)
        {
            row = new StudioDraft { TenantId=tenant, StoreId=store, Id=id };
            db.Add(row);
        }
        Record(row,"name",row.Revision == 0 ? null : row.Name,r.Name.Trim(),row.Confirmed,row.Confirmed,"Quick capture");
        row.Name=r.Name.Trim();
        row.Revision++;
        if (changed)
        {
            row.PhotoOrder = string.Join(",", slots);
            row.PrimaryPhoto = primary;
            row.PhotoRevision = row.Revision;
        }
        db.Add(new StudioReceipt { TenantId=tenant, StoreId=store, DraftId=id, ProfileId=profile,
            Revision=row.Revision, Manifest=manifest });
        await parts.ExecuteDeleteAsync(ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new("saved",Revision:row.Revision);
    }

    private IQueryable<StudioAngle> Angles(IdentityKey actor, Guid tenant, Guid store, Guid id)
    {
        var drafts = Scoped(actor,tenant,store);
        return db.Set<StudioAngle>().Where(a => a.TenantId == tenant && a.StoreId == store && a.DraftId == id &&
            drafts.Any(d => d.Id == id));
    }

    public async Task<OriginalFile?> Photo(IdentityKey actor, Guid tenant, Guid store, Guid id, int slot, CancellationToken ct)
    {
        var draft = await Scoped(actor,tenant,store).AsNoTracking().SingleOrDefaultAsync(d => d.Id == id,ct);
        if (draft == null) return null;
        var order = draft.OrderedSlots(6);
        if (slot < 0 || slot >= order.Length) return null;
        var original = order[slot];
        var query = Angles(actor,tenant,store,id).Where(a => a.Slot == original);
        var angle = await query.AsNoTracking().SingleOrDefaultAsync(ct);
        if (angle == null || !objects.Enabled) return null;
        var bytes = angle.Pending ?? await objects.Get(angle.ObjectId,angle.Length,ct);
        if (bytes == null || bytes.Length != angle.Length || Hash(bytes) != angle.Digest ||
            !await Scoped(actor,tenant,store).AnyAsync(d => d.Id == id && d.Revision == draft.Revision,ct)) return null;
        return new(bytes,angle.Type);
    }
}
