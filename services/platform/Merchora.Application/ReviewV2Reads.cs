using System.Collections.Immutable;
using Merchora.Domain;

namespace Merchora.Application.ReviewV2;

public enum ReviewV2ReadError { Denied, Missing, Unavailable }
public sealed record ReviewV2CriterionView(string CriterionCode, Guid EvidenceRef);
public sealed record ReviewV2DecisionOption(VerificationCommand Command, ImmutableArray<string> ReasonCodes);
public sealed record ReviewV2ContextView(Guid SellerId, Guid CaseId, Guid? CompletionId, SellerVerificationStatus Status,
    ReviewCompletionState? CompletionState, ReviewBinding Binding, ImmutableArray<ReviewV2CriterionView> Criteria,
    ImmutableArray<ReviewV2DecisionOption> DecisionOptions);
public sealed record ReviewV2ReceiptView(Guid EventId, Guid OperationId, Guid SellerId, Guid CaseId, Guid CompletionId,
    long InputRevision, DateTimeOffset RecordedAt);
public sealed record ReviewV2DecisionReceiptView(Guid EventId, Guid OperationId, Guid SellerId, Guid CaseId, long Revision, DateTimeOffset DecidedAt);
public sealed record ReviewV2ReadResult(ReviewV2ReadError? Error, ReviewV2ContextView? Context = null, ReviewV2ReceiptView? Receipt = null, ReviewV2DecisionReceiptView? Decision = null)
{
    public override string ToString() => nameof(ReviewV2ReadResult);
}
// Independent minimal read port; completion/decision writers require separate default-off generated profiles.
public interface IReviewV2Reads
{
    Task<ReviewV2ReadResult> ReadAsync(ReviewV2Route route, ReviewV2CallerFacts caller, CancellationToken ct);
}
