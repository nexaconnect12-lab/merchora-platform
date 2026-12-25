using System.Text.Json;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Application.Sources;
using Merchora.Infrastructure;
using Xunit;
using static Merchora.Tests.OfflineReviewEligibilityTests;

namespace Merchora.Tests.Live;

public sealed partial class ReviewPersistenceDatabaseTests
{
    private SourceClaimedCallbacks CallbackReader(Func<CancellationToken, Task>? barrier = null, Guid? scope = null)
    {
        var p = ReviewV2Profile.For(ReviewV2Purpose.SecurityManagement);
        return new(sources[ReviewStorageRole.ClaimedReader], scope ?? G(1), new(Issuer, PublicIssuer, p.Audience, p.Client),
            clock, sourceCodec, challengeKey, barrier);
    }

    private async Task<(CandidateChallengeRequest Request, GeneratedCandidateCallback Callback,
        SourceAdmissionProposal[] Plans)> CallbackSetup(ReviewerLifecycleAction action = ReviewerLifecycleAction.ValidateMfa, bool roots = false, bool steps = false, bool stepReads = false, bool consume = false)
    {
        var (q, sponsor, target, reviewer) = await ChallengeSetup(action, true, true, true, roots, steps, stepReads, consume);
        var b = Assert.IsType<CandidateChallengeBinding>(await Challenges().BindAsync(q));
        Assert.Null(await Reservations().ReserveAsync(q, b));
        Assert.Null(await Consent(q, b));
        Assert.Null(await Claim(q, b));
        clock.Set(clock.GetUtcNow().AddSeconds(2));
        return (q, new(b, CbiAuthentication()), [sponsor, target, reviewer]);
    }

    private async Task CallbackSuccess(ReviewerLifecycleAction action, int history)
    {
        var (q, facts, _) = await CallbackSetup(action);
        var before = await ChallengeSnapshot();
        Assert.Equal("{}", JsonSerializer.Serialize(facts));
        Assert.True(await CallbackReader().EligibleAsync(q, facts));
        Assert.True(await CallbackReader().EligibleAsync(q, facts));
        Assert.False(await Challenges().EligibleAsync(q, facts.Binding));
        Assert.Equal(before, await ChallengeSnapshot());
        await ConsentEffects(1, 1, history: history);
    }

    [ReviewPersistenceDatabaseFact] public Task SccValidate() => CallbackSuccess(ReviewerLifecycleAction.ValidateMfa, 1);
    [ReviewPersistenceDatabaseFact] public Task SccReview() => CallbackSuccess(ReviewerLifecycleAction.Review, 2);
    [ReviewPersistenceDatabaseFact] public Task SccActivate() => CallbackSuccess(ReviewerLifecycleAction.Activate, 3);

    [ReviewPersistenceDatabaseFact]
    public async Task SccRequiresClaimAndSubsequentAuthentication()
    {
        var (q, _, _, _) = await ChallengeSetup(reservations: true, consent: true, callback: true);
        var b = Assert.IsType<CandidateChallengeBinding>(await Challenges().BindAsync(q));
        clock.Set(clock.GetUtcNow().AddSeconds(1));
        var facts = new GeneratedCandidateCallback(b, CbiAuthentication());
        Assert.False(await CallbackReader().EligibleAsync(q, facts));
        Assert.Null(await Reservations().ReserveAsync(q, b));
        Assert.False(await CallbackReader().EligibleAsync(q, facts));
        Assert.Null(await Consent(q, b));
        Assert.False(await CallbackReader().EligibleAsync(q, facts));
        Assert.Null(await Claim(q, b));
        Assert.False(await CallbackReader().EligibleAsync(q, facts));
        clock.Set(clock.GetUtcNow().AddSeconds(1));
        Assert.True(await CallbackReader().EligibleAsync(q, new(b, CbiAuthentication())));
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SccRejectsSubstitutionAndInvalidMfa()
    {
        var (q, facts, _) = await CallbackSetup();
        var a = facts.Authentication;
        ReviewV2CandidateAuthentication[] invalid = [q.Candidate, a with { Actor = q.Operator.Actor },
            a with { ProviderSessionDigest = H("other") }, a with { Client = "other" }, a with { Audience = "other" },
            a with { Assurance = "password" }, a with { IssuedAt = a.IssuedAt.AddSeconds(1) },
            a with { ExpiresAt = a.IssuedAt }, a with { ExpiresAt = a.IssuedAt.AddHours(1) }];
        foreach (var fact in invalid)
            Assert.False(await CallbackReader().EligibleAsync(q, facts with { Authentication = fact }));
        Assert.False(await CallbackReader(scope: G(2)).EligibleAsync(q, facts));
        Assert.False(await CallbackReader().EligibleAsync(q with { CandidateHandle = H("other") }, facts));
        Assert.False(await CallbackReader().EligibleAsync(q with { OperatorHandle = H("other") }, facts));
        var sibling = ChangeChallenge(q, "operationId", G(9977).ToString());
        var b = Assert.IsType<CandidateChallengeBinding>(await Challenges().BindAsync(sibling));
        Assert.Null(await Reservations().ReserveAsync(sibling, b));
        Assert.Null(await Consent(sibling, b));
        Assert.Null(await Claim(sibling, b));
        clock.Set(clock.GetUtcNow().AddSeconds(1));
        Assert.False(await CallbackReader().EligibleAsync(sibling, facts with { Authentication = CbiAuthentication() }));
        await ConsentEffects(2, 2);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SccExcessPrivilegesDeny()
    {
        var (q, facts, _) = await CallbackSetup();
        Assert.True(await CallbackReader().EligibleAsync(q, facts));
        await Sql($"GRANT SELECT ON \"ReviewV2SessionSecrets\" TO \"review_claimedreader_{id}\"");
        Assert.False(await CallbackReader().EligibleAsync(q, facts));
    }

    private async Task CallbackRace(string change, ReviewerLifecycleAction action = ReviewerLifecycleAction.ValidateMfa, int index = 0)
    {
        var (q, facts, plans) = await CallbackSetup(action);
        var calls = 0;
        if (change == "expire") facts = facts with { Authentication = facts.Authentication with { ExpiresAt = CbiNow().AddSeconds(1) } };
        var reader = CallbackReader(async ct =>
        {
            calls++;
            switch (change)
            {
                case "withdraw": await ManagedWithdraw(plans[index]); break;
                case "candidate": Assert.Null(await CandidateSessions().RevokeAsync(q.Candidate, q.CandidateHandle, ct)); break;
                case "operator": Assert.Null(await Sessions().RevokeAsync(q.Operator, q.OperatorHandle, ct)); break;
                case "cancel": Assert.Null(await CancelReservation(q, facts.Binding)); break;
                case "expire": clock.Set(facts.Authentication.ExpiresAt); break;
            }
        });
        Assert.False(await reader.EligibleAsync(q, facts));
        Assert.Equal(1, calls);
        Assert.False(await CallbackReader().EligibleAsync(q, facts));
        await ConsentEffects(1, 1, change == "withdraw" ? 1 : 0,
            action == ReviewerLifecycleAction.Activate ? 3 : action == ReviewerLifecycleAction.Review ? 2 : 1);
    }

    [ReviewPersistenceDatabaseFact] public Task SccOperatorWithdrawal() => CallbackRace("withdraw");
    [ReviewPersistenceDatabaseFact] public Task SccCandidateWithdrawal() => CallbackRace("withdraw", index: 1);
    [ReviewPersistenceDatabaseFact] public Task SccProposerWithdrawal() => CallbackRace("withdraw", ReviewerLifecycleAction.Review);
    [ReviewPersistenceDatabaseFact] public Task SccReviewerWithdrawal() => CallbackRace("withdraw", ReviewerLifecycleAction.Activate, 2);
    [ReviewPersistenceDatabaseFact] public Task SccOperatorRevocation() => CallbackRace("operator");
    [ReviewPersistenceDatabaseFact] public Task SccCandidateRevocation() => CallbackRace("candidate");
    [ReviewPersistenceDatabaseFact] public Task SccCancellation() => CallbackRace("cancel");
    [ReviewPersistenceDatabaseFact] public Task SccCallbackExpiry() => CallbackRace("expire");
}
