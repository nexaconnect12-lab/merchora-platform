namespace Merchora.Application.ReviewV2;

// Offline operator acceptance contract only. Supplied booleans are not attestations or permission to activate anything.
public sealed record ReviewV2CutoverReview(Guid CutoverId, Guid ScopeId, Guid SellerId, Guid CaseId, long ExpectedRevision,
    long ReconciledRevision, long HistoryCount, bool OldRequestsDrained, bool UncertainOperationsResolved,
    bool LegacyWriterAccessRevoked, bool LegacyReadsFenced, bool OldClientSessionsDenied, bool HistoryPreserved,
    bool IndependentOwnerReview, bool IsRollback);
public static class ReviewV2CutoverContract
{
    public static bool Ready(ReviewV2CutoverReview? value) => value is not null && value.CutoverId != Guid.Empty && value.ScopeId != Guid.Empty &&
        value.SellerId != Guid.Empty && value.CaseId != Guid.Empty && value.ExpectedRevision >= 0 && value.ExpectedRevision < long.MaxValue &&
        value.ExpectedRevision == value.ReconciledRevision && value.HistoryCount == value.ExpectedRevision && value.OldRequestsDrained &&
        value.UncertainOperationsResolved && value.LegacyWriterAccessRevoked && value.LegacyReadsFenced && value.OldClientSessionsDenied &&
        value.HistoryPreserved && value.IndependentOwnerReview && !value.IsRollback;
}
