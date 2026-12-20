using Merchora.Application;
using Merchora.Domain;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

// Registered only behind the generated-fixture command gate. Authentication is server-validated.
// The connection must use the separately provisioned least-privileged verification role.
public sealed class PostgresVerificationDecisions(DbContextOptions<PlatformDbContext> options,
    VerificationDecisionPolicy policy, TimeProvider clock)
{
    public async Task<VerificationPersistenceResult> DecideAsync(VerificationDecisionRequest request,
        VerificationAuthentication authentication, CancellationToken ct = default)
    {
        static VerificationPersistenceResult Fail(VerificationPersistenceError error) => new(null, error);
        if (request is null || authentication is null || authentication.Actor is null ||
            !UserProfile.IsValidIdentity(authentication.Actor.Issuer, authentication.Actor.Subject) || request.OperationId == Guid.Empty)
            return Fail(VerificationPersistenceError.Denied);
        await using var db = new PlatformDbContext(options);
        if (!db.Database.IsNpgsql()) throw new InvalidOperationException("Verification persistence requires PostgreSQL.");
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if(await SourceCutoverFence.Quarantined(db,ct))return Fail(VerificationPersistenceError.Denied);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s'; SET LOCAL statement_timeout = '5s'", ct);
        // All decisions take locks in this order: operation, grant, declaration, seller, case.
        // Hash collisions only serialize unrelated operations; UUID equality still binds the receipt.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({request.OperationId.ToString("D")}, 0))", ct);
        var actor = authentication.Actor;
        var grant = await db.Set<VerificationReviewerGrant>().FromSqlInterpolated($"""
            SELECT * FROM "VerificationReviewerGrants" WHERE "Issuer" = {actor.Issuer} AND "Subject" = {actor.Subject} FOR SHARE
            """).AsNoTracking().SingleOrDefaultAsync(ct);
        var declaration = await db.Set<VerificationReviewerConflict>().FromSqlInterpolated($"""
            SELECT * FROM "VerificationReviewerConflicts" WHERE "Issuer" = {actor.Issuer} AND "Subject" = {actor.Subject} FOR SHARE
            """).AsNoTracking().SingleOrDefaultAsync(ct);
        var seller = await db.SellerProfiles.FromSqlInterpolated($"""
            SELECT * FROM "SellerProfiles" WHERE "Id" = {request.SellerId} FOR UPDATE
            """).AsNoTracking().SingleOrDefaultAsync(ct);
        var review = await db.Set<SellerVerificationCase>().FromSqlInterpolated($"""
            SELECT * FROM "SellerVerificationCases" WHERE "SellerId" = {request.SellerId} AND "Id" = {request.CaseId} FOR SHARE
            """).AsNoTracking().SingleOrDefaultAsync(ct);
        // These relationships have no update command and are not writable by the verification role.
        var tenant = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(x => x.SellerProfileId == request.SellerId, ct);
        var current = seller is null || review is null || tenant is null ? null : new VerificationCase(seller.Id, review.Id,
            tenant.Id, seller.UserProfileId, review.SubmitterProfileId, seller.VerificationStatus, seller.VerificationRevision,
            review.Eligible, review.ReviewCompleted && review.ReviewedRevision == seller.VerificationRevision);
        var currentGrant = grant is null ? null : new VerificationGrant(actor, grant.Active, grant.Revision, (VerificationPermission)grant.Permissions);
        var conflicts = declaration is null ? null : new VerificationConflictDeclaration(actor,
            new(declaration.ReviewedByIssuer, declaration.ReviewedBySubject), declaration.Active, declaration.CoverageReviewed,
            declaration.Revision, declaration.PublicProfileIds, declaration.RelatedSellerIds);
        // Time is sampled AFTER lock waits. No previously allowed proposal can authorize a write.
        var now = clock.GetUtcNow();
        if (await LegacyReviewFence.Managed(db, request.SellerId, ct)) return Fail(VerificationPersistenceError.Unavailable);
        if (policy.AuthorizeReviewer(authentication, currentGrant, conflicts, now) is not null)
            return Fail(VerificationPersistenceError.Denied);
        if (policy.AuthorizeRead(authentication, currentGrant, conflicts, current, now) is not null)
            return Fail(VerificationPersistenceError.Unavailable);
        var existing = await db.Set<SellerVerificationEvent>().AsNoTracking().SingleOrDefaultAsync(x => x.OperationId == request.OperationId, ct);
        if (existing is not null)
        {
            if (existing.ActorIssuer != actor.Issuer || existing.ActorSubject != actor.Subject || existing.SellerId != request.SellerId ||
                existing.CaseId != request.CaseId || existing.ExpectedRevision != request.ExpectedRevision ||
                existing.Command != (int)request.Command || existing.ReasonCode != request.ReasonCode)
                return Fail(VerificationPersistenceError.OperationConflict);
            await transaction.CommitAsync(ct);
            return new(Receipt(existing), null, true);
        }
        var evaluation = policy.Evaluate(request, current, authentication, currentGrant, conflicts, now);
        if (!evaluation.Allowed)
            return Fail(evaluation.Error switch
            {
                VerificationDecisionError.RevisionConflict => VerificationPersistenceError.RevisionConflict,
                VerificationDecisionError.AccessDenied => VerificationPersistenceError.Denied,
                VerificationDecisionError.CaseUnavailable => VerificationPersistenceError.Unavailable,
                VerificationDecisionError.InvalidTransition or VerificationDecisionError.ReviewIncomplete => VerificationPersistenceError.DecisionConflict,
                _ => VerificationPersistenceError.InvalidDecision
            });
        var proposal = evaluation.Proposal!;
        var updated = await db.SellerProfiles.Where(x => x.Id == proposal.SellerId && x.VerificationRevision == proposal.ExpectedRevision &&
                x.VerificationStatus == proposal.PreviousStatus)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.VerificationStatus, proposal.NextStatus)
                .SetProperty(x => x.VerificationRevision, proposal.NextRevision), ct);
        if (updated != 1) return Fail(VerificationPersistenceError.RevisionConflict);
        var entry = new SellerVerificationEvent
        {
            Id = Guid.NewGuid(), OperationId = proposal.OperationId, ActorIssuer = actor.Issuer, ActorSubject = actor.Subject,
            SellerId = proposal.SellerId, CaseId = proposal.CaseId, TenantId = proposal.TenantId, Command = (int)proposal.Command,
            ReasonCode = proposal.ReasonCode, PreviousStatus = proposal.PreviousStatus, NextStatus = proposal.NextStatus,
            ExpectedRevision = proposal.ExpectedRevision, NextRevision = proposal.NextRevision, DecidedAt = DatabaseTime(proposal.DecidedAt),
            AuthenticatedAt = DatabaseTime(proposal.AuthenticatedAt), Assurance = VerificationDecisionPolicy.RequiredAssurance,
            GrantRevision = proposal.GrantRevision, ConflictDeclarationRevision = proposal.ConflictDeclarationRevision
        };
        db.Add(entry);
        await db.SaveChangesAsync(ct); // Any failure/cancellation rolls back status AND audit.
        await transaction.CommitAsync(ct);
        return new(Receipt(entry), null);
    }

    private static VerificationReceipt Receipt(SellerVerificationEvent entry)
        => new(entry.Id, entry.OperationId, entry.SellerId, entry.CaseId, entry.NextRevision, entry.DecidedAt);

    // PostgreSQL stores microseconds; normalize before returning the initial receipt so exact
    // readback has identical timestamps instead of losing the final .NET 100ns tick on reload.
    private static DateTimeOffset DatabaseTime(DateTimeOffset value) => new(value.UtcTicks - value.UtcTicks % 10, TimeSpan.Zero);
}
