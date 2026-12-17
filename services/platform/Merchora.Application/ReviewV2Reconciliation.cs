using System.Collections.Immutable;
using System.Globalization;
using Merchora.Domain;

namespace Merchora.Application.ReviewV2;

public enum ReviewV2DenyEffect { ProviderDisable, ProviderLogout, LocalSessions }
public enum ReviewV2EffectState { Pending, InFlight, Unknown, Succeeded, Blocked }
public enum ReviewV2ReconciliationState { NotRequired, Pending, Blocked, Confirmed }
public sealed record ReviewV2EffectTarget(Guid ObligationId, Guid OperationId, Guid EventId, IdentityKey Target,
    Guid EnrollmentId, long Generation, long DenialRevision, Guid ContainmentId, long ContainmentVersion,
    string PlanDigest, ReviewV2DenyEffect Effect, string DestinationCode, string IdempotencyDigest)
{
    public override string ToString() => nameof(ReviewV2EffectTarget);
}
public sealed record ReviewV2EffectSnapshot(ReviewV2EffectTarget Target, ReviewV2EffectState State, int Attempts, int Probes,
    Guid? LeaseToken, DateTimeOffset? LeaseUntil, DateTimeOffset NextAttemptAt, bool PostconditionVerified,
    bool UnsafeDelivery, string? EvidenceDigest)
{
    public override string ToString() => nameof(ReviewV2EffectSnapshot);
}
public sealed record ReviewV2ReconciliationBudget(int MaximumAttempts, int MaximumProbes, TimeSpan Lease, TimeSpan UpstreamDeadline)
{
    public bool Valid => MaximumAttempts is >= 1 and <= 5 && MaximumProbes is >= 1 and <= 5 &&
        Lease > TimeSpan.Zero && Lease <= TimeSpan.FromSeconds(15) && UpstreamDeadline > TimeSpan.Zero &&
        UpstreamDeadline <= TimeSpan.FromSeconds(5) && UpstreamDeadline < Lease;
}
// No I/O or worker implementation: every result is a proposed next snapshot to CAS in a later adapter.
public static class ReviewV2Reconciliation
{
    private static bool TargetShape(ReviewV2EffectTarget? target) => target is not null && target.ObligationId != Guid.Empty && target.OperationId != Guid.Empty &&
        target.EventId != Guid.Empty && ReviewV2LifecycleFacts.Identity(target.Target) && target.EnrollmentId != Guid.Empty && target.Generation > 0 &&
        target.DenialRevision > 0 && target.ContainmentId != Guid.Empty && target.ContainmentVersion > 0 && ReviewV2Syntax.Digest(target.PlanDigest) &&
        Enum.IsDefined(target.Effect) && ReviewV2Syntax.Code(target.DestinationCode);
    public static string? Idempotency(ReviewV2EffectTarget? target) => !TargetShape(target) ? null : ReviewV2LifecycleFacts.Hash("merchora-review-v2/denial-effect/2",
        new { obligation = target!.ObligationId.ToString("D"), operation = target.OperationId.ToString("D"), sourceEvent = target.EventId.ToString("D"),
            issuer = target.Target.Issuer, subject = target.Target.Subject, enrollment = target.EnrollmentId.ToString("D"),
            generation = target.Generation.ToString(CultureInfo.InvariantCulture), revision = target.DenialRevision.ToString(CultureInfo.InvariantCulture),
            containment = target.ContainmentId.ToString("D"), version = target.ContainmentVersion.ToString(CultureInfo.InvariantCulture), target.PlanDigest,
            effect = target.Effect.ToString(), target.DestinationCode });
    public static bool Target(ReviewV2EffectTarget? target) => TargetShape(target) && ReviewV2Syntax.Digest(target!.IdempotencyDigest) && target.IdempotencyDigest == Idempotency(target);
    public static bool Snapshot(ReviewV2EffectSnapshot? value, ReviewV2ReconciliationBudget? budget) => budget is { Valid: true } && value is not null &&
        Target(value.Target) && Enum.IsDefined(value.State) && value.Attempts >= 0 && value.Attempts <= budget.MaximumAttempts &&
        value.Probes >= 0 && value.Probes <= budget.MaximumProbes && (value.EvidenceDigest is null || ReviewV2Syntax.Digest(value.EvidenceDigest)) &&
        (value.State == ReviewV2EffectState.InFlight ? value.LeaseToken is { } token && token != Guid.Empty && value.LeaseUntil is not null && value.UnsafeDelivery && value.Attempts > 0 :
            value.LeaseToken is null && value.LeaseUntil is null) &&
        (value.State != ReviewV2EffectState.Unknown || value.UnsafeDelivery) &&
        (value.State != ReviewV2EffectState.Pending || !value.UnsafeDelivery && !value.PostconditionVerified) &&
        (value.State != ReviewV2EffectState.Succeeded || value.PostconditionVerified && value.EvidenceDigest is not null) &&
        (!value.PostconditionVerified || value.EvidenceDigest is not null);
    public static bool Matches(ReviewV2EffectTarget target, ReviewV2ContainmentPin? current) => current is not null && current.Target == target.Target &&
        current.EnrollmentId == target.EnrollmentId && current.Generation == target.Generation && current.Id == target.ContainmentId &&
        current.Version == target.ContainmentVersion && current.PlanDigest == target.PlanDigest && current.RecoveryBlocked;

    public static bool TryPlanDenial(IReviewV2LifecycleTransaction? transaction, ReviewV2LifecycleEvaluation? evaluation, Guid eventId,
        ReviewV2EffectTarget? target, ReviewV2ContainmentPin? containment, ImmutableArray<Guid> affectedScopes, ImmutableArray<Guid> authorizedScopes,
        out ReviewV2EffectSnapshot? obligation)
    {
        obligation = null;
        if (transaction is null || !transaction.IsActive || transaction.TransactionId == Guid.Empty || !ReviewV2Syntax.Digest(transaction.CommandDigest) ||
            evaluation is not { Allowed: true } || evaluation.CommandDigest != transaction.CommandDigest || evaluation.Proposal is not { } denial ||
            denial.Previous is not { } previous || denial.Next is not { } next || !denial.DisableAuthority || !denial.ReconcileSessions ||
            !Target(target) || eventId == Guid.Empty || previous.Revision is < 0 or long.MaxValue || next.Revision != previous.Revision + 1 ||
            next.Id != previous.Id || next.Actor != previous.Actor || next.Generation != previous.Generation || next.ScopeId != previous.ScopeId ||
            next.HumanReference != previous.HumanReference || next.MfaValidatedAt is not null || next.IndependentReview is not null || next.ReauthenticateAfter != denial.ProposedAt ||
            !(next.State == ReviewerEnrollmentState.Suspended && previous.State == ReviewerEnrollmentState.Active ||
              next.State == ReviewerEnrollmentState.Revoked && Enum.IsDefined(previous.State) && previous.State != ReviewerEnrollmentState.Revoked) ||
            target!.OperationId != transaction.OperationId || target.OperationId != denial.OperationId || target.EventId != eventId ||
            target.Target != next.Actor || target.EnrollmentId != next.Id || target.Generation != next.Generation || target.DenialRevision != next.Revision ||
            !Matches(target, containment) || affectedScopes.IsDefaultOrEmpty || affectedScopes.Length > 32 || authorizedScopes.IsDefaultOrEmpty || authorizedScopes.Length > 32 ||
            affectedScopes.Contains(Guid.Empty) || authorizedScopes.Contains(Guid.Empty) || affectedScopes.Distinct().Count() != affectedScopes.Length ||
            authorizedScopes.Distinct().Count() != authorizedScopes.Length || !affectedScopes.Contains(next.ScopeId) || !authorizedScopes.Contains(next.ScopeId)) return false;
        obligation = new(target, ScopePermits(affectedScopes, authorizedScopes) ? ReviewV2EffectState.Pending : ReviewV2EffectState.Blocked,
            0, 0, null, null, denial.ProposedAt, false, false, null);
        return true;
    }

    // Exact trusted scope sets come from the approved containment root and current actor coverage, never from worker/browser fields.
    public static bool ScopePermits(IEnumerable<Guid>? affectedScopes, IEnumerable<Guid>? authorizedScopes)
    {
        if (affectedScopes is null || authorizedScopes is null) return false;
        var affected = affectedScopes.Take(33).ToArray(); var authorized = authorizedScopes.Take(33).ToArray();
        return affected.Length is >= 1 and <= 32 && authorized.Length is >= 1 and <= 32 &&
            !affected.Contains(Guid.Empty) && !authorized.Contains(Guid.Empty) && affected.Distinct().Count() == affected.Length &&
            authorized.Distinct().Count() == authorized.Length && affected.All(authorized.Contains);
    }
    public static ReviewV2EffectSnapshot? Claim(ReviewV2EffectSnapshot? value, ReviewV2ContainmentPin? current, ReviewV2ReconciliationBudget? budget,
        Guid leaseToken, DateTimeOffset now)
    {
        if (!Snapshot(value, budget) || leaseToken == Guid.Empty || value!.State != ReviewV2EffectState.Pending || value.UnsafeDelivery ||
            value.Attempts >= budget!.MaximumAttempts || value.NextAttemptAt > now || !Matches(value.Target, current) ||
            ReviewValues.Deadline(now, budget.Lease) is not { } until) return null;
        return value with { State = ReviewV2EffectState.InFlight, Attempts = value.Attempts + 1, LeaseToken = leaseToken, LeaseUntil = until,
            UnsafeDelivery = true, PostconditionVerified = false, EvidenceDigest = null };
    }
    public static ReviewV2EffectSnapshot? Expire(ReviewV2EffectSnapshot? value, ReviewV2ReconciliationBudget? budget, DateTimeOffset now)
        => !Snapshot(value, budget) || value!.State != ReviewV2EffectState.InFlight || value.LeaseUntil > now ? null :
            value with { State = ReviewV2EffectState.Unknown, LeaseToken = null, LeaseUntil = null };

    // A transport acknowledgment is not a verified result. Adapter evidence is a trusted synthetic input here.
    public static ReviewV2EffectSnapshot? Settle(ReviewV2EffectSnapshot? value, ReviewV2ContainmentPin? current, ReviewV2ReconciliationBudget? budget,
        Guid leaseToken, DateTimeOffset now, bool postconditionVerified, bool deliveryQuiescent, string evidenceDigest)
    {
        if (!Snapshot(value, budget) || !Matches(value!.Target, current) || value.State != ReviewV2EffectState.InFlight || value.LeaseToken != leaseToken ||
            value.LeaseUntil <= now || now < value.LeaseUntil - budget!.Lease || !ReviewV2Syntax.Digest(evidenceDigest)) return null;
        var state = postconditionVerified ? ReviewV2EffectState.Succeeded : deliveryQuiescent ? ReviewV2EffectState.Pending : ReviewV2EffectState.Unknown;
        if (state == ReviewV2EffectState.Pending && value.Attempts >= budget!.MaximumAttempts) state = ReviewV2EffectState.Blocked;
        var next = ReviewValues.Deadline(now, TimeSpan.FromSeconds(1 << (value.Attempts - 1)));
        if (next is null) return null;
        return value with { State = state, LeaseToken = null, LeaseUntil = null, PostconditionVerified = postconditionVerified,
            UnsafeDelivery = !deliveryQuiescent, EvidenceDigest = evidenceDigest, NextAttemptAt = next.Value };
    }
    // Explicitly models postcondition and quiescence independently; neither can be inferred from a favorable probe.
    public static ReviewV2EffectSnapshot? Probe(ReviewV2EffectSnapshot? value, ReviewV2ContainmentPin? current, ReviewV2ReconciliationBudget? budget,
        bool postconditionVerified, bool deliveryQuiescent, string evidenceDigest)
    {
        if (!Snapshot(value, budget) || !Matches(value!.Target, current) || value.State is not (ReviewV2EffectState.Unknown or ReviewV2EffectState.Succeeded) ||
            value.State == ReviewV2EffectState.Succeeded && !value.UnsafeDelivery ||
            value.Probes >= budget!.MaximumProbes || !ReviewV2Syntax.Digest(evidenceDigest)) return null;
        var state = postconditionVerified ? ReviewV2EffectState.Succeeded : value.Probes + 1 >= budget.MaximumProbes ? ReviewV2EffectState.Blocked :
            deliveryQuiescent ? value.Attempts < budget.MaximumAttempts ? ReviewV2EffectState.Pending : ReviewV2EffectState.Blocked : ReviewV2EffectState.Unknown;
        return value with { State = state, Probes = value.Probes + 1, PostconditionVerified = postconditionVerified,
            UnsafeDelivery = !deliveryQuiescent, EvidenceDigest = evidenceDigest };
    }
    public static ReviewV2EffectSnapshot? Block(ReviewV2EffectSnapshot? value, ReviewV2ReconciliationBudget? budget)
        => !Snapshot(value, budget) || value!.State == ReviewV2EffectState.InFlight ? null : value with { State = ReviewV2EffectState.Blocked };

    // A complete, approved exact obligation list is required. Missing projection returns null, never guessed success.
    public static ReviewV2ReconciliationState? Project(ImmutableArray<ReviewV2EffectSnapshot> effects, ImmutableArray<ReviewV2EffectTarget> requiredTargets,
        bool approvedPlan, bool approvedNoEffects, ReviewV2ReconciliationBudget? budget)
    {
        if (!approvedPlan || budget is not { Valid: true } || effects.IsDefault || requiredTargets.IsDefault || effects.Length > 32 || requiredTargets.Length > 32 ||
            requiredTargets.Any(x => !Target(x)) || requiredTargets.Select(x => x.ObligationId).Distinct().Count() != requiredTargets.Length || effects.Any(x => !Snapshot(x, budget)) ||
            effects.Select(x => x.Target.ObligationId).Distinct().Count() != effects.Length || effects.Length != requiredTargets.Length ||
            effects.Any(x => !requiredTargets.Contains(x.Target))) return null;
        if (effects.Length == 0) return approvedNoEffects ? ReviewV2ReconciliationState.NotRequired : null;
        if (approvedNoEffects) return null;
        if (effects.Any(x => x.State is ReviewV2EffectState.Blocked or ReviewV2EffectState.Unknown || x.State == ReviewV2EffectState.Succeeded && x.UnsafeDelivery))
            return ReviewV2ReconciliationState.Blocked;
        return effects.All(x => x.State == ReviewV2EffectState.Succeeded && x.PostconditionVerified && !x.UnsafeDelivery) ?
            ReviewV2ReconciliationState.Confirmed : ReviewV2ReconciliationState.Pending;
    }
    public static bool RecoveryFenced(ImmutableArray<ReviewV2EffectSnapshot> subjectWideEffects, bool completeSubjectProjection,
        ReviewV2ReconciliationBudget? budget) => !completeSubjectProjection || subjectWideEffects.IsDefault || subjectWideEffects.Length > 128 || budget is not { Valid: true } ||
        subjectWideEffects.Any(x => !Snapshot(x, budget) || x.UnsafeDelivery || x.State != ReviewV2EffectState.Succeeded || !x.PostconditionVerified);
}
public interface IReviewV2TransactionalReconciliation
{
    // Future adapter must insert obligations/fences in the same denial transaction; failure rolls back state/audit/receipt too.
    Task<ReviewV2PortResult<ReviewV2EffectSnapshot>> AppendDenialAsync(IReviewV2LifecycleTransaction transaction, ReviewV2EffectTarget target, CancellationToken ct);
}
