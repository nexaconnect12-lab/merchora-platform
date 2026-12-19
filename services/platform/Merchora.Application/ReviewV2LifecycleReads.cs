using System.Collections.Immutable;

namespace Merchora.Application.ReviewV2;

public sealed record ReviewV2LifecycleView(Guid EnrollmentId, long Generation, long Revision, ReviewerEnrollmentState State,
    string AuthorityBindingDigest, ImmutableArray<ReviewerLifecycleAction> Actions, ReviewV2ReconciliationState Reconciliation)
{ public override string ToString() => nameof(ReviewV2LifecycleView); }
public sealed record ReviewV2LifecycleOriginal(Guid EventId, Guid OperationId, Guid EnrollmentId, long Generation, long Revision, DateTimeOffset RecordedAt)
{ public override string ToString() => nameof(ReviewV2LifecycleOriginal); }
public sealed record ReviewV2SecurityConfirmation(Guid EnrollmentId,long Generation,long Revision,string AuthorityBindingDigest,ImmutableArray<string> CapabilityCodes)
{ public override string ToString()=>nameof(ReviewV2SecurityConfirmation); }
public sealed record ReviewV2LifecycleReadResult(ReviewV2ReadError? Error, ReviewV2LifecycleView? Context = null, ReviewV2LifecycleOriginal? Receipt = null,ReviewV2SecurityConfirmation? Confirmation=null)
{ public override string ToString() => nameof(ReviewV2LifecycleReadResult); }
public interface IReviewV2LifecycleReads
{
    Task<ReviewV2LifecycleReadResult> ReadAsync(ReviewV2Route route, ReviewV2CallerFacts caller, string sessionHash, CancellationToken ct);
}
