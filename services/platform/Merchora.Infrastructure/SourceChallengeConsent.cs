using System.Text.Json;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

// A deliberate candidate choice about one displayed operation, separate from ongoing source consent.
public sealed record CandidateOperationConsent(string Version, Guid OperationId, Guid EnrollmentId, long Generation,
    long ExpectedRevision, ReviewerLifecycleAction Action, string AuthorityBindingDigest, bool Confirmed)
{
    public const string CurrentVersion = "candidate-operation-consent/1";
    public override string ToString() => nameof(CandidateOperationConsent);

    internal bool Matches(ReviewV2LifecycleCommand command) => Confirmed && Version == CurrentVersion &&
        OperationId == command.OperationId && EnrollmentId == command.Route.EnrollmentId &&
        Generation == command.Generation && ExpectedRevision == command.ExpectedRevision &&
        Action == command.Action && AuthorityBindingDigest == command.AuthorityBindingDigest;
}

// Private disposable commands. A successful claim never returns a provider credential or proof.
public sealed class SourceChallengeConsent(string consentConnection, string claimConnection, Guid scope,
    OfflineReviewTrust trust, TimeProvider clock, ReviewV2PrivateCodec sourceKey, ReviewV2PrivateCodec challengeKey)
{
    private readonly PostgresReviewStore recorder = new(consentConnection, ReviewStorageRole.ChallengeConsent, scope,
        trust, TimeSpan.FromMinutes(20), clock, sourceCodec: sourceKey);
    private readonly PostgresReviewStore consumer = new(claimConnection, ReviewStorageRole.ChallengeClaim, scope,
        trust, TimeSpan.FromMinutes(20), clock, sourceCodec: sourceKey);

    public Task<ReviewPersistenceError?> ConsentAsync(CandidateChallengeRequest request, CandidateChallengeBinding binding,
        CandidateOperationConsent choice, CancellationToken ct = default) =>
        request?.Command is null || choice is null || !choice.Matches(request.Command)
            ? Task.FromResult<ReviewPersistenceError?>(ReviewPersistenceError.Denied)
            : recorder.ReservationAsync(request.Command.OperationId, binding, request.Candidate,
                request.CandidateHandle, challengeKey, request, ct, choice);

    public Task<ReviewPersistenceError?> ClaimAsync(CandidateChallengeRequest request, CandidateChallengeBinding binding,
        CancellationToken ct = default) => request?.Command is null ? Task.FromResult<ReviewPersistenceError?>(ReviewPersistenceError.Denied) :
        consumer.ReservationAsync(request.Command.OperationId, binding, request.Candidate,
            request.CandidateHandle, challengeKey, request, ct);
}

public sealed partial class PostgresReviewStore
{
    private sealed record ConsentEvidence(CandidateOperationConsent Choice, string EnvelopeDigest, string ChallengeDigest,
        string ProviderSessionDigest, DateTimeOffset AuthenticatedAt, DateTimeOffset RecordedAt)
    {
        public override string ToString() => nameof(ConsentEvidence);
    }

    // The caller holds the operation lock, participant roots, authority and session locks through commit.
    private async Task<ReviewPersistenceError?> AdvanceChallengeAsync(PlatformDbContext db, ReviewV2ChallengeRow row,
        CandidateChallengeRequest request, ChallengeStamp stamp, CandidateOperationConsent? choice,
        ReviewV2PrivateCodec key, CancellationToken ct)
    {
        var hash = row.ChallengeHash;
        if (await db.Set<ReviewV2ChallengeClaimRow>().AnyAsync(x => x.ChallengeHash == hash, ct))
            return ReviewPersistenceError.Conflict;
        var original = await db.Set<ReviewV2OperationConsentRow>().AsNoTracking().SingleOrDefaultAsync(x => x.ChallengeHash == hash, ct);
        var now = Now();
        var aad = $"operation-consent/1/{schema}/{scopeId:D}/{hash}";
        ConsentEvidence Evidence(CandidateOperationConsent confirmed, DateTimeOffset recorded) =>
            new(confirmed, row.BindingDigest, stamp.Digest, request.Candidate.ProviderSessionDigest,
                request.Candidate.AuthenticatedAt, recorded);

        if (original is null)
        {
            if (role != ReviewStorageRole.ChallengeConsent || choice is null || !choice.Matches(request.Command))
                return ReviewPersistenceError.Denied;
            var evidence = Evidence(choice, now);
            db.Add(new ReviewV2OperationConsentRow
            {
                ChallengeHash = hash, RecordedAt = now,
                ConsentDigest = SourceStorageCodec.Hash(JsonSerializer.Serialize(evidence)),
                Ciphertext = key.Seal(aad, evidence)
            });
        }
        else
        {
            var evidence = key.Open<ConsentEvidence>(aad, original.Ciphertext);
            if (original.RecordedAt > now || original.RecordedAt < stamp.CreatedAt ||
                !evidence.Choice.Matches(request.Command) || evidence != Evidence(evidence.Choice, original.RecordedAt) ||
                original.ConsentDigest != SourceStorageCodec.Hash(JsonSerializer.Serialize(evidence)))
                return ReviewPersistenceError.Denied;
            if (role == ReviewStorageRole.ChallengeConsent)
                return choice == evidence.Choice ? null : ReviewPersistenceError.OperationConflict;
            if (role != ReviewStorageRole.ChallengeClaim) return ReviewPersistenceError.Denied;
            db.Add(new ReviewV2ChallengeClaimRow
            {
                ChallengeHash = hash, ConsentDigest = original.ConsentDigest, RecordedAt = now,
                Ciphertext = key.Seal($"operation-claim/1/{schema}/{scopeId:D}/{hash}",
                    new { original.ConsentDigest, row.BindingDigest, stamp.Digest, request.Command.OperationId, RecordedAt = now })
            });
        }
        await db.SaveChangesAsync(ct);
        return null;
    }
}
