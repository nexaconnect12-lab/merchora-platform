using Merchora.Application;
using Merchora.Application.ReviewV2;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

// Disposable projection only. Each snapshot reads the persisted proof without deriving a replacement.
public sealed class SourceCandidateStepReader(string connection, Guid scope, OfflineReviewTrust trust,
    TimeProvider clock, ReviewV2PrivateCodec sourceKey, ReviewV2PrivateCodec challengeKey,
    ReviewV2PrivateCodec proofKey, Func<CancellationToken, Task>? beforeFinal = null)
{
    private readonly PostgresReviewStore reader = new(connection, ReviewStorageRole.StepReader, scope, trust,
        TimeSpan.FromMinutes(20), clock, sourceCodec: sourceKey, beforeSourceFinal: beforeFinal);

    public async Task<bool> EligibleAsync(CandidateChallengeRequest request, CandidateChallengeBinding binding,
        CancellationToken ct = default) =>
        binding is not null && await reader.PreviewChallengeAsync(request, binding, challengeKey, ct, stepKey: proofKey) is not null;
}

public sealed partial class PostgresReviewStore
{
    private async Task<bool> StoredStepMatches(PlatformDbContext db, ChallengeCheck check, ReviewV2PrivateCodec key, ReviewV2MfaRoot root,
        ReviewV2SourcePin source, ReviewV2SessionPin session, ReviewV2ProofBinding binding,
        ReviewV2AttestationReference reference, DateTimeOffset? cutoff, CancellationToken ct)
    {
        var digest = ReviewV2LifecycleFacts.ReferenceDigest(reference);
        var row = await db.Set<ReviewV2ProofStepRow>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.ReferenceDigest == digest, ct);
        if (row is null || row.Kind != 1 || row.Withdrawn || row.ValidUntil <= Now() ||
            row.RootId != root.Id || row.EnrollmentId != binding.EnrollmentId || row.Generation != binding.Generation ||
            row.SourceDigest != root.SourceDigest || row.OperatorSessionHash != session.LocalSessionDigest ||
            await db.Set<ReviewV2ConsumptionRow>().AnyAsync(x => x.ReferenceDigest == digest, ct)) return false;

        var step = key.Open<ReviewV2MfaStep>(CandidateStepBinding(scopeId, row), row.Ciphertext);
        if (step.Fact?.ValidUntil != row.ValidUntil ||
            !ReviewV2LifecycleFacts.MfaStep(step, root, source, session, new(reference, binding, Now(), cutoff), cutoff)) return false;
        if (role == ReviewStorageRole.StepConsumer)
        {
            check.Step = step;
            check.Root = root;
        }
        return true;
    }
}
