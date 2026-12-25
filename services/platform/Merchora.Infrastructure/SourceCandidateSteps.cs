using Merchora.Application;
using Merchora.Application.ReviewV2;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

// The sealed reservation fixes the reference. No proof or handle is released.
public sealed class SourceCandidateSteps(string connection, Guid scope, OfflineReviewTrust trust,
    TimeProvider clock, ReviewV2PrivateCodec sourceKey, ReviewV2PrivateCodec challengeKey, ReviewV2PrivateCodec proofKey)
{
    private readonly PostgresReviewStore writer = new(connection, ReviewStorageRole.CandidateStep, scope, trust,
        TimeSpan.FromMinutes(20), clock, sourceCodec: sourceKey);

    public Task<ReviewPersistenceError?> DeriveAsync(CandidateChallengeRequest request, CandidateChallengeBinding binding,
        CancellationToken ct = default) =>
        request?.Command?.MfaAttestation is not { IsInitialized: true } || request.Command.IdentityAttestation is not null ||
        !proofKey.IsProofKey || challengeKey.IsProofKey
            ? Task.FromResult<ReviewPersistenceError?>(ReviewPersistenceError.Denied)
            : writer.ReservationAsync(request.Command.OperationId, binding, request.Candidate,
                request.CandidateHandle, challengeKey, request, ct, proofKey: proofKey);
}

public sealed partial class PostgresReviewStore
{
    public static string CandidateStepBinding(Guid scope, ReviewV2ProofStepRow row) =>
        $"source-step/1/{scope:D}/{row.RootId:D}/{row.OperatorSessionHash}/{row.SourceDigest}/{StepEnvelopeBinding(row)}";

    // Reopen the exact root on both passes. The second pass validates the original derived step.
    private async Task<bool> CheckCandidateStep(PlatformDbContext db, ChallengeCheck check, ReviewV2ChallengeRow challenge,
        ReviewV2ChallengeClaimRow claim, ReviewV2SourcePin source, ReviewV2SessionPin candidate,
        ReviewV2SessionPin session, ReviewV2ProofBinding binding, DateTimeOffset? cutoff, CancellationToken ct)
    {
        var row = await db.Set<ReviewV2ProofRootRow>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.ChallengeHash == challenge.ChallengeHash, ct);
        if (row is null || row.Withdrawn || row.EnrollmentId != binding.EnrollmentId || row.Generation != binding.Generation ||
            row.CandidateSessionHash != candidate.LocalSessionDigest || row.SourceDigest != ReviewV2LifecycleFacts.SourceDigest(source) ||
            row.ValidUntil > challenge.ValidUntil || row.ValidUntil > candidate.ValidUntil ||
            check.StepKey is not { IsProofKey: true } key || check.Command.MfaAttestation is not { } reference) return false;

        var root = key.Open<ReviewV2MfaRoot>(CandidateRootBinding(scopeId, row), row.Ciphertext);
        var now = Now();
        if (!ReviewV2LifecycleFacts.Root(root, source, now) || root.Id != row.Id || root.ValidUntil != row.ValidUntil ||
            root.CandidateSessionDigest != ReviewV2LifecycleFacts.SessionDigest(candidate) || root.ConsentDigest != claim.ConsentDigest ||
            root.AuthenticatedAt <= claim.RecordedAt || root.AuthenticatedAt <= check.Candidate.AuthenticatedAt ||
            root.AllowedActions.Length != 1 || root.AllowedActions[0] != binding.Action) return false;

        if (role is ReviewStorageRole.StepReader or ReviewStorageRole.StepConsumer)
            return await StoredStepMatches(db, check, key, root, source, session, binding, reference, cutoff, ct);

        if (check.Step is null)
        {
            var until = new[] { now.AddSeconds(120), root.ValidUntil, session.ValidUntil, source.ValidUntil }.Min();
            if (!ReviewV2LifecycleFacts.TryDeriveMfa(root, source, session, binding, reference, now, until, out var step))
                return false;
            check.Step = step;
        }
        return ReviewV2LifecycleFacts.MfaStep(check.Step, root, source, session,
            new(reference, binding, now, cutoff), cutoff);
    }

    private async Task<ReviewPersistenceError?> InsertCandidateStep(PlatformDbContext db, ReviewV2ChallengeRow challenge,
        ChallengeCheck check, CancellationToken ct)
    {
        if (check.Step is not { } step || check.StepKey is not { } key) return ReviewPersistenceError.Denied;
        var steps = db.Set<ReviewV2ProofStepRow>();
        // A consumed or withdrawn reference still occupies its primary key. Never replace a step.
        if (await steps.AnyAsync(x => x.RootId == step.RootId || x.ReferenceDigest == step.ReferenceDigest, ct))
            return ReviewPersistenceError.Conflict;
        var now = Now();
        var live = steps.Where(x => !x.Withdrawn && x.ValidUntil > now);
        if (await live.CountAsync(ct) >= 100 ||
            await live.CountAsync(x => x.OperatorSessionHash == challenge.OperatorSessionHash, ct) >= 20)
            return ReviewPersistenceError.Conflict;
        var row = new ReviewV2ProofStepRow
        {
            ReferenceDigest = step.ReferenceDigest, RootId = step.RootId, Kind = 1, SourceDigest = step.SourceDigest,
            OperatorSessionHash = challenge.OperatorSessionHash, EnrollmentId = challenge.EnrollmentId,
            Generation = challenge.Generation, ValidUntil = step.Fact.ValidUntil
        };
        row.Ciphertext = key.Seal(CandidateStepBinding(scopeId, row), step);
        steps.Add(row);
        await db.SaveChangesAsync(ct);
        return await steps.AsNoTracking().AnyAsync(x => x.ReferenceDigest == row.ReferenceDigest && x.RootId == row.RootId &&
            x.Kind == 1 && !x.Withdrawn && x.SourceDigest == row.SourceDigest && x.OperatorSessionHash == row.OperatorSessionHash &&
            x.EnrollmentId == row.EnrollmentId && x.Generation == row.Generation && x.ValidUntil == row.ValidUntil &&
            x.Ciphertext == row.Ciphertext, ct) ? null : ReviewPersistenceError.Unavailable;
    }
}
