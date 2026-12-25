using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Application.Sources;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

// Disposable private preview only. No broker state, proof, consent or operation reservation.
public sealed record CandidateChallengeRequest(
    [property: JsonIgnore] ReviewV2LifecycleCommand Command,
    [property: JsonIgnore] ReviewV2CallerFacts Operator,
    [property: JsonIgnore] string OperatorHandle,
    [property: JsonIgnore] ReviewV2CandidateAuthentication Candidate,
    [property: JsonIgnore] string CandidateHandle)
{
    public override string ToString() => nameof(CandidateChallengeRequest);
}

public sealed class CandidateChallengeBinding
{
    internal CandidateChallengeBinding(string envelope) => Envelope = envelope;
    internal string Envelope { get; }
    public override string ToString() => nameof(CandidateChallengeBinding);
}

public sealed class SourceBoundCandidateChallenges(string connection, Guid scope, OfflineReviewTrust trust,
    TimeProvider clock, ReviewV2PrivateCodec sourceKey, ReviewV2PrivateCodec challengeKey,
    Func<CancellationToken, Task>? beforeFinal = null)
{
    private readonly PostgresReviewStore reader = new(connection, ReviewStorageRole.ChallengeReader, scope, trust,
        TimeSpan.FromMinutes(20), clock, sourceCodec: sourceKey, beforeSourceFinal: beforeFinal);

    public Task<CandidateChallengeBinding?> BindAsync(CandidateChallengeRequest request, CancellationToken ct = default) =>
        reader.PreviewChallengeAsync(request, null, challengeKey, ct);

    public async Task<bool> EligibleAsync(CandidateChallengeRequest request, CandidateChallengeBinding binding, CancellationToken ct = default) =>
        binding is not null && await reader.PreviewChallengeAsync(request, binding, challengeKey, ct) is not null;
}

public sealed partial class PostgresReviewStore
{
    internal sealed record ChallengeStamp(string Digest, DateTimeOffset CreatedAt, DateTimeOffset ValidUntil)
    {
        public override string ToString() => nameof(ChallengeStamp);
    }

    internal sealed class ChallengeCheck(CandidateChallengeRequest request, ChallengeStamp? original, CandidateChallengeBinding? binding, ReviewV2PrivateCodec key)
    {
        internal ReviewV2CandidateAuthentication? Callback { get; init; }
        internal ReviewV2PrivateCodec? StepKey { get; init; }
        internal ConsumptionInputs? Consumption { get; set; }
        internal ReviewV2MfaRoot? Root { get; set; }
        internal ReviewV2MfaStep? Step { get; set; }
        internal RootInputs? Inputs { get; set; }
        internal ReviewV2LifecycleCommand Command => request.Command;
        internal ReviewV2CandidateAuthentication Candidate => request.Candidate;
        internal string CandidateHandle => request.CandidateHandle;
        internal ReviewV2PrivateCodec Key => key;
        internal string? ReservationDigest => binding is null ? null : SourceStorageCodec.Hash(binding.Envelope);
        internal ChallengeStamp? Stamp { get; set; } = original;
    }

    internal async Task<CandidateChallengeBinding?> PreviewChallengeAsync(CandidateChallengeRequest request,
        CandidateChallengeBinding? original, ReviewV2PrivateCodec key, CancellationToken ct,
        ReviewV2CandidateAuthentication? callback = null, ReviewV2PrivateCodec? stepKey = null)
    {
        var allowed = role switch
        {
            ReviewStorageRole.ChallengeReader => callback is null && stepKey is null,
            ReviewStorageRole.ClaimedReader => original is not null && callback is not null && stepKey is null,
            ReviewStorageRole.StepReader => original is not null && callback is null && stepKey is { IsProofKey: true } && !key.IsProofKey,
            _ => false
        };
        if (!allowed || request?.Command is not { } command ||
            command.Action is not (ReviewerLifecycleAction.ValidateMfa or ReviewerLifecycleAction.Review or ReviewerLifecycleAction.Activate) ||
            command.ReasonCode != "fixture_lifecycle" || command.MfaAttestation is not { IsInitialized: true } || command.IdentityAttestation is not null ||
            !ReviewV2Syntax.Digest(request.CandidateHandle) || !ReviewV2CandidateChecks.Authentication(request.Candidate, Now()) ||
            !ReviewV2Wire.TryRoute("GET", $"/api/admin/v2/reviewer-enrollments/{command.Route.EnrollmentId:D}/transition-context", out var route))
            return null;
        var aad = $"candidate-eligibility/1/{schema}/{scopeId:D}";
        try
        {
            var check = new ChallengeCheck(request, original is null ? null : key.Open<ChallengeStamp>(aad, original.Envelope), original, key) { Callback = callback, StepKey = stepKey };
            var read = await ReadLifecycleV2Async(route!, request.Operator, request.OperatorHandle, ct, check);
            if (read.Error is not null || read.Context is null || check.Stamp is not { } stamp ||
                stamp.ValidUntil <= Now() || ct.IsCancellationRequested) return null;
            return original ?? new CandidateChallengeBinding(key.Seal(aad, stamp));
        }
        catch (Exception e) when (e is CryptographicException or FormatException or JsonException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    // Runs in the same read-only snapshot as lifecycle action eligibility on both passes.
    private async Task<bool> CheckChallengeAsync(PlatformDbContext db, ChallengeCheck check, ReviewV2CallerFacts caller,
        ReviewAuthority authority, ReviewV2SessionPin session, SourceAdmissionBundle admission, SourceAdmissionBundle target,
        ReviewerEnrollment enrollment, ReviewV2SourcePin source, string contextDigest, long fenceEpoch, CancellationToken ct)
    {
        var command = check.Command;
        var candidate = check.Candidate;
        if (candidate.Actor != enrollment.Actor || enrollment.State == ReviewerEnrollmentState.Suspended ||
            enrollment.ReauthenticateAfter is { } cutoff && candidate.AuthenticatedAt <= cutoff ||
            command.Generation != enrollment.Generation || command.ExpectedRevision != enrollment.Revision ||
            command.AuthorityBindingDigest != contextDigest || command.Route.EnrollmentId != enrollment.Id ||
            !ReviewV2Canonical.TryCommand(command, caller.Actor, out var canonical) ||
            await db.Set<ReviewOperationRow>().AnyAsync(x => x.OperationId == command.OperationId, ct)) return false;

        var reservationKey = ReservationKey(command.OperationId);
        if (role is not (ReviewStorageRole.ChallengeClaim or ReviewStorageRole.ClaimedReader or ReviewStorageRole.CandidateRoot or ReviewStorageRole.CandidateStep or ReviewStorageRole.StepReader or ReviewStorageRole.StepConsumer) &&
            await db.Set<ReviewV2ChallengeClaimRow>().AnyAsync(x => x.ChallengeHash == reservationKey, ct)) return false;
        var reserved = await db.Set<ReviewV2ChallengeRow>().AsNoTracking().SingleOrDefaultAsync(x => x.ChallengeHash == reservationKey, ct);
        if (reserved is not null && (reserved.Withdrawn || check.ReservationDigest is null || reserved.ValidUntil <= Now())) return false;

        var candidateHash = CandidateDigest(scopeId, target.Digest, check.CandidateHandle);
        if (reserved is not null && !ReservationMatches(reserved, check.Key, check.ReservationDigest!, candidateHash,
            session.LocalSessionDigest, enrollment.Id, enrollment.Generation)) return false;
        var row = await db.Set<ReviewV2SessionRow>().AsNoTracking().SingleOrDefaultAsync(x => x.SessionHash == candidateHash, ct);
        if (row is null || row.EnrollmentId != enrollment.Id || row.Generation != enrollment.Generation || row.Epoch != 1) return false;
        var candidatePin = SessionPin(row);
        var now = Now();
        var binding = new ReviewV2ProofBinding(caller.Actor, caller.SessionDigest, enrollment.Actor, enrollment.HumanReference,
            scopeId, enrollment.Id, enrollment.Generation, enrollment.Revision, contextDigest, command.OperationId, command.Action, canonical!);
        if (!ReviewV2LifecycleFacts.Binding(binding, session, now) || !ReviewV2CandidateChecks.Authentication(candidate, now) ||
            !ReviewV2LifecycleFacts.LiveSession(candidatePin, now) || candidatePin.Purpose != ReviewV2Purpose.CandidateAttestation ||
            candidatePin.Actor != candidate.Actor || candidatePin.Client != candidate.Client ||
            candidatePin.ProviderSessionDigest != candidate.ProviderSessionDigest) return false;

        var digest = SourceStorageCodec.Hash(JsonSerializer.Serialize(new
        {
            binding, reference = ReviewV2LifecycleFacts.ReferenceDigest(command.MfaAttestation!.Value),
            operatorSession = ReviewV2LifecycleFacts.SessionDigest(session),
            candidateSession = ReviewV2LifecycleFacts.SessionDigest(candidatePin),
            operatorAdmission = admission.Digest, candidateAdmission = target.Digest, fenceEpoch,
            authority.EnrollmentId, authority.Generation, authority.GrantRevision, authority.LifecycleRevision,
            conflictRevision = authority.Conflicts.Revision, caller.Roles.Capabilities,
            operatorMfa = caller.AuthenticatedAt, candidateMfa = candidate.AuthenticatedAt
        }));
        var until = new[] { now.AddSeconds(120), caller.ExpiresAt, candidate.ExpiresAt, admission.ValidUntil, target.ValidUntil,
            session.ValidUntil, candidatePin.ValidUntil, authority.ValidUntil, authority.CoverageValidUntil,
            caller.AuthenticatedAt + VerificationDecisionPolicy.AuthenticationLifetime,
            candidate.AuthenticatedAt + VerificationDecisionPolicy.AuthenticationLifetime }.Min();
        check.Stamp ??= new(digest, now, until);
        return check.Stamp.Digest == digest && check.Stamp.CreatedAt <= now && now < check.Stamp.ValidUntil &&
            check.Stamp.ValidUntil <= until &&
            (role is not (ReviewStorageRole.ClaimedReader or ReviewStorageRole.CandidateRoot or ReviewStorageRole.CandidateStep or ReviewStorageRole.StepReader or ReviewStorageRole.StepConsumer) || reserved is not null &&
                await ClaimedCallbackMatches(db, check, reserved, check.Stamp, source, candidatePin, session, binding, enrollment.ReauthenticateAfter, ct));
    }
}
