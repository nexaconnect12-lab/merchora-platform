using System.Security.Cryptography;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Application.Sources;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Merchora.Infrastructure;

// Private disposable adapter. No tokens, challenge creation, proof material or operator rights.
public sealed class SourceBoundCandidateSessions
{
    private readonly PostgresReviewStore issuer;
    private readonly PostgresReviewStore sessions;

    public SourceBoundCandidateSessions(string issueConnection, string sessionConnection, Guid scope,
        OfflineReviewTrust trust, TimeProvider clock, ReviewV2PrivateCodec codec)
    {
        issuer = new(issueConnection, ReviewStorageRole.CandidateIssuer, scope, trust, TimeSpan.FromMinutes(20), clock, sourceCodec: codec);
        sessions = new(sessionConnection, ReviewStorageRole.CandidateSession, scope, trust, TimeSpan.FromMinutes(20), clock, sourceCodec: codec);
    }

    public async Task<SecuritySessionIssue> IssueAsync(ReviewV2CandidateAuthentication caller, CancellationToken ct = default)
    {
        var result = await issuer.CandidateSessionAsync(caller, null, false, ct);
        return result.Error is { } error ? new(error) : new(result.Handle!);
    }

    public async Task<ReviewPersistenceError?> ValidateAsync(ReviewV2CandidateAuthentication caller, string handle, CancellationToken ct = default) =>
        (await sessions.CandidateSessionAsync(caller, handle, false, ct)).Error;

    public async Task<ReviewPersistenceError?> RevokeAsync(ReviewV2CandidateAuthentication caller, string handle, CancellationToken ct = default) =>
        (await sessions.CandidateSessionAsync(caller, handle, true, ct)).Error;
}

public sealed partial class PostgresReviewStore
{
    private static string CandidateDigest(Guid scope, string admission, string handle) =>
        SourceStorageCodec.Hash($"candidate-session/1/{scope:D}/{admission}/{handle}");

    internal sealed record CandidateSessionResult(ReviewPersistenceError? Error,
        [property: System.Text.Json.Serialization.JsonIgnore] string? Handle = null)
    {
        public override string ToString() => nameof(CandidateSessionResult);
    }

    internal async Task<CandidateSessionResult> CandidateSessionAsync(ReviewV2CandidateAuthentication caller,
        string? handle, bool revoke, CancellationToken ct)
    {
        var issue = role == ReviewStorageRole.CandidateIssuer;
        var profile = ReviewV2Profile.For(ReviewV2Purpose.CandidateAttestation);
        var denied = new CandidateSessionResult(ReviewPersistenceError.Denied);
        if (issue && (handle is not null || revoke) || !issue && (role != ReviewStorageRole.CandidateSession || !ReviewV2Syntax.Digest(handle)) ||
            caller?.Actor is null || caller.Client != profile.Client || caller.Audience != profile.Audience ||
            !ReviewV2Syntax.Digest(caller.ProviderSessionDigest) || !revoke && !ReviewV2CandidateChecks.Authentication(caller, Now()))
            return denied;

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
            // Serialize against source supersession and withdrawal before locking authority or sessions.
            var binding = await SourceCompletionLocks.Acquire(db, schema, scopeId, caller.Actor, sourceCodec, ct);
            if (binding is null || !await db.Set<SourceManagedScopeRow>().AnyAsync(x =>
                x.ScopeId == scopeId && !x.Enabled && x.Epoch == 1, ct)) return denied;

            var target = binding.Target;
            var id = target.EnrollmentId;
            var until = binding.ValidUntil;
            // Local denial still requires the exact original participant, handle and provider session.
            // Expiry or withdrawal must not prevent that denial.
            if (!revoke)
            {
                var scope = await Scope(db, true, ct);
                var authority = await Authority(db, caller.Actor, true, issue, ct);
                if (scope is null || authority is null || authority.Active || authority.EnrollmentId != id ||
                    authority.Generation != target.Generation || scope.State != (int)ReviewPolicyState.Active || scope.ValidFrom > Now())
                    return denied;
                var fence = await db.Set<ReviewV2SubjectFenceRow>().FromSqlInterpolated(
                    $"SELECT * FROM \"ReviewV2SubjectFences\" WHERE \"Issuer\"={caller.Actor.Issuer} AND \"Subject\"={caller.Actor.Subject} FOR SHARE")
                    .AsNoTracking().SingleOrDefaultAsync(ct);
                var containment = await db.Set<ReviewV2ContainmentRow>().FromSqlInterpolated(
                    $"SELECT * FROM \"ReviewV2Containments\" WHERE \"EnrollmentId\"={id} FOR SHARE").AsNoTracking().SingleOrDefaultAsync(ct);
                var source = await db.Set<ReviewV2LifecycleSourceRow>().FromSqlInterpolated(
                    $"SELECT * FROM \"ReviewV2LifecycleSources\" WHERE \"EnrollmentId\"={id} FOR SHARE").AsNoTracking().SingleOrDefaultAsync(ct);
                if (fence is null || fence.RecoveryBlocked || containment is null || containment.RecoveryBlocked ||
                    containment.Generation != target.Generation || source is null || source.Generation != target.Generation ||
                    source.Withdrawn || source.WithdrawalEpoch != 0 ||
                    !await db.Set<ReviewV2LifecycleStateRow>().AnyAsync(x => x.EnrollmentId == id && x.Generation == target.Generation, ct))
                    return denied;
                var enrollment = ReviewSnapshotCodec.Read<ReviewerEnrollment>(await db.Set<ReviewEnrollmentRow>()
                    .Where(x => x.Id == id).Select(x => x.Payload).SingleAsync(ct));
                if (enrollment.ReauthenticateAfter is { } cutoff && caller.AuthenticatedAt <= cutoff) return denied;
                var action = enrollment.State switch
                {
                    ReviewerEnrollmentState.IdentityBound => ReviewerLifecycleAction.ValidateMfa,
                    ReviewerEnrollmentState.MfaValidated => ReviewerLifecycleAction.Review,
                    ReviewerEnrollmentState.IndependentlyReviewed => ReviewerLifecycleAction.Activate,
                    _ => (ReviewerLifecycleAction?)null
                };
                var bundle = await SourceManagedReadGuard.CurrentBundle(db, scopeId, authority, sourceCodec, Now(), ct);
                var pin = ReviewSnapshotCodec.Read<ReviewV2SourcePin>(source.PinPayload);
                if (action is null || bundle is null || bundle.Actions.IsDefaultOrEmpty || !bundle.Actions.Contains(action.Value) ||
                    pin.Target != caller.Actor || pin.HumanReference != target.Human.Reference || pin.ScopeId != scopeId ||
                    pin.ProvenanceId != bundle.Id || source.Version != pin.Version || pin.Version != bundle.Revision ||
                    pin.WithdrawalEpoch != 0 || !ReviewV2LifecycleFacts.CurrentSource(pin, Now()) ||
                    pin.ValidFrom != bundle.ValidFrom || pin.ValidUntil != bundle.ValidUntil ||
                    !await db.Set<SourceAssertionRow>().AnyAsync(x => x.OperationId == bundle.OperationId &&
                        x.SourceId == pin.SourceEnrollmentId && x.Generation == pin.Generation &&
                        x.Kind == (int)SourceClaim.Identity && x.Digest == bundle.IdentityDigest, ct)) return denied;
                until = new[] { until, scope.ValidUntil, caller.ExpiresAt,
                    caller.AuthenticatedAt + VerificationDecisionPolicy.AuthenticationLifetime }.Min();
                until = new DateTimeOffset(PgTicks(until), TimeSpan.Zero);
            }

            if (issue) handle = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
            var hash = CandidateDigest(scopeId, binding.AdmissionDigest, handle!);
            if (issue)
            {
                var now = Now();
                if (await db.Set<ReviewV2SessionRow>().CountAsync(x => x.EnrollmentId == id && x.Generation == target.Generation &&
                    !x.Revoked && x.ValidUntil > now, ct) >= 20) return denied;
                var pin = new ReviewV2SessionPin(ReviewV2SessionPin.Version, caller.Actor, ReviewV2Purpose.CandidateAttestation,
                    profile.Client, caller.ProviderSessionDigest, hash, 1, now, until, false);
                if (!ReviewV2LifecycleFacts.LiveSession(pin, now)) return denied;
                db.Add(new ReviewV2SessionRow { SessionHash = hash, EnrollmentId = id, Generation = target.Generation,
                    Epoch = 1, ValidUntil = until, PinPayload = ReviewSnapshotCodec.Write(pin) });
                await db.SaveChangesAsync(ct);
            }
            else
            {
                var row = await db.Set<ReviewV2SessionRow>().FromSqlInterpolated(
                    $"SELECT * FROM \"ReviewV2Sessions\" WHERE \"SessionHash\"={hash} FOR UPDATE").SingleOrDefaultAsync(ct);
                if (row is null || row.EnrollmentId != id || row.Generation != target.Generation) return denied;
                var pin = SessionPin(row);
                if (pin.Actor != caller.Actor || pin.Purpose != ReviewV2Purpose.CandidateAttestation ||
                    pin.Client != caller.Client || pin.ProviderSessionDigest != caller.ProviderSessionDigest) return denied;
                if (!revoke) until = new[] { until, pin.ValidUntil }.Min();
                if (!revoke && (row.Epoch != 1 || !ReviewV2LifecycleFacts.LiveSession(pin, Now()))) return denied;
                if (revoke && !row.Revoked)
                {
                    row.Revoked = true;
                    row.Epoch = checked(row.Epoch + 1);
                    await db.SaveChangesAsync(ct);
                }
            }
            var final = Now();
            if (!revoke && (until <= final || !ReviewV2CandidateChecks.Authentication(caller, final))) return denied;
            await tx.CommitAsync(ct);
            return new(null, issue ? handle : null);
        }
        catch (Exception e) when (e is NpgsqlException or DbUpdateException or InvalidOperationException or ArgumentException
            or OperationCanceledException or CryptographicException or System.Text.Json.JsonException or FormatException or OverflowException)
        {
            return new(ReviewPersistenceError.Unavailable);
        }
    }
}
