using System.Collections.Immutable;
using System.Data;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Application.Sources;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Merchora.Infrastructure;

// Disposable SELECT-only adapter. No HTTP registration or session creation.
public sealed class SourceBoundLifecycleReads(string connection, Guid scope, OfflineReviewTrust trust, TimeProvider clock,
    ReviewV2PrivateCodec codec, Func<CancellationToken, Task>? beforeFinal = null)
{
    private readonly PostgresReviewStore reader = new(connection, ReviewStorageRole.ManagedLifecycleReader, scope,
        trust, TimeSpan.FromMinutes(20), clock, sourceCodec: codec, beforeSourceFinal: beforeFinal);

    public Task<ReviewV2LifecycleReadResult> ReadAsync(ReviewV2Route route, ReviewV2CallerFacts caller, string handle, CancellationToken ct = default) =>
        reader.ReadLifecycleV2Async(route, caller, handle, ct);
}

public sealed class PostgresReviewV2LifecycleReads(string connection, Guid scope, OfflineReviewTrust trust, TimeProvider clock) : IReviewV2LifecycleReads
{
    private readonly PostgresReviewStore reader = new(connection, ReviewStorageRole.LifecycleReaderV2, scope, trust, TimeSpan.FromMinutes(20), clock);
    public Task<ReviewV2LifecycleReadResult> ReadAsync(ReviewV2Route route, ReviewV2CallerFacts caller, string sessionHash, CancellationToken ct) =>
        reader.ReadLifecycleV2Async(route, caller, sessionHash, ct);
}
public sealed partial class PostgresReviewStore
{
    private async Task<ReviewV2ReconciliationState?> LifecycleReconciliation(PlatformDbContext db, ReviewerEnrollment target,
        ReviewV2ContainmentRow root, CancellationToken ct)
    {
        var plan = ReviewSnapshotCodec.Read<ReviewV2ContainmentPlan>(root.PlanPayload);
        if (ReviewV2ContainmentPlan.Digest(plan) != root.PlanDigest) return null;
        var receipt = await db.Set<ReviewV2LifecycleReceiptRow>().AsNoTracking().Where(x => x.EnrollmentId == target.Id && x.Generation == target.Generation &&
            (x.Action == 4 || x.Action == 5)).OrderByDescending(x => x.Revision).FirstOrDefaultAsync(ct);
        if (receipt is null) return target.ReauthenticateAfter is null && target.State is not (ReviewerEnrollmentState.Suspended or ReviewerEnrollmentState.Revoked) ?
            ReviewV2ReconciliationState.NotRequired : null;
        var rows = await db.Set<ReviewV2DenialEffectRow>().AsNoTracking().Where(x => x.OperationId == receipt.OperationId).Take(4).ToArrayAsync(ct);
        if (rows.Length != plan.Effects.Length) return null;
        var snapshots = ImmutableArray.CreateBuilder<ReviewV2EffectSnapshot>();
        foreach (var row in rows)
        {
            var snapshot = ReviewSnapshotCodec.Read<ReviewV2EffectSnapshot>(row.StatePayload); var t = snapshot.Target;
            if (t is null || t.ObligationId != row.Id || t.OperationId != receipt.OperationId || t.EventId != receipt.EventId || t.EnrollmentId != target.Id ||
                t.Generation != target.Generation || t.DenialRevision != receipt.Revision || t.Target != target.Actor || t.ContainmentId != root.Id || t.PlanDigest != root.PlanDigest ||
                t.IdempotencyDigest != row.IdempotencyDigest || ReviewSnapshotCodec.Read<ReviewV2EffectTarget>(row.TargetPayload) != t ||
                !plan.Effects.Any(x => (int)x.Effect == row.Effect && x.DestinationCode == row.DestinationCode && x.Effect == t.Effect && x.DestinationCode == t.DestinationCode)) return null;
            snapshots.Add(snapshot);
        }
        var items = snapshots.ToImmutable();
        var budget = new ReviewV2ReconciliationBudget(5, 5, TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(5));
        var current = ReviewV2Reconciliation.Project(items, items.Select(x => x.Target).ToImmutableArray(), true, false, budget);
        if (current is null) return null;
        var related = await db.Set<ReviewV2DenialEffectRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2DenialEffects\" WHERE \"TargetPayload\"->'Value'->'Target'->>'Issuer'={target.Actor.Issuer} AND \"TargetPayload\"->'Value'->'Target'->>'Subject'={target.Actor.Subject}")
            .AsNoTracking().Take(129).ToArrayAsync(ct);
        if (related.Length > 128) return null;
        var subject = related.Select(x => ReviewSnapshotCodec.Read<ReviewV2EffectSnapshot>(x.StatePayload)).ToImmutableArray();
        if (subject.Any(x => !ReviewV2Reconciliation.Snapshot(x, budget))) return null;
        if (subject.Any(x => x.State is ReviewV2EffectState.Unknown or ReviewV2EffectState.Blocked || x.State == ReviewV2EffectState.Succeeded && x.UnsafeDelivery) ||
            current == ReviewV2ReconciliationState.Confirmed && ReviewV2Reconciliation.RecoveryFenced(subject, true, budget)) return ReviewV2ReconciliationState.Blocked;
        return current;
    }
    internal async Task<ReviewV2LifecycleReadResult> ReadLifecycleV2Async(ReviewV2Route route, ReviewV2CallerFacts caller, string sessionReference, CancellationToken ct, ChallengeCheck? challenge = null, PlatformDbContext? locked = null)
    {
        static ReviewV2LifecycleReadResult FailRead(ReviewV2ReadError error) => new(error);
        var consuming = role == ReviewStorageRole.StepConsumer;
        var reserving = consuming && route.Kind == ReviewV2RouteKind.LifecycleContext || role is ReviewStorageRole.ChallengeReserve or ReviewStorageRole.ChallengeConsent or ReviewStorageRole.ChallengeClaim or ReviewStorageRole.CandidateRoot or ReviewStorageRole.CandidateStep;
        if (consuming && !reserving && route.Kind != ReviewV2RouteKind.LifecycleReceipt ||
            (consuming || reserving) != (locked is not null) || (reserving || role is ReviewStorageRole.ChallengeReader or ReviewStorageRole.ClaimedReader or ReviewStorageRole.StepReader) != (challenge is not null) ||
            challenge is not null && route.Kind != ReviewV2RouteKind.LifecycleContext) return FailRead(ReviewV2ReadError.Denied);
        var guarded = consuming || reserving || role is ReviewStorageRole.ManagedLifecycleReader or ReviewStorageRole.ChallengeReader or ReviewStorageRole.ClaimedReader or ReviewStorageRole.StepReader;
        if ((!guarded && role != ReviewStorageRole.LifecycleReaderV2) || route.Kind is not (ReviewV2RouteKind.LifecycleContext or ReviewV2RouteKind.LifecycleReceipt or ReviewV2RouteKind.SecurityConfirmation) ||
            !ReviewV2Syntax.Digest(sessionReference) || !ReviewV2PortChecks.AuthorityQuery(new(route, caller, Now(), null))) return FailRead(ReviewV2ReadError.Denied);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(10)); ct = timeout.Token;
        try
        {
            if (locked is not null) return await Project(locked);
            var initial = await Snapshot();
            if (!guarded || initial.Error is not null) return initial;
            // Release the first snapshot and connection before rebuilding the entire response.
            if (beforeSourceFinal is not null) await beforeSourceFinal(ct);
            return await Snapshot();
        }
        catch (Exception e) when (e is NpgsqlException or DbUpdateException or InvalidOperationException or System.Text.Json.JsonException
            or ArgumentException or OperationCanceledException or System.Security.Cryptography.CryptographicException or FormatException)
        { return FailRead(ReviewV2ReadError.Unavailable); }

        async Task<ReviewV2LifecycleReadResult> Snapshot()
        {
            if (!ReviewV2PortChecks.AuthorityQuery(new(route, caller, Now(), null))) return FailRead(ReviewV2ReadError.Denied);
            await using var db = Context(); await db.Database.OpenConnectionAsync(ct);
            await ReviewPersistencePrivileges.ValidateAsync((NpgsqlConnection)db.Database.GetDbConnection(), schema, role, ct);
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
            await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY; SET LOCAL statement_timeout='5s'", ct);
            return await Project(db);
        }

        async Task<ReviewV2LifecycleReadResult> Project(PlatformDbContext db)
        {
            var authority = await Authority(db, caller.Actor, false, false, ct);
            if (authority is null) return FailRead(ReviewV2ReadError.Denied);
            // Never query a managed session by caller-supplied digest. Resolve the admission
            // and derive the lookup again inside each independent read-only snapshot.
            string sessionHash;
            SourceAdmissionBundle? admission = null;
            ReviewScopeRow? scope = null;
            if (guarded)
            {
                admission = await SourceManagedReadGuard.CurrentBundle(db, scopeId, authority, sourceCodec, Now(), ct);
                scope = await Scope(db, false, ct);
                if (admission is null || scope is null) return FailRead(ReviewV2ReadError.Denied);
                sessionHash = SourceBoundSecuritySessions.LocalDigest(admission.Dependencies, sessionReference);
            }
            else sessionHash = sessionReference;
            var participant = new ReviewParticipant(new(caller.Actor, caller.Audience, caller.Client, caller.Assurance, caller.AuthenticatedAt, caller.IssuedAt, caller.ExpiresAt,
                true, true, VerificationPermission.None), caller.Roles.Capabilities, authority);
            var session = await db.Set<ReviewV2SessionRow>().AsNoTracking().SingleOrDefaultAsync(x => x.SessionHash == sessionHash, ct);
            if (session is null || session.EnrollmentId != authority.EnrollmentId || session.Generation != authority.Generation || session.ValidUntil <= Now())
                return FailRead(ReviewV2ReadError.Denied);
            var pin = SessionPin(session); var profile = ReviewV2Profile.For(ReviewV2Purpose.SecurityManagement);
            if (!ReviewV2LifecycleFacts.LiveSession(pin, Now()) || pin.Actor != caller.Actor || pin.Purpose != ReviewV2Purpose.SecurityManagement ||
                pin.ProviderSessionDigest != caller.SessionDigest || caller.Client != profile.Client || caller.Audience != profile.Audience ||
                !new[] { ReviewCapability.ManageEnrollment, ReviewCapability.ApproveEnrollment, ReviewCapability.SuspendAuthority }.Any(x => trust.Acting(participant, scopeId, x, Now())))
                return FailRead(ReviewV2ReadError.Denied);
            bool Eligible()
            {
                var at = Now();
                return !guarded || (session.Epoch == 1 && pin.Client == caller.Client &&
                    ReviewV2LifecycleFacts.LiveSession(pin, at) &&
                    SecurityEligible(caller, authority, scope!, admission!.Dependencies, at));
            }
            if (!Eligible()) return FailRead(ReviewV2ReadError.Denied);
            ReviewV2LifecycleReadResult Finish(ReviewV2LifecycleReadResult projection) =>
                Eligible() ? projection : FailRead(ReviewV2ReadError.Denied);
            var row = await db.Set<ReviewEnrollmentRow>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == route.EnrollmentId && x.ScopeId == scopeId, ct);
            var managed = await db.Set<ReviewV2LifecycleStateRow>().AsNoTracking().SingleOrDefaultAsync(x => x.EnrollmentId == route.EnrollmentId, ct);
            if (row is null || managed is null || managed.Generation != row.Generation) return FailRead(ReviewV2ReadError.Missing);
            SourceAdmissionBundle? targetBundle = null;
            ImmutableArray<ReviewerLifecycleAction> admitted = [];
            if (!guarded && route.Kind == ReviewV2RouteKind.LifecycleReceipt) return await Original();

            async Task<ReviewV2LifecycleReadResult> Original()
            {
                var receipt = await db.Set<ReviewV2LifecycleReceiptRow>().AsNoTracking().SingleOrDefaultAsync(x => x.OperationId == route.ReferenceId && x.EnrollmentId == row.Id && x.ScopeId == scopeId, ct);
                var op = await db.Set<ReviewOperationRow>().AsNoTracking().SingleOrDefaultAsync(x => x.OperationId == route.ReferenceId && x.Kind == 3 &&
                    x.ScopeId == scopeId && x.TargetId == row.Id && x.Issuer == caller.Actor.Issuer && x.Subject == caller.Actor.Subject, ct);
                if (receipt is null || op is null || receipt.Format != 2 || receipt.EventId != op.EventId ||
                    receipt.Revision != op.Revision || receipt.CommandDigest != op.BindingDigest ||
                    guarded && (receipt.Generation != row.Generation || receipt.Revision > row.Revision ||
                        !admitted.Contains((ReviewerLifecycleAction)receipt.Action)))
                    return FailRead(ReviewV2ReadError.Missing);
                return Finish(new(null, Receipt: new(op.EventId, op.OperationId, row.Id, receipt.Generation, receipt.Revision, op.RecordedAt)));
            }
            var target = await Authority(db, new(row.Issuer, row.Subject), false, false, ct);
            var enrolled = ReviewSnapshotCodec.Read<ReviewerEnrollment>(row.Payload);
            var source = await db.Set<ReviewV2LifecycleSourceRow>().AsNoTracking().SingleOrDefaultAsync(x => x.EnrollmentId == row.Id, ct);
            var containment = await db.Set<ReviewV2ContainmentRow>().AsNoTracking().SingleOrDefaultAsync(x => x.EnrollmentId == row.Id, ct);
            var fence = await db.Set<ReviewV2SubjectFenceRow>().AsNoTracking().SingleOrDefaultAsync(x => x.Issuer == row.Issuer && x.Subject == row.Subject, ct);
            var grant = await db.Set<ReviewV2DecisionGrant>().AsNoTracking().SingleOrDefaultAsync(x => x.EnrollmentId == row.Id, ct);
            if (source is null || containment is null || fence is null || target is null || source.Generation != row.Generation || containment.Generation != row.Generation ||
                grant is not null && (grant.Generation != row.Generation || grant.GrantRevision != target.GrantRevision || grant.ScopeId != scopeId)) return FailRead(ReviewV2ReadError.Unavailable);
            var sourcePin = ReviewSnapshotCodec.Read<ReviewV2SourcePin>(source.PinPayload);
            if (sourcePin.Version != source.Version || sourcePin.WithdrawalEpoch != source.WithdrawalEpoch || sourcePin.Withdrawn != source.Withdrawn) return FailRead(ReviewV2ReadError.Unavailable);
            var root = new ReviewV2ContainmentPin(containment.Id, containment.Version, enrolled.Actor, row.Id, row.Generation, containment.PlanDigest, containment.RecoveryBlocked || fence.RecoveryBlocked);
            if (!ReviewV2LifecycleFacts.TryAuthority(enrolled, target, sourcePin, root, out var pins, (ReviewV2CaseDecisionPermission)(grant?.Permissions ?? 0))) return FailRead(ReviewV2ReadError.Unavailable);
            if (guarded)
            {
                var bundle = await SourceManagedReadGuard.CurrentBundle(db, scopeId, target, sourceCodec, Now(), ct);
                if (bundle is null || bundle.Id != sourcePin.ProvenanceId || bundle.Revision != sourcePin.Version ||
                    sourcePin.ValidFrom != bundle.ValidFrom || sourcePin.ValidUntil != bundle.ValidUntil ||
                    sourcePin.WithdrawalEpoch != 0 || !ReviewV2LifecycleFacts.CurrentSource(sourcePin, Now()) || bundle.Actions.IsDefaultOrEmpty ||
                    !await db.Set<SourceAssertionRow>().AnyAsync(x => x.OperationId == bundle.OperationId &&
                        x.SourceId == sourcePin.SourceEnrollmentId && x.Generation == sourcePin.Generation &&
                        x.Kind == (int)SourceClaim.Identity && x.Digest == bundle.IdentityDigest, ct)) return FailRead(ReviewV2ReadError.Denied);
                targetBundle = bundle;
                admitted = bundle.Actions;
                var sponsor = await Authority(db, enrolled.ProposedBy, false, false, ct);
                if (sponsor?.HumanReference != enrolled.ProposerHumanReference ||
                    !trust.Current(sponsor, scopeId, ReviewCapability.ManageEnrollment, Now()) ||
                    !await SourceManagedReadGuard.Current(db, scopeId, sponsor, sourceCodec, Now(), ct))
                    return FailRead(ReviewV2ReadError.Denied);
                if (enrolled.IndependentReview is { } reviewPin)
                {
                    var approver = await Authority(db, reviewPin.Actor, false, false, ct);
                    if (approver is null || approver.EnrollmentId != reviewPin.ReviewerEnrollmentId ||
                        approver.Generation != reviewPin.ReviewerGeneration || approver.HumanReference != reviewPin.HumanReference ||
                        !trust.Current(approver, scopeId, ReviewCapability.ApproveEnrollment, Now()) ||
                        !await SourceManagedReadGuard.Current(db, scopeId, approver, sourceCodec, Now(), ct))
                        return FailRead(ReviewV2ReadError.Denied);
                }
                if (route.Kind == ReviewV2RouteKind.LifecycleReceipt) return await Original();
            }
            if(route.Kind==ReviewV2RouteKind.SecurityConfirmation){
                var codes=new[]{(ReviewCapability.Read,"review.read"),(ReviewCapability.Complete,"review.complete"),(ReviewCapability.Decide,"review.decide"),
                    (ReviewCapability.ManageEnrollment,"review.enrollment.manage"),(ReviewCapability.ApproveEnrollment,"review.enrollment.approve"),(ReviewCapability.SuspendAuthority,"review.authority.deny")}
                    .Where(x=>target.Capabilities.HasFlag(x.Item1)).Select(x=>x.Item2).ToList();
                if(((ReviewV2CaseDecisionPermission)(grant?.Permissions??0)).HasFlag(ReviewV2CaseDecisionPermission.Suspend))codes.Add("review.decision.suspend");
                if(((ReviewV2CaseDecisionPermission)(grant?.Permissions??0)).HasFlag(ReviewV2CaseDecisionPermission.Reopen))codes.Add("review.decision.reopen");
                return Finish(new(null, Confirmation: new(row.Id, row.Generation, row.Revision, pins!.ContextDigest, codes.Order(StringComparer.Ordinal).ToImmutableArray())));
            }
            var reconciliation = await LifecycleReconciliation(db, enrolled, containment, ct); if (reconciliation is null) return FailRead(ReviewV2ReadError.Unavailable);
            var actions = ImmutableArray.CreateBuilder<ReviewerLifecycleAction>(); var now = Now();
            var proposer = await Authority(db, enrolled.ProposedBy, false, false, ct);
            var reviewer = enrolled.IndependentReview is { } independent ? await Authority(db, independent.Actor, false, false, ct) : null;
            foreach (var action in Enum.GetValues<ReviewerLifecycleAction>())
            {
                var validEdge = action switch { ReviewerLifecycleAction.BindIdentity => enrolled.State == ReviewerEnrollmentState.Requested,
                    ReviewerLifecycleAction.ValidateMfa => enrolled.State is ReviewerEnrollmentState.IdentityBound or ReviewerEnrollmentState.Suspended,
                    ReviewerLifecycleAction.Review => enrolled.State == ReviewerEnrollmentState.MfaValidated,
                    ReviewerLifecycleAction.Activate => enrolled.State == ReviewerEnrollmentState.IndependentlyReviewed && !root.RecoveryBlocked,
                    ReviewerLifecycleAction.Suspend => enrolled.State == ReviewerEnrollmentState.Active, ReviewerLifecycleAction.Revoke => enrolled.State != ReviewerEnrollmentState.Revoked, _ => false };
                var capability = action is ReviewerLifecycleAction.Suspend or ReviewerLifecycleAction.Revoke ? ReviewCapability.SuspendAuthority :
                    action == ReviewerLifecycleAction.Review ? ReviewCapability.ApproveEnrollment : ReviewCapability.ManageEnrollment;
                if (guarded && !admitted.Contains(action)) continue;
                if (!validEdge || !trust.Acting(participant, scopeId, capability, now)) continue;
                if (action is not (ReviewerLifecycleAction.Suspend or ReviewerLifecycleAction.Revoke) && (!ReviewV2LifecycleFacts.CurrentSource(sourcePin, now) ||
                    !trust.Current(proposer, scopeId, ReviewCapability.ManageEnrollment, now) || proposer!.Actor != enrolled.ProposedBy || proposer.HumanReference != enrolled.ProposerHumanReference ||
                    authority.Actor == enrolled.Actor || authority.HumanReference == enrolled.HumanReference || enrolled.ProposedBy == enrolled.Actor ||
                    enrolled.ProposerHumanReference == enrolled.HumanReference || action == ReviewerLifecycleAction.Review &&
                        (authority.Actor == enrolled.ProposedBy || authority.HumanReference == enrolled.ProposerHumanReference))) continue;
                if (action is ReviewerLifecycleAction.Review or ReviewerLifecycleAction.Activate &&
                    (enrolled.MfaValidatedAt is not { } mfa || mfa > now || now - mfa > VerificationDecisionPolicy.AuthenticationLifetime + VerificationDecisionPolicy.ClockTolerance)) continue;
                if (action == ReviewerLifecycleAction.Activate)
                {
                    var review = enrolled.IndependentReview;
                    if (review is null || !trust.Current(reviewer, scopeId, ReviewCapability.ApproveEnrollment, now) || reviewer!.Actor != review.Actor ||
                        reviewer.HumanReference != review.HumanReference || reviewer.EnrollmentId != review.ReviewerEnrollmentId || reviewer.Generation != review.ReviewerGeneration ||
                        reviewer.GrantRevision != review.GrantRevision || reviewer.LifecycleRevision != review.LifecycleRevision || reviewer.Conflicts.Revision != review.ConflictRevision ||
                        reviewer.Actor == enrolled.Actor || reviewer.HumanReference == enrolled.HumanReference || reviewer.Actor == enrolled.ProposedBy || reviewer.HumanReference == enrolled.ProposerHumanReference ||
                        review.ProposerEnrollmentId != proposer!.EnrollmentId || review.ProposerGeneration != proposer.Generation || review.ProposerGrantRevision != proposer.GrantRevision ||
                        review.ProposerLifecycleRevision != proposer.LifecycleRevision || review.ProposerConflictRevision != proposer.Conflicts.Revision || review.ReviewedAt > now || review.ValidUntil <= now ||
                        review.ValidUntil - review.ReviewedAt > TimeSpan.FromMinutes(20) || managed.ReviewPinPayload is null ||
                        ReviewSnapshotCodec.Read<ReviewV2IndependentReviewPin>(managed.ReviewPinPayload) != OfflineReviewV2Lifecycle.ReviewPin(enrolled, target, pins!, sourcePin, root,
                            (ReviewV2CaseDecisionPermission)(grant?.Permissions ?? 0))) continue;
                }
                actions.Add(action);
            }
            if (challenge is not null && (!actions.Contains(challenge.Command.Action) || root.RecoveryBlocked || target.Active ||
                !await CheckChallengeAsync(db, challenge, caller, authority, pin, admission!, targetBundle!, enrolled, sourcePin,
                    pins!.ContextDigest, fence.Epoch, ct))) return FailRead(ReviewV2ReadError.Denied);
            if (consuming && challenge is not null)
                challenge.Consumption = new(new(enrolled, target, sourcePin, root,
                    managed.ReviewPinPayload is null ? null : ReviewSnapshotCodec.Read<ReviewV2IndependentReviewPin>(managed.ReviewPinPayload),
                    (ReviewV2CaseDecisionPermission)(grant?.Permissions ?? 0)), participant, pin, proposer, reviewer);
            return Finish(new(null, new(row.Id, row.Generation, row.Revision, enrolled.State, pins!.ContextDigest, actions.ToImmutable(), reconciliation.Value)));
        }
    }
}
