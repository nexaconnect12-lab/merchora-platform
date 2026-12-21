using Merchora.Application;
using Merchora.Application.ReviewV2;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

// Private disposable integration. No generic lifecycle writer or provider entry point.
public sealed class SourceCandidateStepConsumer(string connection, Guid scope, OfflineReviewTrust trust,
    TimeProvider clock, ReviewV2PrivateCodec sourceKey, ReviewV2PrivateCodec challengeKey, ReviewV2PrivateCodec proofKey)
{
    private readonly PostgresReviewStore writer = new(connection, ReviewStorageRole.StepConsumer, scope, trust,
        TimeSpan.FromMinutes(20), clock, sourceCodec: sourceKey);

    public Task<ReviewPersistenceResult> ConsumeAsync(CandidateChallengeRequest request, CandidateChallengeBinding binding,
        CancellationToken ct = default) => writer.ConsumeStepAsync(request, binding, challengeKey, proofKey, ct);
}

public sealed partial class PostgresReviewStore
{
    internal sealed record ConsumptionInputs(ReviewV2LifecycleContext Context, ReviewParticipant Actor,
        ReviewV2SessionPin Session, ReviewAuthority? Proposer, ReviewAuthority? Reviewer)
    {
        public override string ToString() => nameof(ConsumptionInputs);
    }

    internal Task<ReviewPersistenceResult> ConsumeStepAsync(CandidateChallengeRequest request, CandidateChallengeBinding binding,
        ReviewV2PrivateCodec key, ReviewV2PrivateCodec proofs, CancellationToken ct)
    {
        if (role != ReviewStorageRole.StepConsumer || binding is null || key.IsProofKey || !proofs.IsProofKey ||
            request?.Command is not { } command || request.Operator?.Actor is null || request.Candidate?.Actor is null ||
            !ReviewV2Syntax.Digest(request.OperatorHandle) || !ReviewV2Syntax.Digest(request.CandidateHandle) ||
            command.Action is not (ReviewerLifecycleAction.ValidateMfa or ReviewerLifecycleAction.Review or ReviewerLifecycleAction.Activate) ||
            command.ReasonCode != "fixture_lifecycle" || command.IdentityAttestation is not null ||
            command.MfaAttestation is not { IsInitialized: true } reference ||
            !ReviewV2Canonical.TryCommand(command, request.Operator.Actor, out var digest) ||
            !ReviewV2PortChecks.AuthorityQuery(new(command.Route, request.Operator, Now(), digest)))
            return Task.FromResult(Fail(ReviewPersistenceError.Denied));

        var id = command.Route.EnrollmentId;
        var operation = command.OperationId;
        var prefix = $"/api/admin/v2/reviewer-enrollments/{id:D}";
        return Write(operation, async (db, token) =>
        {
            if (!await db.Set<SourceManagedScopeRow>().AnyAsync(x => x.ScopeId == scopeId && !x.Enabled && x.Epoch == 1, token))
                return Fail(ReviewPersistenceError.Denied);
            var replay = await db.Set<ReviewOperationRow>().AnyAsync(x => x.OperationId == operation, token);
            var local = await LockChallengeParticipants(db, request, token, replay);
            if (local is null) return Fail(ReviewPersistenceError.Denied);
            var stamp = key.Open<ChallengeStamp>($"candidate-eligibility/1/{schema}/{scopeId:D}", binding.Envelope);
            var check = new ChallengeCheck(request, stamp, binding, key) { StepKey = proofs };
            if (!replay)
            {
                if (!ReviewV2Wire.TryRoute("GET", prefix + "/transition-context", out var route))
                    return Fail(ReviewPersistenceError.Denied);
                var view = await ReadLifecycleV2Async(route!, request.Operator, request.OperatorHandle, token, check, db);
                if (view.Context is null || check.Consumption is not { } inputs || check.Step is not { } step || check.Root is not { } root)
                    return Fail(view.Error == ReviewV2ReadError.Unavailable ? ReviewPersistenceError.Unavailable : ReviewPersistenceError.Denied);
                var context = inputs.Context;
                var now = Now();
                var query = new ReviewV2AttestationQuery(reference, step.Fact.Binding, now, context.Enrollment.ReauthenticateAfter);
                var evaluation = lifecycleV2.Evaluate(context, command, inputs.Actor, inputs.Session, query.Binding, query,
                    null, step, root, inputs.Proposer, inputs.Reviewer, now);
                if (!evaluation.Allowed || evaluation.Proposal!.DisableAuthority) return Fail(ReviewPersistenceError.Conflict);
                var unit = new LifecycleTransaction(db, db.Database.CurrentTransaction!, operation, digest!);
                if (!ReviewV2ConsumptionContracts.TryPlanMfa(unit, query, inputs.Session, context.Source, root, step,
                    context.Enrollment.MfaValidatedAt, out var consumption) || consumption is null) return Fail(ReviewPersistenceError.Conflict);
                var row = await db.Set<ReviewEnrollmentRow>().SingleAsync(x => x.Id == id && x.ScopeId == scopeId, token);
                var state = await db.Set<ReviewV2LifecycleStateRow>().SingleAsync(x => x.EnrollmentId == id, token);
                var staged = await StageLifecycle(db, row, state, context, command, request.Operator, inputs.Actor.Authority,
                    inputs.Session, evaluation, consumption, digest!, now, token);
                if (!staged.Succeeded) return staged;
                await db.SaveChangesAsync(token);
            }

            // A committed retry requires current scoped access, never a second live, unused proof.
            if (!ReviewV2Wire.TryRoute("GET", prefix + $"/operations/{operation:D}", out var receiptRoute))
                return Fail(ReviewPersistenceError.Denied);
            var projection = await ReadLifecycleV2Async(receiptRoute!, request.Operator, request.OperatorHandle, token, locked: db);
            if (projection.Receipt is null) return Fail(ReviewPersistenceError.Denied);
            var result = await CheckedConsumptionReceipt(db, request, check, digest!, local, replay, token);
            if (!replay && (check.Step!.Fact.ValidUntil <= Now() || stamp.ValidUntil <= Now() ||
                !ReviewV2CandidateChecks.Authentication(request.Candidate, Now()))) return Fail(ReviewPersistenceError.Denied);
            return result;
        }, ct);
    }

    private async Task<ReviewPersistenceResult> CheckedConsumptionReceipt(PlatformDbContext db, CandidateChallengeRequest request,
        ChallengeCheck check, string digest, string local, bool replay, CancellationToken ct)
    {
        var command = request.Command;
        var operation = command.OperationId;
        var hash = ReservationKey(operation);
        var reference = ReviewV2LifecycleFacts.ReferenceDigest(command.MfaAttestation!.Value);
        var op = await db.Set<ReviewOperationRow>().AsNoTracking().SingleAsync(x => x.OperationId == operation, ct);
        var receipt = await db.Set<ReviewV2LifecycleReceiptRow>().AsNoTracking().SingleAsync(x => x.OperationId == operation, ct);
        var used = await db.Set<ReviewV2ConsumptionRow>().AsNoTracking().SingleOrDefaultAsync(x => x.ReferenceDigest == reference, ct);
        var reservation = await db.Set<ReviewV2ChallengeRow>().AsNoTracking().SingleOrDefaultAsync(x => x.ChallengeHash == hash, ct);
        var root = await db.Set<ReviewV2ProofRootRow>().AsNoTracking().SingleOrDefaultAsync(x => x.ChallengeHash == hash, ct);
        var session = SessionPin(await db.Set<ReviewV2SessionRow>().AsNoTracking().SingleAsync(x => x.SessionHash == local, ct));
        var set = await SourceCompletionLocks.Binding(db, scopeId, request.Candidate.Actor, sourceCodec, ct);
        if (set is null || root is null || reservation is null || used?.OperationId != operation ||
            op.BindingDigest != digest || op.RecordedAt > Now() || receipt.Revision - 1 != command.ExpectedRevision ||
            receipt.Action != (int)command.Action || receipt.Generation != command.Generation ||
            receipt.AuthorityDigest != command.AuthorityBindingDigest || receipt.SessionDigest != ReviewV2LifecycleFacts.SessionDigest(session) ||
            !ReservationMatches(reservation, check.Key, check.ReservationDigest!, CandidateDigest(scopeId, set.AdmissionDigest,
                request.CandidateHandle), local, command.Route.EnrollmentId, command.Generation))
            return Fail(ReviewPersistenceError.OperationConflict);
        var candidateRow = await db.Set<ReviewV2SessionRow>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.SessionHash == root.CandidateSessionHash, ct);
        if (candidateRow is null || root.CandidateSessionHash != CandidateDigest(scopeId, set.AdmissionDigest, request.CandidateHandle) ||
            candidateRow.EnrollmentId != command.Route.EnrollmentId || candidateRow.Generation != command.Generation)
            return Fail(ReviewPersistenceError.Denied);
        var candidate = SessionPin(candidateRow);
        if (!ReviewV2LifecycleFacts.LiveSession(candidate, Now()) || candidate.Purpose != ReviewV2Purpose.CandidateAttestation ||
            candidate.Actor != request.Candidate.Actor || candidate.Client != request.Candidate.Client ||
            candidate.ProviderSessionDigest != request.Candidate.ProviderSessionDigest)
            return Fail(ReviewPersistenceError.Denied);
        var consumption = ReviewSnapshotCodec.Read<ReviewV2Consumption>(used.Payload);
        if (consumption.OperationId != operation || consumption.CommandDigest != digest || consumption.Action != command.Action ||
            consumption.ReferenceDigest != reference || consumption.ProvenanceId != root.Id ||
            consumption.SessionDigest != receipt.SessionDigest || consumption.TransactionId == Guid.Empty ||
            !replay && consumption.TransactionId != db.Database.CurrentTransaction!.TransactionId ||
            !await db.Set<ReviewV2ProofStepRow>().AnyAsync(x => x.ReferenceDigest == reference && x.RootId == root.Id &&
                x.OperatorSessionHash == local && x.Kind == 1, ct)) return Fail(ReviewPersistenceError.OperationConflict);
        return new(null, Receipt(op), replay);
    }
}
