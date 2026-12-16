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
public sealed record ReviewV2ReadResult(ReviewV2ReadError? Error, ReviewV2ContextView? Context = null, ReviewV2ReceiptView? Receipt = null)
{
    public override string ToString() => nameof(ReviewV2ReadResult);
}
// Only this read port is registered in the isolated v2 host; no completion writer or proof/supplier port.
public interface IReviewV2Reads
{
    Task<ReviewV2ReadResult> ReadAsync(ReviewV2Route route, ReviewV2CallerFacts caller, CancellationToken ct);
}
