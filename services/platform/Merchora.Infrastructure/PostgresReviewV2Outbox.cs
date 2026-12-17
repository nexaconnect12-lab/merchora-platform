using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Merchora.Infrastructure;

public enum ReviewV2OutboxAction { Claim, Expire, Settle, Probe, Block }
public sealed record ReviewV2OutboxChange(ReviewV2OutboxAction Action, Guid LeaseToken, bool PostconditionVerified = false,
    bool DeliveryQuiescent = false, string? EvidenceDigest = null)
{
    public override string ToString() => nameof(ReviewV2OutboxChange);
}
public sealed record ReviewV2OutboxResult(ReviewPersistenceError? Error, long? Version, ReviewV2EffectSnapshot? Snapshot)
{
    public override string ToString() => nameof(ReviewV2OutboxResult);
}
// Conditional database state only, not a worker. No provider, network, session deletion or recovery execution.
public sealed class PostgresReviewV2Outbox
{
    private readonly string connection, schema;
    private readonly ReviewV2ReconciliationBudget budget;
    private readonly TimeProvider clock;
    public PostgresReviewV2Outbox(string connection, ReviewV2ReconciliationBudget budget, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(budget); ArgumentNullException.ThrowIfNull(clock);
        var s = new NpgsqlConnectionStringBuilder(connection); schema = s.SearchPath ?? "";
        var id = Regex.Match(schema, "^review_it_([a-f0-9]{32})$");
        if (!id.Success || !budget.Valid || s.Host != "127.0.0.1" || s.Port <= 1024 || s.Database != "admin_disposable" ||
            s.Username != "review_private_outbox_" + id.Groups[1].Value || s.IncludeErrorDetail || s.LogParameters || !string.IsNullOrEmpty(s.Options) ||
            s.Password is not { Length: 64 } || !Regex.IsMatch(s.Password, "^[a-fA-F0-9]{64}$")) throw new ArgumentException("Owned narrow outbox profile required.");
        s.Pooling = false; s.Timeout = 2; s.CommandTimeout = 5; this.connection = s.ConnectionString; this.budget = budget; this.clock = clock;
    }
    private PlatformDbContext Context() => new(new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql(connection).Options);
    public async Task<ReviewV2OutboxResult> ChangeAsync(Guid id, long expectedVersion, ReviewV2OutboxChange change, CancellationToken ct = default)
    {
        if (id == Guid.Empty || expectedVersion is < 0 or long.MaxValue || !Enum.IsDefined(change.Action)) return new(ReviewPersistenceError.Invalid, null, null);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(10)); ct = timeout.Token;
        try
        {
            await using var db = Context(); await db.Database.OpenConnectionAsync(ct);
            await ReviewV2LifecyclePrivileges.ValidateAsync((NpgsqlConnection)db.Database.GetDbConnection(), schema, ReviewV2PrivateRole.Outbox, ct);
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout='2s'; SET LOCAL statement_timeout='5s'", ct);
            var candidate = await db.Set<ReviewV2DenialEffectRow>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
            if (candidate is null) return new(ReviewPersistenceError.Denied, null, null);
            var target = ReviewSnapshotCodec.Read<ReviewV2EffectTarget>(candidate.TargetPayload);
            // Same root -> outbox order as the denial writer. No provider I/O under locks.
            var fence = await db.Set<ReviewV2SubjectFenceRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2SubjectFences\" WHERE \"Issuer\"={target.Target.Issuer} AND \"Subject\"={target.Target.Subject} FOR SHARE").AsNoTracking().SingleOrDefaultAsync(ct);
            var root = await db.Set<ReviewV2ContainmentRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2Containments\" WHERE \"Id\"={target.ContainmentId} FOR SHARE").AsNoTracking().SingleOrDefaultAsync(ct);
            var row = await db.Set<ReviewV2DenialEffectRow>().SingleAsync(x => x.Id == id, ct);
            if (row.Version != expectedVersion || root is null || fence is null || !fence.RecoveryBlocked) return new(ReviewPersistenceError.Conflict, null, null);
            var before = ReviewSnapshotCodec.Read<ReviewV2EffectSnapshot>(row.StatePayload);
            if (before.Target != target || row.EnrollmentId != target.EnrollmentId || row.Generation != target.Generation || row.DenialRevision != target.DenialRevision ||
                row.IdempotencyDigest != target.IdempotencyDigest || row.OperationId != target.OperationId || !ReviewV2Reconciliation.Snapshot(before, budget))
                return new(ReviewPersistenceError.Unavailable, null, null);
            var pin = new ReviewV2ContainmentPin(root.Id, root.Version, target.Target, root.EnrollmentId, root.Generation, root.PlanDigest, root.RecoveryBlocked);
            var now = clock.GetUtcNow();
            var next = change.Action switch
            {
                ReviewV2OutboxAction.Claim => ReviewV2Reconciliation.Claim(before, pin, budget, change.LeaseToken, now),
                ReviewV2OutboxAction.Expire => ReviewV2Reconciliation.Expire(before, budget, now),
                ReviewV2OutboxAction.Settle => ReviewV2Reconciliation.Settle(before, pin, budget, change.LeaseToken, now, change.PostconditionVerified, change.DeliveryQuiescent, change.EvidenceDigest ?? ""),
                ReviewV2OutboxAction.Probe => ReviewV2Reconciliation.Probe(before, pin, budget, change.PostconditionVerified, change.DeliveryQuiescent, change.EvidenceDigest ?? ""),
                ReviewV2OutboxAction.Block => ReviewV2Reconciliation.Block(before, budget), _ => null
            };
            if (next is null) return new(ReviewPersistenceError.Conflict, null, null);
            // Atomic CAS, not read-then-unconditional-write. Root/subject cannot change between this conditional statement and commit.
            var count = await db.Set<ReviewV2DenialEffectRow>().Where(x => x.Id == id && x.Version == expectedVersion &&
                db.Set<ReviewV2ContainmentRow>().Any(r => r.Id == root.Id && r.Version == root.Version && r.RecoveryBlocked) &&
                db.Set<ReviewV2SubjectFenceRow>().Any(f => f.Issuer == fence.Issuer && f.Subject == fence.Subject && f.Epoch == fence.Epoch && f.RecoveryBlocked))
                .ExecuteUpdateAsync(x => x.SetProperty(r => r.Version, expectedVersion + 1).SetProperty(r => r.StatePayload, ReviewSnapshotCodec.Write(next)), ct);
            if (count != 1) return new(ReviewPersistenceError.Conflict, null, null);
            await tx.CommitAsync(ct); return new(null, expectedVersion + 1, next);
        }
        catch (Exception e) when (e is NpgsqlException or DbUpdateException or InvalidOperationException or OperationCanceledException or System.Text.Json.JsonException)
        { return new(ReviewPersistenceError.Unavailable, null, null); }
    }
}
