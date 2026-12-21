using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Merchora.Infrastructure;

public sealed record ReviewV2PlannedEffect(ReviewV2DenyEffect Effect, string DestinationCode, ImmutableArray<Guid> AffectedScopes);
public sealed record ReviewV2ContainmentPlan(ImmutableArray<ReviewV2PlannedEffect> Effects)
{
    public static string? Digest(ReviewV2ContainmentPlan? plan) => plan is null || plan.Effects.IsDefaultOrEmpty || plan.Effects.Length > 3 ||
        !plan.Effects.Any(x => x is not null && x.Effect == ReviewV2DenyEffect.LocalSessions) || plan.Effects.Any(x => x is null || !Enum.IsDefined(x.Effect) ||
            !ReviewV2Syntax.Code(x.DestinationCode) || x.AffectedScopes.IsDefaultOrEmpty || x.AffectedScopes.Length > 32 || x.AffectedScopes.Contains(Guid.Empty) ||
            x.AffectedScopes.Distinct().Count() != x.AffectedScopes.Length) || plan.Effects.Select(x => (x.Effect, x.DestinationCode)).Distinct().Count() != plan.Effects.Length ? null :
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { format = "merchora-review-v2/containment-plan/2",
            effects = plan.Effects.OrderBy(x => x.Effect).ThenBy(x => x.DestinationCode, StringComparer.Ordinal).Select(x => new { effect = x.Effect.ToString(),
                x.DestinationCode, scopes = x.AffectedScopes.Select(x => x.ToString("D")).Order(StringComparer.Ordinal) }) }))));
    public override string ToString() => nameof(ReviewV2ContainmentPlan);
}

public sealed partial class PostgresReviewStore
{
    private sealed class LifecycleTransaction(PlatformDbContext db, IDbContextTransaction transaction, Guid operation, string digest) : IReviewV2LifecycleTransaction
    {
        public Guid TransactionId => transaction.TransactionId;
        public Guid OperationId => operation;
        public string CommandDigest => digest;
        public bool IsActive => ReferenceEquals(db.Database.CurrentTransaction, transaction) && db.Database.GetDbConnection().State == System.Data.ConnectionState.Open;
    }
    private static ReviewV2SessionPin SessionPin(ReviewV2SessionRow row)
    {
        var pin = ReviewSnapshotCodec.Read<ReviewV2SessionPin>(row.PinPayload);
        if (!ReviewV2LifecycleFacts.SessionShape(pin) || pin.LocalSessionDigest != row.SessionHash || PgTicks(pin.ValidUntil) != row.ValidUntil.UtcTicks || row.Epoch < pin.Epoch)
            throw new InvalidOperationException("Session projection mismatch.");
        return pin with { Epoch = row.Epoch, Revoked = row.Revoked || pin.Revoked };
    }
    private static long PgTicks(DateTimeOffset value) => value.UtcTicks - value.UtcTicks % 10;
    private static string ProofBinding(string kind, string id, Guid enrollment, long generation, DateTimeOffset expiry) =>
        $"{kind}/{id}/{enrollment:D}/{generation.ToString(System.Globalization.CultureInfo.InvariantCulture)}/{PgTicks(expiry).ToString(System.Globalization.CultureInfo.InvariantCulture)}";
    public static string StepEnvelopeBinding(ReviewV2ProofStepRow row) => ProofBinding("step", row.ReferenceDigest, row.EnrollmentId, row.Generation, row.ValidUntil);
    public static string RootEnvelopeBinding(ReviewV2ProofRootRow row) => ProofBinding("root", row.Id.ToString("D"), row.EnrollmentId, row.Generation, row.ValidUntil);

    // Unregistered storage only. Caller facts and owner-provisioned source/consent roots remain trusted, not authenticated here.
    public Task<ReviewPersistenceResult> TransitionV2Async(ReviewV2LifecycleCommand command, ReviewV2CallerFacts caller,
        string localSessionHash, ReviewV2PrivateCodec proofs, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command); ArgumentNullException.ThrowIfNull(caller); ArgumentNullException.ThrowIfNull(proofs);
        if (role != ReviewStorageRole.LifecycleV2 || !ReviewV2Syntax.Digest(localSessionHash) ||
            !ReviewV2Canonical.TryCommand(command, caller.Actor, out var digest) || caller.Purpose != ReviewV2Purpose.SecurityManagement ||
            !ReviewV2PortChecks.AuthorityQuery(new(command.Route, caller, Now(), digest))) return Task.FromResult(Fail(ReviewPersistenceError.Denied));
        return Write(command.OperationId, async (db, token) =>
        {
            if (await Scope(db, true, token) is null) return Fail(ReviewPersistenceError.Unavailable);
            var initial = await db.Set<ReviewEnrollmentRow>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == command.Route.EnrollmentId && x.ScopeId == scopeId, token);
            if (initial is null) return Fail(ReviewPersistenceError.Denied);
            var candidate = ReviewSnapshotCodec.Read<ReviewerEnrollment>(initial.Payload);
            var actors = new[] { caller.Actor, candidate.Actor, candidate.ProposedBy }.Concat(candidate.IndependentReview is { } prior ? [prior.Actor] : Array.Empty<IdentityKey>());
            var authorities = await Authorities(db, actors, candidate.Actor, token);
            // Scope -> canonical authorities -> provider-subject fence/containment -> enrollment -> session/source/root/step.
            var fence = await db.Set<ReviewV2SubjectFenceRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2SubjectFences\" WHERE \"Issuer\"={candidate.Actor.Issuer} AND \"Subject\"={candidate.Actor.Subject} FOR UPDATE").SingleOrDefaultAsync(token);
            var containment = await db.Set<ReviewV2ContainmentRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2Containments\" WHERE \"EnrollmentId\"={candidate.Id} FOR UPDATE").SingleOrDefaultAsync(token);
            var row = await db.Set<ReviewEnrollmentRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewEnrollments\" WHERE \"Id\"={candidate.Id} FOR UPDATE").SingleAsync(token);
            var enrolled = ReviewSnapshotCodec.Read<ReviewerEnrollment>(row.Payload);
            if (enrolled.Actor != candidate.Actor || enrolled.ProposedBy != candidate.ProposedBy || enrolled.IndependentReview?.Actor != candidate.IndependentReview?.Actor ||
                row.ScopeId != scopeId || row.Generation != enrolled.Generation || row.Revision != enrolled.Revision || row.State != (int)enrolled.State)
                return Fail(ReviewPersistenceError.Conflict);
            var managed = await db.Set<ReviewV2LifecycleStateRow>().SingleOrDefaultAsync(x => x.EnrollmentId == row.Id && x.Generation == row.Generation, token);
            if (fence is null || containment is null || managed is null) return Fail(ReviewPersistenceError.Unavailable);
            var sessions = await db.Set<ReviewV2SessionRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2Sessions\" WHERE \"SessionHash\"={localSessionHash} OR (\"EnrollmentId\"={row.Id} AND \"Generation\"={row.Generation}) ORDER BY \"SessionHash\" COLLATE \"C\" FOR UPDATE").ToArrayAsync(token);
            var sessionRow = sessions.SingleOrDefault(x => x.SessionHash == localSessionHash); if (sessionRow is null || sessionRow.ValidUntil <= Now()) return Fail(ReviewPersistenceError.Denied);
            var session = SessionPin(sessionRow);
            var actor = authorities[caller.Actor];
            if (actor is null || sessionRow.EnrollmentId != actor.EnrollmentId || sessionRow.Generation != actor.Generation || caller.SessionDigest != session.ProviderSessionDigest)
                return Fail(ReviewPersistenceError.Denied);
            var participant = new ReviewParticipant(new(caller.Actor, caller.Audience, caller.Client, caller.Assurance, caller.AuthenticatedAt, caller.IssuedAt, caller.ExpiresAt,
                true, true, VerificationPermission.None), caller.Roles.Capabilities, actor);
            var existing = await db.Set<ReviewOperationRow>().AsNoTracking().SingleOrDefaultAsync(x => x.OperationId == command.OperationId, token);
            var saved = existing is null ? null : await db.Set<ReviewV2LifecycleReceiptRow>().AsNoTracking().SingleOrDefaultAsync(x => x.OperationId == command.OperationId, token);
            var reservation = existing is null ? null : new ReviewV2LifecycleReservation(saved?.Format == 2 && existing.Kind == 3 ? ReviewV2LifecycleReservation.Version : "unsupported",
                existing.OperationId, existing.BindingDigest, new(existing.Issuer, existing.Subject), existing.ScopeId ?? Guid.Empty,
                existing.TargetId, saved?.Generation ?? 0, existing.EventId, existing.Revision, existing.RecordedAt);
            var replay = ReviewV2LifecycleReplay.Inspect(trust, command, scopeId, participant, session, reservation, Now());
            if (replay == ReviewV2LifecycleReplayResult.Denied) return Fail(ReviewPersistenceError.Denied);
            if (replay == ReviewV2LifecycleReplayResult.Conflict) return Fail(ReviewPersistenceError.OperationConflict);
            if (replay == ReviewV2LifecycleReplayResult.OriginalReceipt) return new(null, Receipt(existing!), true);
            var target = authorities[enrolled.Actor]; if (target is null || target.EnrollmentId != row.Id || containment.Generation != row.Generation) return Fail(ReviewPersistenceError.Conflict);
            var source = await db.Set<ReviewV2LifecycleSourceRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2LifecycleSources\" WHERE \"EnrollmentId\"={row.Id} FOR SHARE").SingleOrDefaultAsync(token);
            if (source is null) return Fail(ReviewPersistenceError.Unavailable);
            var sourcePin = ReviewSnapshotCodec.Read<ReviewV2SourcePin>(source.PinPayload);
            if (sourcePin.Version != source.Version || sourcePin.WithdrawalEpoch != source.WithdrawalEpoch || sourcePin.Withdrawn != source.Withdrawn || source.Generation != row.Generation)
                return Fail(ReviewPersistenceError.Unavailable);
            var grant = await db.Set<ReviewV2DecisionGrant>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2DecisionGrants\" WHERE \"ScopeId\"={scopeId} AND \"Issuer\"={target.Actor.Issuer} AND \"Subject\"={target.Actor.Subject} FOR SHARE").SingleOrDefaultAsync(token);
            if (grant is not null && (grant.Generation != row.Generation || grant.EnrollmentId != row.Id || grant.GrantRevision != target.GrantRevision)) return Fail(ReviewPersistenceError.Conflict);
            var pin = new ReviewV2ContainmentPin(containment.Id, containment.Version, enrolled.Actor, row.Id, row.Generation, containment.PlanDigest, containment.RecoveryBlocked || fence.RecoveryBlocked);
            var context = new ReviewV2LifecycleContext(enrolled, target, sourcePin, pin,
                managed.ReviewPinPayload is null ? null : ReviewSnapshotCodec.Read<ReviewV2IndependentReviewPin>(managed.ReviewPinPayload), (ReviewV2CaseDecisionPermission)(grant?.Permissions ?? 0));
            var challenges = await db.Set<ReviewV2ChallengeRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2Challenges\" WHERE \"EnrollmentId\"={row.Id} AND \"Generation\"={row.Generation} ORDER BY \"ChallengeHash\" COLLATE \"C\" FOR UPDATE").ToArrayAsync(token);
            var roots = await db.Set<ReviewV2ProofRootRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2ProofRoots\" WHERE \"EnrollmentId\"={row.Id} AND \"Generation\"={row.Generation} ORDER BY \"Id\" FOR UPDATE").ToArrayAsync(token);
            var steps = await db.Set<ReviewV2ProofStepRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2ProofSteps\" WHERE \"EnrollmentId\"={row.Id} AND \"Generation\"={row.Generation} ORDER BY \"ReferenceDigest\" COLLATE \"C\" FOR UPDATE").ToArrayAsync(token);
            var now = Now(); var binding = new ReviewV2ProofBinding(caller.Actor, caller.SessionDigest, enrolled.Actor, enrolled.HumanReference, scopeId,
                row.Id, row.Generation, command.ExpectedRevision, command.AuthorityBindingDigest, command.OperationId, command.Action, digest!);
            var reference = command.IdentityAttestation ?? command.MfaAttestation;
            ReviewV2AttestationQuery? query = reference is { } handle ? new(handle, binding, now, enrolled.ReauthenticateAfter) : null;
            ReviewV2IdentityStep? identity = null; ReviewV2MfaStep? mfa = null; ReviewV2MfaRoot? rootFact = null;
            if (query is not null)
            {
                var step = steps.SingleOrDefault(x => x.ReferenceDigest == ReviewV2LifecycleFacts.ReferenceDigest(query.Reference));
                if (step is null || step.Withdrawn || step.ValidUntil <= now || step.OperatorSessionHash != localSessionHash || step.SourceDigest != ReviewV2LifecycleFacts.SourceDigest(sourcePin) ||
                    await db.Set<ReviewV2ConsumptionRow>().AnyAsync(x => x.ReferenceDigest == step.ReferenceDigest, token)) return Fail(ReviewPersistenceError.Conflict);
                if (step.Kind == 0) identity = proofs.Open<ReviewV2IdentityStep>(StepEnvelopeBinding(step), step.Ciphertext);
                else
                {
                    mfa = proofs.Open<ReviewV2MfaStep>(StepEnvelopeBinding(step), step.Ciphertext);
                    var root = roots.SingleOrDefault(x => x.Id == step.RootId);
                    if (root is null || root.Withdrawn || root.ValidUntil <= now || root.SourceDigest != step.SourceDigest) return Fail(ReviewPersistenceError.Conflict);
                    var candidateSession = sessions.SingleOrDefault(x => x.SessionHash == root.CandidateSessionHash);
                    var challenge = challenges.SingleOrDefault(x => x.ChallengeHash == root.ChallengeHash);
                    if (candidateSession is null || challenge is null || challenge.Withdrawn || challenge.EnrollmentId != row.Id || challenge.Generation != row.Generation)
                        return Fail(ReviewPersistenceError.Conflict);
                    var candidatePin = SessionPin(candidateSession);
                    rootFact = proofs.Open<ReviewV2MfaRoot>(RootEnvelopeBinding(root), root.Ciphertext);
                    if (rootFact.Id != root.Id || PgTicks(rootFact.ValidUntil) != root.ValidUntil.UtcTicks || candidateSession.ValidUntil <= now || !ReviewV2LifecycleFacts.LiveSession(candidatePin, now) ||
                        candidatePin.Purpose != ReviewV2Purpose.CandidateAttestation || candidatePin.Actor != enrolled.Actor || rootFact.CandidateSessionDigest != ReviewV2LifecycleFacts.SessionDigest(candidatePin))
                        return Fail(ReviewPersistenceError.Conflict);
                }
                if ((identity?.Fact.ValidUntil ?? mfa?.Fact.ValidUntil) is not { } factUntil || PgTicks(factUntil) != step.ValidUntil.UtcTicks) return Fail(ReviewPersistenceError.Conflict);
            }
            var evaluation = lifecycleV2.Evaluate(context, command, participant, session, binding, query, identity, mfa, rootFact,
                authorities[enrolled.ProposedBy], enrolled.IndependentReview is { } reviewed ? authorities[reviewed.Actor] : null, now);
            if (!evaluation.Allowed) return Fail(evaluation.Error is ReviewerLifecycleError.AuthorityDenied or ReviewerLifecycleError.IndependenceRequired ? ReviewPersistenceError.Denied : ReviewPersistenceError.Conflict);
            var unit = new LifecycleTransaction(db, db.Database.CurrentTransaction!, command.OperationId, digest!);
            ReviewV2Consumption? consumption = null;
            if (query is not null && !(identity is not null ? ReviewV2ConsumptionContracts.TryPlanIdentity(unit, query, session, sourcePin, identity, out consumption) :
                ReviewV2ConsumptionContracts.TryPlanMfa(unit, query, session, sourcePin, rootFact, mfa, enrolled.MfaValidatedAt, out consumption))) return Fail(ReviewPersistenceError.Conflict);
            var staged = await StageLifecycle(db, row, managed, context, command, caller, actor, session,
                evaluation, consumption, digest!, now, token);
            if (staged.Receipt is not { } receipt) return staged;
            var proposal = evaluation.Proposal!;
            if (proposal.DisableAuthority)
            {
                if (containment.Version == long.MaxValue || fence.Epoch == long.MaxValue || sessions.Any(x => x.Epoch == long.MaxValue)) return Fail(ReviewPersistenceError.Conflict);
                containment.Version++; containment.RecoveryBlocked = true; fence.Epoch++; fence.RecoveryBlocked = true;
                var plan = ReviewSnapshotCodec.Read<ReviewV2ContainmentPlan>(containment.PlanPayload);
                if (ReviewV2ContainmentPlan.Digest(plan) != containment.PlanDigest) return Fail(ReviewPersistenceError.Unavailable);
                var deniedPin = pin with { Version = containment.Version, RecoveryBlocked = true };
                foreach (var effect in plan.Effects)
                {
                    var desired = new ReviewV2EffectTarget(Guid.NewGuid(), command.OperationId, receipt.EventId, enrolled.Actor, row.Id, row.Generation,
                        row.Revision, containment.Id, containment.Version, containment.PlanDigest, effect.Effect, effect.DestinationCode, "");
                    desired = desired with { IdempotencyDigest = ReviewV2Reconciliation.Idempotency(desired)! };
                    if (!ReviewV2Reconciliation.TryPlanDenial(unit, evaluation, receipt.EventId, desired, deniedPin, effect.AffectedScopes, [scopeId], out var obligation))
                        return Fail(ReviewPersistenceError.Denied);
                    db.Add(new ReviewV2DenialEffectRow { Id = desired.ObligationId, OperationId = command.OperationId, EnrollmentId = row.Id, Generation = row.Generation,
                        DenialRevision = row.Revision, Effect = (int)desired.Effect, DestinationCode = desired.DestinationCode, IdempotencyDigest = desired.IdempotencyDigest,
                        TargetPayload = ReviewSnapshotCodec.Write(desired), StatePayload = ReviewSnapshotCodec.Write(obligation!) });
                }
                foreach (var s in sessions.Where(x => x.EnrollmentId == row.Id && x.Generation == row.Generation)) { s.Revoked = true; s.Epoch++; }
                foreach (var step in steps) step.Withdrawn = true;
                foreach (var root in roots) root.Withdrawn = true;
                foreach (var challenge in challenges) challenge.Withdrawn = true;
            }
            return new(null, receipt);
        }, ct);
    }

    private async Task<ReviewPersistenceResult> StageLifecycle(PlatformDbContext db, ReviewEnrollmentRow row,
        ReviewV2LifecycleStateRow managed, ReviewV2LifecycleContext context, ReviewV2LifecycleCommand command,
        ReviewV2CallerFacts caller, ReviewAuthority actor, ReviewV2SessionPin session, ReviewV2LifecycleEvaluation evaluation,
        ReviewV2Consumption? consumption, string digest, DateTimeOffset now, CancellationToken token)
    {
        var (enrolled, target, sourcePin, pin, _, _) = context;
        var proposal = evaluation.Proposal!;
        if (command.Action == ReviewerLifecycleAction.Activate && !trust.Current(target with { State = ReviewerEnrollmentState.Active, Active = true,
            LifecycleRevision = proposal.Next.Revision }, scopeId, target.Capabilities, now)) return Fail(ReviewPersistenceError.Denied);
        var receipt = Record(db, command.OperationId, 3, row.Id, caller.Actor, digest!, proposal.Next.Revision,
            new { format = 2, commandDigest = digest, evaluation.ReviewPin, consumption, proposal, assurance = caller.Assurance, authenticatedAt = caller.AuthenticatedAt,
                actorAuthority = new { actor.EnrollmentId, actor.Generation, actor.HumanReference, actor.GrantRevision, actor.LifecycleRevision,
                    conflictRevision = actor.Conflicts.Revision, scopeId, signedCapabilities = caller.Roles.Capabilities } }, now);
        row.Revision = proposal.Next.Revision; row.State = (int)proposal.Next.State; row.Payload = ReviewSnapshotCodec.Write(proposal.Next);
        var authorityRow = await db.Set<ReviewAuthorityRow>().SingleAsync(x => x.ScopeId == scopeId && x.Issuer == enrolled.Actor.Issuer && x.Subject == enrolled.Actor.Subject, token);
        authorityRow.State = row.State; authorityRow.LifecycleRevision = row.Revision; authorityRow.Active = proposal.Next.State == ReviewerEnrollmentState.Active;
        managed.ReviewPinPayload = evaluation.ReviewPin is null ? null : ReviewSnapshotCodec.Write(evaluation.ReviewPin);
        if (!ReviewV2LifecycleFacts.TryAuthority(context.Enrollment, target, sourcePin, pin, out var beforePins, context.DecisionPermissions)) return Fail(ReviewPersistenceError.Conflict);
        db.Add(new ReviewV2LifecycleReceiptRow { OperationId = command.OperationId, EventId = receipt.EventId, ScopeId = scopeId, EnrollmentId = row.Id, Generation = row.Generation,
            Revision = row.Revision, Action = (int)command.Action, CommandDigest = digest!, AuthorityDigest = beforePins!.ContextDigest,
            ProspectiveDigest = beforePins.ProspectiveGrantDigest, SessionDigest = ReviewV2LifecycleFacts.SessionDigest(session)!, ReviewPinPayload = managed.ReviewPinPayload });
        if (consumption is not null) db.Add(new ReviewV2ConsumptionRow { ReferenceDigest = consumption.ReferenceDigest, OperationId = command.OperationId, Payload = ReviewSnapshotCodec.Write(consumption) });
        return new(null, receipt);
    }
}
