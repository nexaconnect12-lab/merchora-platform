using Merchora.Application;
using Merchora.Application.ReviewV2;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

// Disposable only. No root, proof reference or provider credential leaves this command.
public sealed class SourceCandidateRoots(string connection, Guid scope, OfflineReviewTrust trust,
    TimeProvider clock, ReviewV2PrivateCodec sourceKey, ReviewV2PrivateCodec challengeKey, ReviewV2PrivateCodec proofKey)
{
    private readonly PostgresReviewStore writer = new(connection, ReviewStorageRole.CandidateRoot, scope, trust,
        TimeSpan.FromMinutes(20), clock, sourceCodec: sourceKey);

    public Task<ReviewPersistenceError?> ConsumeAsync(CandidateChallengeRequest request, GeneratedCandidateCallback callback,
        CancellationToken ct = default) =>
        request?.Command is null || callback is not { Binding: not null, Authentication: not null } ||
        !proofKey.IsProofKey || challengeKey.IsProofKey
            ? Task.FromResult<ReviewPersistenceError?>(ReviewPersistenceError.Denied)
            : writer.ReservationAsync(request.Command.OperationId, callback.Binding, request.Candidate,
                request.CandidateHandle, challengeKey, request, ct, callback: callback.Authentication, proofKey: proofKey);
}

public sealed partial class PostgresReviewStore
{
    internal sealed record RootInputs(ReviewV2SourcePin Source, ReviewV2SessionPin Session, string ConsentDigest)
    {
        public override string ToString() => nameof(RootInputs);
    }

    public static string CandidateRootBinding(Guid scope, ReviewV2ProofRootRow row) =>
        $"source-candidate/1/{scope:D}/{row.ChallengeHash}/{row.CandidateSessionHash}/{row.SourceDigest}/{RootEnvelopeBinding(row)}";

    // The unique challenge FK is the durable consumption marker, including after expiry or withdrawal.
    private async Task<ReviewPersistenceError?> InsertCandidateRoot(PlatformDbContext db, ReviewV2ChallengeRow row,
        ChallengeCheck check, ReviewV2PrivateCodec key, CancellationToken ct)
    {
        if (check.Inputs is not { } inputs || check.Callback is not { } fact || !key.IsProofKey)
            return ReviewPersistenceError.Denied;
        var roots = db.Set<ReviewV2ProofRootRow>();
        if (await roots.AnyAsync(x => x.ChallengeHash == row.ChallengeHash, ct)) return ReviewPersistenceError.Conflict;
        var now = Now();
        var live = roots.Where(x => !x.Withdrawn && x.ValidUntil > now);
        if (await live.CountAsync(ct) >= 100 || await live.CountAsync(x => x.EnrollmentId == row.EnrollmentId, ct) >= 20)
            return ReviewPersistenceError.Conflict;

        var deadline = new[] { row.ValidUntil, inputs.Session.ValidUntil, inputs.Source.ValidUntil, fact.ExpiresAt,
            fact.AuthenticatedAt + VerificationDecisionPolicy.AuthenticationLifetime }.Min();
        var until = new DateTimeOffset(PgTicks(deadline), TimeSpan.Zero);
        var root = new ReviewV2MfaRoot(Guid.NewGuid(), fact.Actor, inputs.Source.HumanReference, scopeId,
            row.EnrollmentId, row.Generation, ReviewV2LifecycleFacts.SessionDigest(inputs.Session)!,
            ReviewV2LifecycleFacts.SourceDigest(inputs.Source)!, inputs.ConsentDigest, [check.Command.Action],
            fact.Client, fact.Audience, fact.Assurance, fact.AuthenticatedAt, fact.IssuedAt, fact.ExpiresAt, now, until, false);
        if (!ReviewV2LifecycleFacts.Root(root, inputs.Source, Now())) return ReviewPersistenceError.Denied;
        var saved = new ReviewV2ProofRootRow
        {
            Id = root.Id, ChallengeHash = row.ChallengeHash, EnrollmentId = row.EnrollmentId, Generation = row.Generation,
            CandidateSessionHash = inputs.Session.LocalSessionDigest, SourceDigest = root.SourceDigest, ValidUntil = until
        };
        saved.Ciphertext = key.Seal(CandidateRootBinding(scopeId, saved), root);
        roots.Add(saved);
        await db.SaveChangesAsync(ct);
        return await roots.AsNoTracking().AnyAsync(x => x.Id == saved.Id && x.ChallengeHash == saved.ChallengeHash &&
            x.EnrollmentId == saved.EnrollmentId && x.Generation == saved.Generation && x.SourceDigest == saved.SourceDigest &&
            x.CandidateSessionHash == saved.CandidateSessionHash && x.ValidUntil == until && !x.Withdrawn &&
            x.Ciphertext == saved.Ciphertext, ct) && until > Now() ? null : ReviewPersistenceError.Unavailable;
    }
}
