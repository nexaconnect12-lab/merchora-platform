using System.Security.Cryptography;
using Merchora.Application;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

internal sealed class PhotoApproval
{
    public Guid TenantId { get; init; }
    public Guid StoreId { get; init; }
    public Guid DraftId { get; init; }
    public int Number { get; init; }
    public int Revision { get; init; }
    public int Head { get; init; }
    public Guid Operation { get; init; }
    public Guid ProfileId { get; init; }
    public DateTimeOffset ApprovedAt { get; init; }
    public required byte[] Digest { get; init; }
}

public sealed partial class Studio
{
    private IQueryable<PhotoApproval> Approvals(Guid tenant,Guid store,Guid id) =>
        db.Set<PhotoApproval>().AsNoTracking().Where(a=>a.TenantId==tenant && a.StoreId==store && a.DraftId==id);

    public async Task<PhotoReview?> ReviewPhotos(IdentityKey actor,Guid tenant,Guid store,Guid id,CancellationToken ct)
    {
        var draft=Scoped(actor,tenant,store).Where(d=>d.Id==id);
        var member=await Editors(actor,tenant,store).Where(m=>draft.Any())
            .Select(m=>new {m.UserProfileId,m.CanApproveProducts}).SingleOrDefaultAsync(ct);
        if (member==null) return null;
        var history=await Approvals(tenant,store,id).Where(a=>draft.Any())
            .Select(a=>new ApprovalInfo(a.Number,a.Revision,a.ApprovedAt,a.ProfileId==member.UserProfileId)).ToArrayAsync(ct);
        return new(member.CanApproveProducts,history.OrderByDescending(a=>a.ApprovedAt).ThenByDescending(a=>a.Number).ToArray());
    }

    public async Task<(OriginalResult Status,ApprovalInfo? Approval)> Approve(IdentityKey actor,Guid tenant,
        Guid store,Guid id,ApprovePhoto input,CancellationToken ct)
    {
        if (!input.Valid) return (OriginalResult.Invalid,null);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        if (!await LockEditor(actor,tenant,store,ct)) return (OriginalResult.Missing,null);
        var profile=await Editors(actor,tenant,store).Where(m=>m.CanApproveProducts)
            .Select(m=>(Guid?)m.UserProfileId).SingleOrDefaultAsync(ct);
        if (profile==null) return (OriginalResult.Missing,null);
        if (db.Database.IsNpgsql())
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM \"StudioDrafts\" WHERE \"TenantId\"={tenant} AND \"StoreId\"={store} AND \"Id\"={id} FOR UPDATE",ct);
        var revision=await Scoped(actor,tenant,store).Where(d=>d.Id==id).Select(d=>d.Revision).SingleOrDefaultAsync(ct);
        if (revision==0) return (OriginalResult.Missing,null);
        var approvals=Approvals(tenant,store,id);
        var prior=await approvals.SingleOrDefaultAsync(a=>a.Operation==input.Operation,ct);
        if (prior!=null)
        {
            if (prior.ProfileId!=profile || prior.Number!=input.Number || prior.Revision!=input.Revision || prior.Head!=input.Head)
                return (OriginalResult.Conflict,null);
            return (OriginalResult.Saved,new(prior.Number,prior.Revision,prior.ApprovedAt,true));
        }
        var versions=Versions(actor,tenant,store,id);
        if (revision!=input.Revision || await versions.CountAsync(ct)!=input.Head ||
            await approvals.AnyAsync(a=>a.Number==input.Number,ct)) return (OriginalResult.Conflict,null);
        var target=await versions.Where(v=>v.Number==input.Number).Select(v=>new {v.Bytes,v.Digest}).SingleOrDefaultAsync(ct);
        if (target==null || !SHA256.HashData(target.Bytes).SequenceEqual(target.Digest)) return (OriginalResult.Missing,null);
        db.Add(new PhotoApproval {
            TenantId=tenant,StoreId=store,DraftId=id,Number=input.Number,Revision=revision,Head=input.Head,
            ProfileId=profile.Value,Operation=input.Operation,ApprovedAt=DateTimeOffset.UtcNow,Digest=target.Digest
        });
        await db.SaveChangesAsync(ct);
        var saved=await approvals.Where(a=>a.Operation==input.Operation)
            .Select(a=>new ApprovalInfo(a.Number,a.Revision,a.ApprovedAt,true)).SingleAsync(ct);
        await tx.CommitAsync(ct);
        return (OriginalResult.Saved,saved);
    }
}
