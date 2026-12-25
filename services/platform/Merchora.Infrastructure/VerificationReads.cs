using System.Data;
using Merchora.Application;
using Merchora.Domain;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed class VerificationReads(PlatformDbContext db, VerificationDecisionPolicy policy, TimeProvider clock) : IVerificationReads
{
    private sealed class Row
    {
        public Guid SellerId { get; init; }
        public Guid CaseId { get; init; }
        public string BusinessName { get; init; } = "";
        public SellerVerificationStatus Status { get; init; }
        public long Revision { get; init; }
        public DateTimeOffset CreatedAt { get; init; }
    }

    public Task<VerificationReadResult<VerificationReadPage>> ListAsync(VerificationAuthentication authentication, int size, Guid? after,
        long? grantRevision, long? declarationRevision, CancellationToken ct)
    {
        if (size is < 1 or > 50 || after == Guid.Empty) throw new ArgumentException("Invalid verification pagination.");
        return ReadAsync(authentication, grantRevision, declarationRevision, async query =>
        {
            if (after is { } cursor) query = query.Where(x => x.SellerId.CompareTo(cursor) > 0);
            var rows = await query.OrderBy(x => x.SellerId).Take(size + 1).ToListAsync(ct);
            return new VerificationReadPage(rows.Take(size).Select(Summary).ToArray(), rows.Count > size ? rows[size - 1].SellerId : null);
        }, ct);
    }

    public Task<VerificationReadResult<VerificationCaseSummary>> FindAsync(VerificationAuthentication authentication, Guid sellerId, CancellationToken ct)
        => ReadAsync<VerificationCaseSummary>(authentication, null, null, async query =>
        {
            var row = await query.SingleOrDefaultAsync(x => x.SellerId == sellerId, ct);
            return row is null ? null : Summary(row);
        }, ct);

    private async Task<VerificationReadResult<T>> ReadAsync<T>(VerificationAuthentication authentication, long? expectedGrant, long? expectedDeclaration,
        Func<IQueryable<Row>, Task<T?>> read, CancellationToken ct) where T : class
    {
        await using var transaction = await db.Database.BeginTransactionAsync(db.Database.IsNpgsql() ? IsolationLevel.RepeatableRead : IsolationLevel.Serializable, ct);
        if (db.Database.IsNpgsql()) await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
        if(await SourceCutoverFence.Quarantined(db,ct))return new(default,0,0,true);
        var actor = authentication.Actor;
        var grantRow = await db.Set<VerificationReviewerGrant>().AsNoTracking().SingleOrDefaultAsync(x => x.Issuer == actor.Issuer && x.Subject == actor.Subject, ct);
        var declarationRow = await db.Set<VerificationReviewerConflict>().AsNoTracking().SingleOrDefaultAsync(x => x.Issuer == actor.Issuer && x.Subject == actor.Subject, ct);
        var grant = grantRow is null ? null : new VerificationGrant(actor, grantRow.Active, grantRow.Revision, (VerificationPermission)grantRow.Permissions);
        var declaration = declarationRow is null ? null : new VerificationConflictDeclaration(actor,
            new(declarationRow.ReviewedByIssuer, declarationRow.ReviewedBySubject), declarationRow.Active, declarationRow.CoverageReviewed,
            declarationRow.Revision, declarationRow.PublicProfileIds, declarationRow.RelatedSellerIds);
        if (policy.AuthorizeReviewer(authentication, grant, declaration, clock.GetUtcNow()) is not null ||
            (expectedGrant is not null && expectedGrant != grant!.Revision) || (expectedDeclaration is not null && expectedDeclaration != declaration!.Revision))
            return new(default, 0, 0, true);
        var profiles = declaration!.PublicProfileIds.ToArray(); var sellers = declaration.RelatedSellerIds.ToArray();
        var query = from review in db.Set<SellerVerificationCase>().AsNoTracking()
                    join seller in db.SellerProfiles.AsNoTracking() on review.SellerId equals seller.Id
                    join tenant in db.Tenants.AsNoTracking() on seller.Id equals tenant.SellerProfileId
                    where review.Eligible && !profiles.Contains(seller.UserProfileId) && !profiles.Contains(review.SubmitterProfileId) && !sellers.Contains(seller.Id) &&
                        seller.Id != Guid.Empty && review.Id != Guid.Empty && tenant.Id != Guid.Empty && seller.UserProfileId != Guid.Empty &&
                        review.SubmitterProfileId != Guid.Empty && seller.VerificationRevision >= 0 && (int)seller.VerificationStatus >= 0 && (int)seller.VerificationStatus <= 3
                    select new Row { SellerId = seller.Id, CaseId = review.Id, BusinessName = tenant.BusinessName,
                        Status = seller.VerificationStatus, Revision = seller.VerificationRevision, CreatedAt = seller.CreatedAt };
        if (await LegacyReviewFence.Installed(db, ct)) query = query.Where(x => !db.Set<ReviewV2ManagedCase>().Any(m => m.SellerId == x.SellerId));
        var result = await read(query);
        await transaction.CommitAsync(ct);
        return new(result, grant!.Revision, declaration.Revision, false);
    }

    private static VerificationCaseSummary Summary(Row row) => new(row.SellerId, row.CaseId, row.BusinessName, row.Status.ToString(), row.Revision, row.CreatedAt);
}
