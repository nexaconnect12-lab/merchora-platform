using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Application.Sources;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Merchora.Infrastructure;

// Generated private handles only. No login, session issuance, bearer retrieval or runtime registration.
public sealed class SourceBoundSecuritySessions(string connection, Guid scope, OfflineReviewTrust trust,
    TimeProvider clock, ReviewV2PrivateCodec codec)
{
    private readonly PostgresReviewStore store = new(connection, ReviewStorageRole.ManagedSession, scope, trust,
        TimeSpan.FromMinutes(20), clock, sourceCodec: codec);

    public static string LocalDigest(SourceDependencySet binding, string handle)
    {
        if (!SourceDependencyGuard.SetShape(binding) || !ReviewV2Syntax.Digest(handle))
            throw new ArgumentException("Exact participant and private handle required.");
        return SourceStorageCodec.Hash($"security-session/1/{binding.Target.ScopeId:D}/{binding.AdmissionDigest}/{handle}");
    }

    public Task<ReviewPersistenceError?> ValidateAsync(ReviewV2CallerFacts caller, string handle, CancellationToken ct = default) =>
        store.SecuritySessionAsync(caller, handle, false, ct);

    public Task<ReviewPersistenceError?> RevokeAsync(ReviewV2CallerFacts caller, string handle, CancellationToken ct = default) =>
        store.SecuritySessionAsync(caller, handle, true, ct);
}

public sealed partial class PostgresReviewStore
{
    private bool SecurityEligible(ReviewV2CallerFacts caller, ReviewAuthority authority, ReviewScopeRow scope,
        SourceDependencySet binding, DateTimeOffset now)
    {
        var participant = new ReviewParticipant(new(caller.Actor, caller.Audience, caller.Client, caller.Assurance,
            caller.AuthenticatedAt, caller.IssuedAt, caller.ExpiresAt, true, true, VerificationPermission.None),
            caller.Roles.Capabilities, authority);
        return WebCaller(caller) && caller.ExpiresAt > now &&
            scope.State == (int)ReviewPolicyState.Active && scope.ValidFrom <= now && now < scope.ValidUntil &&
            binding.ValidFrom <= now && now < binding.ValidUntil &&
            new[] { ReviewCapability.ManageEnrollment, ReviewCapability.ApproveEnrollment, ReviewCapability.SuspendAuthority }
                .Any(capability => trust.Acting(participant, scopeId, capability, now));
    }

    internal async Task<ReviewPersistenceError?> SecuritySessionAsync(ReviewV2CallerFacts caller, string handle, bool revoke, CancellationToken ct)
    {
        var profile = ReviewV2Profile.For(ReviewV2Purpose.SecurityManagement);
        if (role != ReviewStorageRole.ManagedSession || caller?.Actor is null || caller.Purpose != ReviewV2Purpose.SecurityManagement ||
            caller.Client != profile.Client || caller.Audience != profile.Audience || !ReviewV2Syntax.Digest(caller.SessionDigest) ||
            !ReviewV2Syntax.Digest(handle) || (!revoke && !WebCaller(caller))) return ReviewPersistenceError.Denied;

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
            // Same admission and root order as review writes. Reload eligibility after all waits.
            var binding = await SourceCompletionLocks.Acquire(db, schema, scopeId, caller.Actor, sourceCodec, ct);
            if (binding is null || !await db.Set<SourceManagedScopeRow>().AnyAsync(x =>
                x.ScopeId == scopeId && !x.Enabled && x.Epoch == 1, ct)) return ReviewPersistenceError.Denied;
            var scope = revoke ? null : await Scope(db, true, ct);
            var authority = revoke ? null : await Authority(db, caller.Actor, true, false, ct);
            var hash = SourceBoundSecuritySessions.LocalDigest(binding, handle);
            var row = await db.Set<ReviewV2SessionRow>().FromSqlInterpolated(
                $"SELECT * FROM \"ReviewV2Sessions\" WHERE \"SessionHash\"={hash} FOR UPDATE").SingleOrDefaultAsync(ct);
            if (row is null || row.EnrollmentId != binding.Target.EnrollmentId || row.Generation != binding.Target.Generation)
                return ReviewPersistenceError.Denied;
            var pin = SessionPin(row);
            if (pin.Actor != caller.Actor || pin.Purpose != caller.Purpose || pin.Client != caller.Client ||
                pin.ProviderSessionDigest != caller.SessionDigest) return ReviewPersistenceError.Denied;

            if (revoke)
            {
                // Denial survives consent withdrawal, token expiry and loss of a grant. Never re-enable or extend.
                if (!row.Revoked)
                {
                    row.Revoked = true;
                    row.Epoch = checked(row.Epoch + 1);
                    await db.SaveChangesAsync(ct);
                }
            }
            else
            {
                if (authority is null || scope is null || row.Epoch != 1 ||
                    !await SourceManagedReadGuard.Current(db, scopeId, authority, sourceCodec, Now(), ct))
                    return ReviewPersistenceError.Denied;
                var now = Now();
                if (!ReviewV2LifecycleFacts.LiveSession(pin, now) || !SecurityEligible(caller, authority, scope, binding, now)) return ReviewPersistenceError.Denied;
            }
            await tx.CommitAsync(ct);
            return null;
        }
        catch (Exception e) when (e is NpgsqlException or DbUpdateException or InvalidOperationException or ArgumentException
            or OperationCanceledException or System.Security.Cryptography.CryptographicException or System.Text.Json.JsonException
            or FormatException or OverflowException)
        {
            return ReviewPersistenceError.Unavailable;
        }
    }
}
