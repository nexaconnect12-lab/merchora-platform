using System.Security.Cryptography;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Merchora.Infrastructure;

// Only the private caller receives the local handle. Never serialize it as a wire response.
public sealed class SecuritySessionIssue
{
    internal SecuritySessionIssue(ReviewPersistenceError error) => Error = error;
    internal SecuritySessionIssue(string handle) => Handle = handle;
    public ReviewPersistenceError? Error { get; }
    [System.Text.Json.Serialization.JsonIgnore]
    public string? Handle { get; }
    public override string ToString() => nameof(SecuritySessionIssue);
}

public sealed class SourceBoundSecuritySessionIssuer(string connection, Guid scope, OfflineReviewTrust trust,
    TimeProvider clock, ReviewV2PrivateCodec codec)
{
    private readonly PostgresReviewStore store = new(connection, ReviewStorageRole.ManagedSessionIssuer, scope, trust,
        TimeSpan.FromMinutes(20), clock, sourceCodec: codec);

    public Task<SecuritySessionIssue> IssueAsync(ReviewV2CallerFacts caller, CancellationToken ct = default) =>
        store.IssueSecuritySessionAsync(caller, ct);
}

public sealed partial class PostgresReviewStore
{
    internal async Task<SecuritySessionIssue> IssueSecuritySessionAsync(ReviewV2CallerFacts caller, CancellationToken ct)
    {
        if (role != ReviewStorageRole.ManagedSessionIssuer || caller is null || !WebCaller(caller))
            return new(ReviewPersistenceError.Denied);

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        ct = deadline.Token;
        try
        {
            await using var db = Context();
            await db.Database.OpenConnectionAsync(ct);
            await ReviewPersistencePrivileges.ValidateAsync((NpgsqlConnection)db.Database.GetDbConnection(), schema, role, ct);
            await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
            await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout='2s'; SET LOCAL statement_timeout='5s'", ct);
            var binding = await SourceCompletionLocks.Acquire(db, schema, scopeId, caller.Actor, sourceCodec, ct);
            if (binding is null) return new(ReviewPersistenceError.Denied);
            var scope = await Scope(db, true, ct);
            // Serialize the live-session limit per scoped enrollment, after source guards.
            var authority = await Authority(db, caller.Actor, true, true, ct);
            if (scope is null || authority is null ||
                !await SourceManagedReadGuard.Current(db, scopeId, authority, sourceCodec, Now(), ct))
                return new(ReviewPersistenceError.Denied);

            var now = Now();
            if (!SecurityEligible(caller, authority, scope, binding, now) || caller.IssuedAt > now || caller.AuthenticatedAt > now ||
                await db.Set<ReviewV2SessionRow>().CountAsync(x => x.EnrollmentId == authority.EnrollmentId &&
                    x.Generation == authority.Generation && !x.Revoked && x.ValidUntil > now, ct) >= 20)
                return new(ReviewPersistenceError.Denied);

            var until = new[] { caller.ExpiresAt, caller.AuthenticatedAt + VerificationDecisionPolicy.AuthenticationLifetime,
                authority.ValidUntil, authority.CoverageValidUntil, scope.ValidUntil, binding.ValidUntil }.Min();
            until = new DateTimeOffset(PgTicks(until), TimeSpan.Zero);
            var handle = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
            var hash = SourceBoundSecuritySessions.LocalDigest(binding, handle);
            var pin = new ReviewV2SessionPin(ReviewV2SessionPin.Version, caller.Actor, caller.Purpose, caller.Client,
                caller.SessionDigest, hash, 1, now, until, false);
            if (!ReviewV2LifecycleFacts.LiveSession(pin, now)) return new(ReviewPersistenceError.Denied);
            db.Add(new ReviewV2SessionRow
            {
                SessionHash = hash, EnrollmentId = authority.EnrollmentId, Generation = authority.Generation,
                Epoch = 1, ValidUntil = until, PinPayload = ReviewSnapshotCodec.Write(pin)
            });
            await db.SaveChangesAsync(ct);
            // An insert may itself wait. Expiry during that wait must roll the row back.
            var final = Now();
            if (!ReviewV2LifecycleFacts.LiveSession(pin, final) || !SecurityEligible(caller, authority, scope, binding, final))
                return new(ReviewPersistenceError.Denied);
            await tx.CommitAsync(ct);
            return new(handle);
        }
        catch (Exception e) when (e is NpgsqlException or DbUpdateException or InvalidOperationException or ArgumentException
            or OperationCanceledException or CryptographicException or System.Text.Json.JsonException or FormatException or OverflowException)
        {
            return new(ReviewPersistenceError.Unavailable);
        }
    }
}
