using Xunit;

namespace Merchora.Tests.Live;

[Collection("Owned shopping hosts")]
[Trait("Category","Live")]
public sealed class CustomerShoppingTests(LiveStack stack):IClassFixture<LiveStack>
{
    [LiveFact]
    public Task RestartAndConcurrentRetriesOnOwnedPostgres()=>MerchandisingTests.VerifyRestart(stack);
}

[Collection("Owned shopping hosts")]
[Trait("Category","Live")]
public sealed class ReservationCustomerShoppingTests(LiveStack stack):IClassFixture<LiveStack>
{
    [LiveFact]
    public Task BuyersRaceAndFailedDispatchRollsBackOnOwnedPostgres()=>MerchandisingTests.VerifyReservationRace(stack);
}

[Collection("Owned shopping hosts")]
[Trait("Category","Live")]
public sealed class SplitCustomerShoppingTests(LiveStack stack):IClassFixture<LiveStack>
{
    [LiveFact]
    public Task SplitCancellationReplayOnOwnedPostgres()=>MerchandisingTests.VerifySplit(stack);
}

[Collection("Owned shopping hosts")]
[Trait("Category","Live")]
public sealed class PaymentCustomerShoppingTests(LiveStack stack):IClassFixture<LiveStack>
{
    [LiveFact]
    public Task SplitPaymentAtomicityAndReconciliation()=>MerchandisingTests.VerifyPayments(stack);
}

[Collection("Owned shopping hosts")]
[Trait("Category","Live")]
public sealed class ReturnCustomerShoppingTests(LiveStack stack):IClassFixture<LiveStack>
{
    [LiveFact]
    public Task ShipmentAndRefundRecoverOnOwnedPostgres()=>MerchandisingTests.VerifyPayments(stack,true);
}

[Collection("Owned shopping hosts")]
[Trait("Category","Live")]
public sealed class ActivityCustomerShoppingTests(LiveStack stack):IClassFixture<LiveStack>
{
    [LiveFact]
    public Task ActivityAcknowledgementSurvivesRollbackRestartAndRace()=>MerchandisingTests.VerifyActivity(stack);
}

[Collection("Owned shopping hosts")]
[Trait("Category","Live")]
public sealed class LoadCustomerShoppingTests(LiveStack stack):IClassFixture<LiveStack>
{
    [LiveFact]
    public Task ConcurrentCheckoutAndCancellationRecoverAfterRestart()=>MerchandisingTests.VerifyLoad(stack);
}

[Collection("Owned shopping hosts")]
[Trait("Category","Live")]
public sealed class SupplyCustomerShoppingTests(LiveStack stack):IClassFixture<LiveStack>
{
    [LiveFact]
    public Task ReplenishmentReopensInBothApps()=>MerchandisingTests.VerifySupply(stack);
}

[Collection("Owned shopping hosts")]
[Trait("Category","Live")]
public sealed class PromotionCustomerShoppingTests(LiveStack stack):IClassFixture<LiveStack>
{
    [LiveFact]
    public Task DiscountedSellerAllocationsSurviveRestart()=>MerchandisingTests.VerifyPromotion(stack);
}
