using Merchora.Application.ReviewV2;
using Xunit;

namespace Merchora.Tests;

public sealed class ReviewV2CutoverTests
{
    private static ReviewV2CutoverReview Reviewed => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 9007199254740993,
        9007199254740993, 9007199254740993, true, true, true, true, true, true, true, false);
    [Fact]
    public void AcceptanceIsLosslessAndNeverInventsHistoryOrAuthorizesRollback()
    {
        var value = Reviewed; Assert.True(ReviewV2CutoverContract.Ready(value)); Assert.False(ReviewV2CutoverContract.Ready(null));
        foreach (var invalid in new[] { value with { ExpectedRevision = -1 }, value with { ExpectedRevision = long.MaxValue }, value with { HistoryCount = 0 },
            value with { ReconciledRevision = value.ExpectedRevision - 1 }, value with { CutoverId = Guid.Empty }, value with { CaseId = Guid.Empty },
            value with { SellerId = Guid.Empty }, value with { ScopeId = Guid.Empty }, value with { IsRollback = true } }) Assert.False(ReviewV2CutoverContract.Ready(invalid));
    }
    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)] [InlineData(6)]
    public void EveryReviewedDrainIdentityReadWriteAndHistoryGateIsRequired(int missing)
    {
        var value = Reviewed;
        value = missing switch { 0 => value with { OldRequestsDrained = false }, 1 => value with { UncertainOperationsResolved = false },
            2 => value with { LegacyWriterAccessRevoked = false }, 3 => value with { LegacyReadsFenced = false }, 4 => value with { OldClientSessionsDenied = false },
            5 => value with { HistoryPreserved = false }, _ => value with { IndependentOwnerReview = false } };
        Assert.False(ReviewV2CutoverContract.Ready(value));
    }
}
