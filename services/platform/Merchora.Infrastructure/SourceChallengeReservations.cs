using System.Security.Cryptography;
using System.Text.Json;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Application.Sources;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Merchora.Infrastructure;

// Private disposable profiles. The original envelope is the only retry and cancellation reference.
public sealed class SourceChallengeReservations(string reserveConnection, string cancelConnection, Guid scope,
    OfflineReviewTrust trust, TimeProvider clock, ReviewV2PrivateCodec sourceKey, ReviewV2PrivateCodec challengeKey)
{
    private readonly PostgresReviewStore writer = new(reserveConnection, ReviewStorageRole.ChallengeReserve, scope,
        trust, TimeSpan.FromMinutes(20), clock, sourceCodec: sourceKey);
    private readonly PostgresReviewStore denial = new(cancelConnection, ReviewStorageRole.ChallengeCancel, scope,
        trust, TimeSpan.FromMinutes(20), clock, sourceCodec: sourceKey);

    public Task<ReviewPersistenceError?> ReserveAsync(CandidateChallengeRequest request, CandidateChallengeBinding binding,
        CancellationToken ct = default) => request?.Command is null ? Task.FromResult<ReviewPersistenceError?>(ReviewPersistenceError.Denied) :
        writer.ReservationAsync(request.Command.OperationId, binding, request.Candidate,
            request.CandidateHandle, challengeKey, request, ct);

    public Task<ReviewPersistenceError?> CancelAsync(Guid operation, CandidateChallengeBinding binding,
        ReviewV2CandidateAuthentication candidate, string handle, CancellationToken ct = default) =>
        denial.ReservationAsync(operation, binding, candidate, handle, challengeKey, null, ct);
}

public sealed partial class PostgresReviewStore
{
    private sealed record ReservedChallenge(string EnvelopeDigest, string CandidateHash, string OperatorHash,
        Guid Enrollment, long Generation, DateTimeOffset CreatedAt, DateTimeOffset ValidUntil)
    {
        public override string ToString() => nameof(ReservedChallenge);
    }

    private static string ReservationKey(Guid operation) => SourceStorageCodec.Hash($"candidate-reservation/1/{operation:D}");
    private string ReservationAad(string hash) => $"candidate-reservation/1/{schema}/{scopeId:D}/{hash}";

    private bool ReservationMatches(ReviewV2ChallengeRow row, ReviewV2PrivateCodec key, string digest,
        string candidateHash, string? operatorHash, Guid enrollment, long generation)
    {
        var saved = key.Open<ReservedChallenge>(ReservationAad(row.ChallengeHash), row.Ciphertext);
        return row.Attempts == 0 && saved.EnvelopeDigest == digest && row.BindingDigest == digest &&
            saved.CandidateHash == candidateHash && saved.OperatorHash == row.OperatorSessionHash &&
            saved.Enrollment == row.EnrollmentId && saved.Generation == row.Generation &&
            row.EnrollmentId == enrollment && row.Generation == generation && saved.ValidUntil == row.ValidUntil &&
            (operatorHash is null || operatorHash == saved.OperatorHash);
    }

    private async Task<string?> LockChallengeParticipants(PlatformDbContext db, CandidateChallengeRequest request,
        CancellationToken ct, bool replay = false)
    {
        var command = request.Command;
        var id = command.Route.EnrollmentId;
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock_shared(hashtextextended({"source-admission-budget/" + schema},0))", ct);
        var initial = await db.Set<ReviewEnrollmentRow>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.ScopeId == scopeId, ct);
        if (initial is null || initial.Generation != command.Generation || !replay && initial.Revision != command.ExpectedRevision) return null;
        var target = ReviewSnapshotCodec.Read<ReviewerEnrollment>(initial.Payload);
        if (target.Actor != request.Candidate.Actor) return null;
        var actors = new HashSet<IdentityKey> { request.Operator.Actor, target.Actor, target.ProposedBy };
        if (target.IndependentReview is { } review) actors.Add(review.Actor);
        var sets = new Dictionary<IdentityKey, SourceDependencySet>();
        foreach (var actor in actors)
        {
            var set = await SourceCompletionLocks.Binding(db, scopeId, actor, sourceCodec, ct);
            if (set is null || set.Target.Actor != actor || set.Target.ScopeId != scopeId) return null;
            sets.Add(actor, set);
        }
        // One ordered union, including any separate proposer or independent reviewer.
        foreach (var key in sets.Values.SelectMany(x => x.Pins).Select(x => SourceStorageCodec.Key(x.Key)).Distinct().Order(StringComparer.Ordinal))
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock_shared(hashtextextended({"source-root/" + schema + "/" + key},0))", ct);
        if (await Scope(db, true, ct) is null) return null;
        var authorities = await Authorities(db, actors, role == ReviewStorageRole.StepConsumer && !replay ? target.Actor : null, ct);
        if (authorities.Values.Any(x => x is null)) return null;
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"ReviewV2SubjectFences\" WHERE \"Issuer\"={target.Actor.Issuer} AND \"Subject\"={target.Actor.Subject} FOR SHARE", ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"ReviewV2Containments\" WHERE \"EnrollmentId\"={id} FOR SHARE", ct);
        var current = await db.Set<ReviewEnrollmentRow>().FromSqlInterpolated(
            $"SELECT * FROM \"ReviewEnrollments\" WHERE \"Id\"={id} FOR SHARE").AsNoTracking().SingleAsync(ct);
        if (current.Payload != initial.Payload) return null;
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"ReviewV2LifecycleSources\" WHERE \"EnrollmentId\"={id} FOR SHARE", ct);
        var op = SourceBoundSecuritySessions.LocalDigest(sets[request.Operator.Actor], request.OperatorHandle);
        var candidate = CandidateDigest(scopeId, sets[target.Actor].AdmissionDigest, request.CandidateHandle);
        var rows = await db.Set<ReviewV2SessionRow>().FromSqlInterpolated(
            $"SELECT * FROM \"ReviewV2Sessions\" WHERE \"SessionHash\" IN ({op},{candidate}) ORDER BY \"SessionHash\" COLLATE \"C\" FOR SHARE")
            .AsNoTracking().ToArrayAsync(ct);
        return rows.Length == 2 && rows.All(x => !x.Revoked && x.Epoch == 1) ? op : null;
    }

    private async Task<bool> ChallengeCapacity(PlatformDbContext db, string op, ReviewV2PrivateCodec key, CancellationToken ct)
    {
        var now = Now();
        var live = db.Set<ReviewV2ChallengeRow>().Where(x => !x.Withdrawn && x.ValidUntil > now);
        if (await live.CountAsync(ct) >= 100 || await live.CountAsync(x => x.OperatorSessionHash == op, ct) >= 20) return false;
        var recent = await db.Set<ReviewV2ChallengeRow>().AsNoTracking().Where(x => x.OperatorSessionHash == op &&
            x.ValidUntil > now.AddSeconds(-60)).Take(101).ToArrayAsync(ct);
        return recent.Length <= 100 && recent.Count(x => key.Open<ReservedChallenge>(ReservationAad(x.ChallengeHash),
            x.Ciphertext).CreatedAt >= now.AddSeconds(-60)) < 5;
    }

    internal async Task<ReviewPersistenceError?> ReservationAsync(Guid operation, CandidateChallengeBinding binding,
        ReviewV2CandidateAuthentication candidate, string handle, ReviewV2PrivateCodec key, CandidateChallengeRequest? request,
        CancellationToken ct, CandidateOperationConsent? consent = null, ReviewV2CandidateAuthentication? callback = null,
        ReviewV2PrivateCodec? proofKey = null)
    {
        var rooting = role == ReviewStorageRole.CandidateRoot;
        var deriving = role == ReviewStorageRole.CandidateStep;
        var advancing = rooting || deriving || role is ReviewStorageRole.ChallengeConsent or ReviewStorageRole.ChallengeClaim;
        var cancel = request is null;
        var profile = ReviewV2Profile.For(ReviewV2Purpose.CandidateAttestation);
        if (rooting != (callback is not null) || (rooting || deriving) != (proofKey is not null) ||
            (advancing ? cancel || (role == ReviewStorageRole.ChallengeConsent) != (consent is not null)
                : role != (cancel ? ReviewStorageRole.ChallengeCancel : ReviewStorageRole.ChallengeReserve)) ||
            operation == Guid.Empty || binding is null || candidate?.Actor is null || candidate.Client != profile.Client ||
            candidate.Audience != profile.Audience || !ReviewV2Syntax.Digest(candidate.ProviderSessionDigest) ||
            !ReviewV2Syntax.Digest(handle) || request is not null && (request.Operator?.Actor is null ||
                !ReviewV2Syntax.Digest(request.OperatorHandle))) return ReviewPersistenceError.Denied;

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        ct = timeout.Token;
        try
        {
            var stamp = key.Open<ChallengeStamp>($"candidate-eligibility/1/{schema}/{scopeId:D}", binding.Envelope);
            var digest = SourceStorageCodec.Hash(binding.Envelope);
            var hash = ReservationKey(operation);
            await using var db = Context();
            await db.Database.OpenConnectionAsync(ct);
            await ReviewPersistencePrivileges.ValidateAsync((NpgsqlConnection)db.Database.GetDbConnection(), schema, role, ct);
            await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
            await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout='2s'; SET LOCAL statement_timeout='5s'", ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({operation.ToString("D")},0))", ct);
            if (!await db.Set<SourceManagedScopeRow>().AnyAsync(x => x.ScopeId == scopeId && !x.Enabled && x.Epoch == 1, ct))
                return ReviewPersistenceError.Denied;

            string? op = null;
            SourceDependencySet? set;
            if (request is not null)
            {
                if (!advancing || rooting || deriving) await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"candidate-budget/" + schema},0))", ct);
                op = await LockChallengeParticipants(db, request, ct);
                if (op is null) return ReviewPersistenceError.Denied;
                set = await SourceCompletionLocks.Binding(db, scopeId, candidate.Actor, sourceCodec, ct);
            }
            else set = await SourceCompletionLocks.Acquire(db, schema, scopeId, candidate.Actor, sourceCodec, ct);
            if (set is null || set.Target.Actor != candidate.Actor || set.Target.ScopeId != scopeId) return ReviewPersistenceError.Denied;
            var local = CandidateDigest(scopeId, set.AdmissionDigest, handle);
            if (cancel)
            {
                // Denial requires exact possession, but survives expiry, session revocation and source withdrawal.
                var session = await db.Set<ReviewV2SessionRow>().FromSqlInterpolated(
                    $"SELECT * FROM \"ReviewV2Sessions\" WHERE \"SessionHash\"={local} FOR SHARE").AsNoTracking().SingleOrDefaultAsync(ct);
                if (session is null || session.EnrollmentId != set.Target.EnrollmentId || session.Generation != set.Target.Generation)
                    return ReviewPersistenceError.Denied;
                var pin = SessionPin(session);
                if (pin.Actor != candidate.Actor || pin.Purpose != ReviewV2Purpose.CandidateAttestation ||
                    pin.ProviderSessionDigest != candidate.ProviderSessionDigest) return ReviewPersistenceError.Denied;
            }
            var row = await db.Set<ReviewV2ChallengeRow>().SingleOrDefaultAsync(x => x.ChallengeHash == hash, ct);
            if (row is not null && !ReservationMatches(row, key, digest, local, op, set.Target.EnrollmentId, set.Target.Generation))
                return cancel ? ReviewPersistenceError.Denied : ReviewPersistenceError.OperationConflict;
            if (request is null)
            {
                if (row is null) return ReviewPersistenceError.Denied;
                if (!row.Withdrawn)
                {
                    row.Withdrawn = true;
                    await db.SaveChangesAsync(ct);
                }
            }
            else
            {
                if (row?.Withdrawn == true || !ReviewV2Wire.TryRoute("GET",
                    $"/api/admin/v2/reviewer-enrollments/{request.Command.Route.EnrollmentId:D}/transition-context", out var route))
                    return ReviewPersistenceError.Denied;
                var check = new ChallengeCheck(request, stamp, binding, key) { Callback = callback, StepKey = deriving ? proofKey : null };
                async Task<bool> Eligible()
                {
                    var result = await ReadLifecycleV2Async(route!, request.Operator, request.OperatorHandle, ct,
                        check, db);
                    if (result.Error == ReviewV2ReadError.Unavailable) throw new InvalidOperationException("Challenge projection unavailable.");
                    return result.Error is null && result.Context is not null && stamp.ValidUntil > Now();
                }
                if (!await Eligible()) return ReviewPersistenceError.Denied;
                if (advancing)
                {
                    if (row is null) return ReviewPersistenceError.Denied;
                    var failure = role switch
                    {
                        ReviewStorageRole.CandidateStep => await InsertCandidateStep(db, row, check, ct),
                        ReviewStorageRole.CandidateRoot => await InsertCandidateRoot(db, row, check, proofKey!, ct),
                        _ => await AdvanceChallengeAsync(db, row, request, stamp, consent, key, ct)
                    };
                    if (failure is not null) return failure;
                    if (!await Eligible()) return ReviewPersistenceError.Denied;
                }
                else if (row is null)
                {
                    if (!await ChallengeCapacity(db, op!, key, ct)) return ReviewPersistenceError.Conflict;
                    var until = new DateTimeOffset(PgTicks(stamp.ValidUntil), TimeSpan.Zero);
                    var saved = new ReservedChallenge(digest, local, op!, set.Target.EnrollmentId, set.Target.Generation, Now(), until);
                    db.Add(new ReviewV2ChallengeRow { ChallengeHash = hash, OperatorSessionHash = op!, EnrollmentId = saved.Enrollment,
                        Generation = saved.Generation, BindingDigest = digest, ValidUntil = until,
                        Ciphertext = key.Seal(ReservationAad(hash), saved) });
                    await db.SaveChangesAsync(ct);
                    if (!await Eligible()) return ReviewPersistenceError.Denied;
                }
            }
            await tx.CommitAsync(ct);
            return null;
        }
        catch (Exception e) when (e is NpgsqlException or DbUpdateException or InvalidOperationException or ArgumentException
            or OperationCanceledException or CryptographicException or JsonException or FormatException or OverflowException)
        {
            return ReviewPersistenceError.Unavailable;
        }
    }
}
