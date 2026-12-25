namespace Merchora.Application.ReviewV2;

public sealed record ReviewV2LifecycleContext(ReviewerEnrollment Enrollment, ReviewAuthority ProspectiveAuthority,
    ReviewV2SourcePin Source, ReviewV2ContainmentPin Containment, ReviewV2IndependentReviewPin? ReviewPin = null,
    ReviewV2CaseDecisionPermission DecisionPermissions = ReviewV2CaseDecisionPermission.None)
{
    public override string ToString() => nameof(ReviewV2LifecycleContext);
}
public sealed record ReviewV2IndependentReviewPin(string Format, Guid EnrollmentId, long Generation, long EnrollmentRevision,
    string ProspectiveGrantDigest, string SourceDigest, string ContainmentPlanDigest, string ReviewDigest)
{
    public const string Version = "merchora-review-v2/independent-review/2";
    public override string ToString() => nameof(ReviewV2IndependentReviewPin);
}
public sealed record ReviewV2LifecycleEvaluation(ReviewerLifecycleError? Error, ReviewerLifecycleProposal? Proposal, ReviewV2IndependentReviewPin? ReviewPin,
    string? CommandDigest = null)
{
    public bool Allowed => Error is null && Proposal is not null;
    public override string ToString() => nameof(ReviewV2LifecycleEvaluation);
}

// Proposals only. Callers must establish authenticity/current roots, then recheck under transaction locks before commit.
public sealed class OfflineReviewV2Lifecycle
{
    private readonly OfflineReviewerLifecycle transitions;
    public OfflineReviewV2Lifecycle(OfflineReviewTrust securityTrust, TimeSpan independentReviewLifetime)
        => transitions = new(securityTrust, independentReviewLifetime);

    public ReviewV2LifecycleEvaluation Evaluate(ReviewV2LifecycleContext? context, ReviewV2LifecycleCommand? command,
        ReviewParticipant? actor, ReviewV2SessionPin? session, ReviewV2ProofBinding? binding,
        ReviewV2AttestationQuery? query, ReviewV2IdentityStep? identity, ReviewV2MfaStep? mfa, ReviewV2MfaRoot? root,
        ReviewAuthority? proposer, ReviewAuthority? reviewer, DateTimeOffset now)
    {
        static ReviewV2LifecycleEvaluation Deny(ReviewerLifecycleError error) => new(error, null, null);
        if (context is null || command is null || actor?.Authentication is null || actor.Authority is null ||
            !ReviewV2LifecycleFacts.TryAuthority(context.Enrollment, context.ProspectiveAuthority, context.Source, context.Containment, out var pins, context.DecisionPermissions) ||
            !ReviewV2LifecycleFacts.Binding(binding, session, now) || session!.Purpose != ReviewV2Purpose.SecurityManagement ||
            session.Actor != actor.Authority.Actor || actor.Authentication.Actor != session.Actor ||
            actor.Authentication.AuthorizedParty != ReviewV2Profile.For(ReviewV2Purpose.SecurityManagement).Client ||
            actor.Authentication.Audience != ReviewV2Profile.For(ReviewV2Purpose.SecurityManagement).Audience ||
            !ReviewV2Canonical.TryCommand(command, actor.Authority.Actor, out var digest)) return Deny(ReviewerLifecycleError.InvalidInput);
        var enrollment = context.Enrollment;
        if (command.Generation != enrollment.Generation || command.ExpectedRevision != enrollment.Revision ||
            command.AuthorityBindingDigest != pins!.ContextDigest || binding!.AuthorityBindingDigest != pins.ContextDigest ||
            binding.CommandDigest != digest || binding.OperationId != command.OperationId || binding.Action != command.Action ||
            binding.EnrollmentId != enrollment.Id || command.Route.EnrollmentId != enrollment.Id || binding.Generation != enrollment.Generation ||
            binding.ExpectedRevision != enrollment.Revision || binding.ScopeId != enrollment.ScopeId || binding.Target != enrollment.Actor ||
            binding.HumanReference != enrollment.HumanReference) return Deny(ReviewerLifecycleError.RevisionConflict);
        var denial = command.Action is ReviewerLifecycleAction.Suspend or ReviewerLifecycleAction.Revoke;
        if (denial)
        {
            if (query is not null || identity is not null || mfa is not null || root is not null || command.IdentityAttestation is not null ||
                command.MfaAttestation is not null) return Deny(ReviewerLifecycleError.InvalidInput);
        }
        else
        {
            if (!ReviewV2LifecycleFacts.CurrentSource(context.Source, now)) return Deny(ReviewerLifecycleError.AuthorityDenied);
            if (command.Action == ReviewerLifecycleAction.Activate && context.Containment.RecoveryBlocked) return Deny(ReviewerLifecycleError.AuthorityDenied);
            if (command.Action == ReviewerLifecycleAction.Activate && (context.ReviewPin is null ||
                context.ReviewPin != ReviewPin(enrollment, context.ProspectiveAuthority, pins, context.Source, context.Containment, context.DecisionPermissions)))
                return Deny(ReviewerLifecycleError.ProofUnavailable);
            if (query is null || query.Binding != binding || query.Now != now || query.ReauthenticateAfter != enrollment.ReauthenticateAfter)
                return Deny(ReviewerLifecycleError.ProofUnavailable);
            if (command.Action == ReviewerLifecycleAction.BindIdentity)
            {
                if (mfa is not null || root is not null || command.MfaAttestation is not null || !Nullable.Equals(command.IdentityAttestation, query.Reference) ||
                    !ReviewV2LifecycleFacts.IdentityStep(identity, context.Source, session, query)) return Deny(ReviewerLifecycleError.ProofUnavailable);
            }
            else if (identity is not null || command.IdentityAttestation is not null || !Nullable.Equals(command.MfaAttestation, query.Reference) ||
                !ReviewV2LifecycleFacts.MfaStep(mfa, root, context.Source, session, query,
                    command.Action is ReviewerLifecycleAction.Review or ReviewerLifecycleAction.Activate ? enrollment.MfaValidatedAt : null))
                return Deny(ReviewerLifecycleError.ProofUnavailable);
        }
        var proof = identity?.Fact is { } fact ? new ReviewerIdentityProof(binding!.Target, binding.HumanReference, binding.ScopeId,
            fact.ProvenanceId, fact.ValidFrom, fact.ValidUntil) : null;
        var result = transitions.EvaluateVerifiedTarget(enrollment, new(command.OperationId, enrollment.Id, command.ExpectedRevision, command.Action, command.ReasonCode),
            actor, proof, mfa?.Fact.AuthenticatedAt, proposer, reviewer, now);
        if (!result.Allowed) return Deny(result.Error ?? ReviewerLifecycleError.InvalidInput);
        var reviewPin = command.Action == ReviewerLifecycleAction.Review ?
            ReviewPin(result.Proposal!.Next, context.ProspectiveAuthority with { State = result.Proposal.Next.State,
                Active = false, LifecycleRevision = result.Proposal.Next.Revision }, pins, context.Source, context.Containment, context.DecisionPermissions) :
                command.Action == ReviewerLifecycleAction.Activate ? context.ReviewPin : null;
        if (command.Action == ReviewerLifecycleAction.Review && reviewPin is null) return Deny(ReviewerLifecycleError.InvalidInput);
        return new(null, result.Proposal, reviewPin, digest);
    }

    // Canonical companion to the unchanged internal independent-review record, persisted only by a later adapter.
    public static ReviewV2IndependentReviewPin? ReviewPin(ReviewerEnrollment enrollment, ReviewAuthority authority, ReviewV2LifecyclePins pins,
        ReviewV2SourcePin source, ReviewV2ContainmentPin containment, ReviewV2CaseDecisionPermission decisions = ReviewV2CaseDecisionPermission.None)
    {
        if (!ReviewV2LifecycleFacts.TryAuthority(enrollment, authority, source, containment, out var expected, decisions) ||
            enrollment.IndependentReview is null || enrollment.State != ReviewerEnrollmentState.IndependentlyReviewed ||
            pins.Format != ReviewV2LifecyclePins.Version || !ReviewV2Syntax.Digest(pins.ProspectiveGrantDigest) ||
            pins.ProspectiveGrantDigest != expected!.ProspectiveGrantDigest || ReviewV2LifecycleFacts.SourceDigest(source) is not { } sourceDigest) return null;
        // TryAuthority validates and canonically normalizes every existing independent-review field, including UTC offsets.
        if (!ReviewV2Canonical.TryAuthority(enrollment, authority, decisions, out var canonical)) return null;
        return new(ReviewV2IndependentReviewPin.Version, enrollment.Id, enrollment.Generation, enrollment.Revision,
            pins.ProspectiveGrantDigest, sourceDigest, containment.PlanDigest, canonical!.ContextDigest);
    }
}

// Future infrastructure must own the real connection/transaction and implement this lifetime. A token is not proof of atomicity.
public interface IReviewV2LifecycleTransaction
{
    Guid TransactionId { get; }
    Guid OperationId { get; }
    string CommandDigest { get; }
    bool IsActive { get; }
}
public sealed record ReviewV2Consumption(Guid TransactionId, Guid OperationId, string CommandDigest, string SessionDigest,
    string ReferenceDigest, Guid ProvenanceId, ReviewerLifecycleAction Action)
{
    public override string ToString() => nameof(ReviewV2Consumption);
}
public static class ReviewV2ConsumptionContracts
{
    // Returns a proposal, never records consumption. Existing rows are checked by the future atomic unique reservation/receipt adapter.
    public static bool TryPlanMfa(IReviewV2LifecycleTransaction? transaction, ReviewV2AttestationQuery? query, ReviewV2SessionPin? session,
        ReviewV2SourcePin? source, ReviewV2MfaRoot? root, ReviewV2MfaStep? step, DateTimeOffset? minimumAuthentication, out ReviewV2Consumption? consumption)
    {
        consumption = null;
        return ReviewV2LifecycleFacts.MfaStep(step, root, source, session, query, minimumAuthentication) &&
            TryPlan(transaction, query, session, step!.Fact.ProvenanceId, out consumption);
    }
    public static bool TryPlanIdentity(IReviewV2LifecycleTransaction? transaction, ReviewV2AttestationQuery? query, ReviewV2SessionPin? session,
        ReviewV2SourcePin? source, ReviewV2IdentityStep? step, out ReviewV2Consumption? consumption)
    {
        consumption = null;
        return ReviewV2LifecycleFacts.IdentityStep(step, source, session, query) && TryPlan(transaction, query, session, step!.Fact.ProvenanceId, out consumption);
    }
    private static bool TryPlan(IReviewV2LifecycleTransaction? transaction, ReviewV2AttestationQuery? query, ReviewV2SessionPin? session,
        Guid provenanceId, out ReviewV2Consumption? consumption)
    {
        consumption = null;
        if (transaction is null || !transaction.IsActive || transaction.TransactionId == Guid.Empty || query is null ||
            !query.Reference.IsInitialized || provenanceId == Guid.Empty || !ReviewV2LifecycleFacts.Binding(query.Binding, session, query.Now) ||
            query.Binding.Action is ReviewerLifecycleAction.Suspend or ReviewerLifecycleAction.Revoke || transaction.OperationId != query.Binding.OperationId ||
            transaction.CommandDigest != query.Binding.CommandDigest) return false;
        consumption = new(transaction.TransactionId, transaction.OperationId, transaction.CommandDigest, ReviewV2LifecycleFacts.SessionDigest(session)!,
            ReviewV2LifecycleFacts.ReferenceDigest(query.Reference)!, provenanceId, query.Binding.Action);
        return true;
    }
}
public interface IReviewV2TransactionalAttestations
{
    // All lookups/locks/consumption share this caller's actual transaction, including sessions, state/audit/receipt/outbox.
    // No independent commit, network I/O, signature acquisition or fallback resolver in these methods.
    Task<ReviewV2PortResult<ReviewV2IdentityStep>> ResolveIdentityForCommitAsync(IReviewV2LifecycleTransaction transaction, ReviewV2AttestationQuery query, CancellationToken ct);
    Task<ReviewV2PortResult<ReviewV2MfaStep>> ResolveMfaForCommitAsync(IReviewV2LifecycleTransaction transaction, ReviewV2AttestationQuery query, CancellationToken ct);
}
public interface IReviewV2TransactionalSessions
{
    Task<ReviewV2PortResult<ReviewV2SessionPin>> LockCurrentAsync(IReviewV2LifecycleTransaction transaction, string localSessionDigest, CancellationToken ct);
}

public enum ReviewV2LifecycleReplayResult { NewOperation, OriginalReceipt, Conflict, Denied }
public sealed record ReviewV2LifecycleReservation(string Format, Guid OperationId, string CommandDigest, IdentityKey Actor,
    Guid ScopeId, Guid EnrollmentId, long Generation, Guid EventId, long Revision, DateTimeOffset RecordedAt)
{
    public const string Version = "merchora-review-v2/lifecycle-receipt/2";
    public override string ToString() => nameof(ReviewV2LifecycleReservation);
}
public static class ReviewV2LifecycleReplay
{
    // Adapter must first lock/load this operation in the same transaction. No receipt is returned without current scoped access.
    // Does not inspect new transition/proof eligibility: committed work remains original even after those preconditions expire.
    public static ReviewV2LifecycleReplayResult Inspect(OfflineReviewTrust trust, ReviewV2LifecycleCommand? command, Guid currentScope,
        ReviewParticipant? actor, ReviewV2SessionPin? session, ReviewV2LifecycleReservation? existing, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(trust);
        var profile = ReviewV2Profile.For(ReviewV2Purpose.SecurityManagement);
        if (command is null || !ReviewV2LifecycleFacts.LiveSession(session, now) || session!.Purpose != ReviewV2Purpose.SecurityManagement ||
            actor?.Authentication is null || actor.Authority is null || session.Actor != actor.Authority.Actor ||
            actor.Authentication.AuthorizedParty != profile.Client || actor.Authentication.Audience != profile.Audience ||
            !new[] { ReviewCapability.ManageEnrollment, ReviewCapability.ApproveEnrollment, ReviewCapability.SuspendAuthority }
                .Any(capability => trust.Acting(actor, currentScope, capability, now)) ||
            !ReviewV2Canonical.TryCommand(command, actor.Authority.Actor, out var digest)) return ReviewV2LifecycleReplayResult.Denied;
        if (existing is null) return ReviewV2LifecycleReplayResult.NewOperation;
        return existing.Format == ReviewV2LifecycleReservation.Version && existing.OperationId == command.OperationId && existing.CommandDigest == digest &&
            existing.Actor == actor.Authority.Actor && existing.ScopeId == currentScope && existing.EnrollmentId == command.Route.EnrollmentId && existing.Generation == command.Generation &&
            existing.EventId != Guid.Empty && existing.Revision > 0 && existing.Revision - 1 == command.ExpectedRevision && existing.RecordedAt <= now ?
            ReviewV2LifecycleReplayResult.OriginalReceipt : ReviewV2LifecycleReplayResult.Conflict;
    }
}
