using System.Data;
using Merchora.Application;
using Merchora.Domain;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed record VerificationCommandConnections(DbContextOptions<PlatformDbContext> Reader,
    DbContextOptions<PlatformDbContext> Receipts, DbContextOptions<PlatformDbContext> Writer);

public sealed class VerificationCommands(VerificationCommandConnections connections, VerificationDecisionPolicy policy,
    VerificationReasonCatalog reasons, TimeProvider clock) : IVerificationCommands
{
    public Task<VerificationPersistenceResult> DecideAsync(VerificationDecisionRequest request, VerificationAuthentication authentication, CancellationToken ct)
        => new PostgresVerificationDecisions(connections.Writer, policy, clock).DecideAsync(request, authentication, ct);

    public Task<VerificationCommandRead<VerificationDecisionContext>> ContextAsync(Guid sellerId, VerificationAuthentication authentication, CancellationToken ct)
        => ReadAsync(connections.Reader, sellerId, authentication, async (db, target, grant, conflicts) =>
        {
            var actions = new List<VerificationAction>();
            foreach (var command in Enum.GetValues<VerificationCommand>())
            {
                var codes = reasons.CodesFor(command).Where(code => policy.Evaluate(new(Guid.NewGuid(), sellerId, target.CaseId,
                    target.Revision, command, code), target, authentication, grant, conflicts, clock.GetUtcNow()).Allowed).ToArray();
                if (codes.Length > 0) actions.Add(new(command.ToString(), codes));
            }
            await Task.CompletedTask;
            return new VerificationDecisionContext(sellerId, target.CaseId, target.Status.ToString(), target.Revision, actions);
        }, ct);

    public Task<VerificationCommandRead<VerificationReceipt>> ReceiptAsync(Guid sellerId, Guid operationId, VerificationAuthentication authentication, CancellationToken ct)
        => ReadAsync(connections.Receipts, sellerId, authentication, async (db, target, _, _) =>
        {
            var actor = authentication.Actor;
            var entry = await db.Set<SellerVerificationEvent>().AsNoTracking().SingleOrDefaultAsync(x => x.OperationId == operationId &&
                x.SellerId == sellerId && x.CaseId == target.CaseId && x.ActorIssuer == actor.Issuer && x.ActorSubject == actor.Subject, ct);
            return entry is null ? null : new VerificationReceipt(entry.Id, entry.OperationId, entry.SellerId, entry.CaseId, entry.NextRevision, entry.DecidedAt);
        }, ct);

    private async Task<VerificationCommandRead<T>> ReadAsync<T>(DbContextOptions<PlatformDbContext> options, Guid sellerId,
        VerificationAuthentication authentication, Func<PlatformDbContext, VerificationCase, VerificationGrant?, VerificationConflictDeclaration?, Task<T?>> select,
        CancellationToken ct) where T : class
    {
        await using var db = new PlatformDbContext(options);
        if (!db.Database.IsNpgsql()) throw new InvalidOperationException("Isolated commands require PostgreSQL.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY; SET LOCAL lock_timeout = '2s'; SET LOCAL statement_timeout = '5s'", ct);
        var actor = authentication.Actor;
        var g = await db.Set<VerificationReviewerGrant>().AsNoTracking().SingleOrDefaultAsync(x => x.Issuer == actor.Issuer && x.Subject == actor.Subject, ct);
        var d = await db.Set<VerificationReviewerConflict>().AsNoTracking().SingleOrDefaultAsync(x => x.Issuer == actor.Issuer && x.Subject == actor.Subject, ct);
        var grant = g is null ? null : new VerificationGrant(actor, g.Active, g.Revision, (VerificationPermission)g.Permissions);
        var conflicts = d is null ? null : new VerificationConflictDeclaration(actor, new(d.ReviewedByIssuer, d.ReviewedBySubject), d.Active,
            d.CoverageReviewed, d.Revision, d.PublicProfileIds, d.RelatedSellerIds);
        if (policy.AuthorizeReviewer(authentication, grant, conflicts, clock.GetUtcNow()) is not null) return new(null, VerificationPersistenceError.Denied);
        if (await LegacyReviewFence.Managed(db, sellerId, ct)) return new(null, VerificationPersistenceError.Unavailable);
        var seller = await db.SellerProfiles.AsNoTracking().SingleOrDefaultAsync(x => x.Id == sellerId, ct);
        var review = await db.Set<SellerVerificationCase>().AsNoTracking().SingleOrDefaultAsync(x => x.SellerId == sellerId, ct);
        var tenant = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(x => x.SellerProfileId == sellerId, ct);
        var target = seller is null || review is null || tenant is null ? null : new VerificationCase(seller.Id, review.Id, tenant.Id,
            seller.UserProfileId, review.SubmitterProfileId, seller.VerificationStatus, seller.VerificationRevision, review.Eligible,
            review.ReviewCompleted && review.ReviewedRevision == seller.VerificationRevision);
        if (policy.AuthorizeRead(authentication, grant, conflicts, target, clock.GetUtcNow()) is not null) return new(null, VerificationPersistenceError.Unavailable);
        var value = await select(db, target!, grant, conflicts);
        if (policy.AuthorizeRead(authentication, grant, conflicts, target, clock.GetUtcNow()) is not null) return new(null, VerificationPersistenceError.Denied);
        await transaction.CommitAsync(ct);
        return new(value, value is null ? VerificationPersistenceError.Unavailable : null);
    }
}
