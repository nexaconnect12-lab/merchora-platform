using Xunit;

namespace Merchora.Tests.Live;

[Trait("Category","Live")]
public sealed class CustomerShoppingTests(LiveStack stack):IClassFixture<LiveStack>
{
    [LiveFact]
    public Task RestartAndConcurrentRetriesOnOwnedPostgres()=>MerchandisingTests.VerifyRestart(stack);
}

[Trait("Category","Live")]
public sealed class ReservationCustomerShoppingTests(LiveStack stack):IClassFixture<LiveStack>
{
    [LiveFact]
    public Task BuyersRaceAndFailedDispatchRollsBackOnOwnedPostgres()=>MerchandisingTests.VerifyReservationRace(stack);
}
