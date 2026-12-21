using System.Text.Json;
using System.Text.Json.Serialization;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

// Trusted synthetic callback correlation only. No protocol exchange or reusable authorization.
public sealed record GeneratedCandidateCallback(
    [property: JsonIgnore] CandidateChallengeBinding Binding,
    [property: JsonIgnore] ReviewV2CandidateAuthentication Authentication)
{
    public override string ToString() => nameof(GeneratedCandidateCallback);
}

public sealed class SourceClaimedCallbacks(string connection, Guid scope, OfflineReviewTrust trust,
    TimeProvider clock, ReviewV2PrivateCodec sourceKey, ReviewV2PrivateCodec challengeKey,
    Func<CancellationToken, Task>? beforeFinal = null)
{
    private readonly PostgresReviewStore reader = new(connection, ReviewStorageRole.ClaimedReader, scope, trust,
        TimeSpan.FromMinutes(20), clock, sourceCodec: sourceKey, beforeSourceFinal: beforeFinal);

    public async Task<bool> EligibleAsync(CandidateChallengeRequest request, GeneratedCandidateCallback callback,
        CancellationToken ct = default) =>
        callback is { Binding: not null, Authentication: not null } &&
        await reader.PreviewChallengeAsync(request, callback.Binding, challengeKey, ct, callback.Authentication) is not null;
}

public sealed partial class PostgresReviewStore
{
    private sealed record ClaimEvidence(string ConsentDigest, string BindingDigest, string Digest,
        Guid OperationId, DateTimeOffset RecordedAt)
    {
        public override string ToString() => nameof(ClaimEvidence);
    }

    private async Task<bool> ClaimedCallbackMatches(PlatformDbContext db, ChallengeCheck check,
        ReviewV2ChallengeRow row, ChallengeStamp stamp, ReviewV2SourcePin source,
        ReviewV2SessionPin session, ReviewV2SessionPin operatorPin, ReviewV2ProofBinding binding,
        DateTimeOffset? cutoff, CancellationToken ct)
    {
        var hash = row.ChallengeHash;
        if (role == ReviewStorageRole.ClaimedReader &&
            await db.Set<ReviewV2ProofRootRow>().AnyAsync(x => x.ChallengeHash == hash, ct)) return false;
        var consent = await db.Set<ReviewV2OperationConsentRow>().AsNoTracking().SingleOrDefaultAsync(x => x.ChallengeHash == hash, ct);
        var claim = await db.Set<ReviewV2ChallengeClaimRow>().AsNoTracking().SingleOrDefaultAsync(x => x.ChallengeHash == hash, ct);
        if (consent is null || claim is null || claim.ConsentDigest != consent.ConsentDigest ||
            claim.RecordedAt < consent.RecordedAt) return false;

        var reservation = check.Key.Open<ReservedChallenge>(ReservationAad(hash), row.Ciphertext);
        var choice = check.Key.Open<ConsentEvidence>($"operation-consent/1/{schema}/{scopeId:D}/{hash}", consent.Ciphertext);
        var evidence = check.Key.Open<ClaimEvidence>($"operation-claim/1/{schema}/{scopeId:D}/{hash}", claim.Ciphertext);
        if (stamp.CreatedAt > reservation.CreatedAt || reservation.CreatedAt > consent.RecordedAt ||
            !choice.Choice.Matches(check.Command) ||
            choice != new ConsentEvidence(choice.Choice, row.BindingDigest, stamp.Digest,
                check.Candidate.ProviderSessionDigest, check.Candidate.AuthenticatedAt, consent.RecordedAt) ||
            consent.ConsentDigest != SourceStorageCodec.Hash(JsonSerializer.Serialize(choice)) ||
            evidence != new ClaimEvidence(consent.ConsentDigest, row.BindingDigest, stamp.Digest,
                check.Command.OperationId, claim.RecordedAt)) return false;

        if (role is ReviewStorageRole.CandidateStep or ReviewStorageRole.StepReader or ReviewStorageRole.StepConsumer)
            return await CheckCandidateStep(db, check, row, claim, source, session, operatorPin, binding, cutoff, ct);

        if (check.Callback is not { } fact || !ReviewV2CandidateChecks.Authentication(fact, Now()) ||
            fact.Actor != check.Candidate.Actor || fact.ProviderSessionDigest != check.Candidate.ProviderSessionDigest ||
            fact.AuthenticatedAt <= claim.RecordedAt || fact.AuthenticatedAt <= check.Candidate.AuthenticatedAt) return false;
        if (role == ReviewStorageRole.CandidateRoot) check.Inputs = new(source, session, consent.ConsentDigest);
        return true;
    }
}
