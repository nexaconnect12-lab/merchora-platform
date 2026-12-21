using System.Text;
using System.Text.Json;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Application.Sources;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;
using static Merchora.Tests.OfflineReviewEligibilityTests;

namespace Merchora.Tests.Live;

public sealed partial class ReviewPersistenceDatabaseTests
{
    private const ReviewStorageRole ChallengeRole = ReviewStorageRole.ChallengeReader;
    private readonly ReviewV2PrivateCodec challengeKey = new(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32), "session");

    private SourceBoundCandidateChallenges Challenges(Func<CancellationToken, Task>? barrier = null,
        ReviewV2PrivateCodec? key = null, Guid? scope = null)
    {
        var p = ReviewV2Profile.For(ReviewV2Purpose.SecurityManagement);
        return new(sources[ChallengeRole], scope ?? G(1), new(Issuer, PublicIssuer, p.Audience, p.Client),
            clock, sourceCodec, key ?? challengeKey, barrier);
    }

    private async Task<(CandidateChallengeRequest Request, SourceAdmissionProposal Sponsor, SourceAdmissionProposal Target,
        SourceAdmissionProposal Reviewer)> ChallengeSetup(ReviewerLifecycleAction action = ReviewerLifecycleAction.ValidateMfa, bool reservations = false, bool consent = false, bool callback = false, bool roots = false, bool steps = false, bool stepReads = false, bool consume = false)
    {
        var plans = await SeedLifecycleHistory(reviewed: action == ReviewerLifecycleAction.Activate);
        if (action == ReviewerLifecycleAction.Review)
            Assert.True((await LbiSend(await LbiRequest(ReviewerLifecycleAction.ValidateMfa))).Succeeded);
        var command = await LbiRequest(action, addProof: false);
        ReviewStorageRole[] retained = [ChallengeRole, IssueRole, SessionRole, CandidateIssue, CandidateLocal];
        if (consume) retained = [..retained, ReviewStorageRole.StepConsumer];
        if (stepReads) retained = [..retained, ReviewStorageRole.StepReader];
        if (steps) retained = [..retained, ReviewStorageRole.CandidateStep];
        if (roots) retained = [..retained, ReviewStorageRole.CandidateRoot];
        if (callback) retained = [..retained, ReviewStorageRole.ClaimedReader];
        if (consent) retained = [..retained, ReviewStorageRole.ChallengeConsent, ReviewStorageRole.ChallengeClaim];
        await StageSecurityReader(reservations ? [..retained, ReviewStorageRole.ChallengeReserve, ReviewStorageRole.ChallengeCancel] : retained);
        var caller = SecurityCaller(action == ReviewerLifecycleAction.Review ? peer : proposer);
        var op = Assert.IsType<string>((await IssuerStore().IssueAsync(caller)).Handle);
        var user = CbiAuthentication();
        var local = Assert.IsType<string>((await CandidateSessions().IssueAsync(user)).Handle);
        return (new(command, caller, op, user, local), plans.Sponsor, plans.Target, plans.Reviewer);
    }

    private static CandidateChallengeRequest ChangeChallenge(CandidateChallengeRequest request, string field, string value)
    {
        var body = SapiBody(request.Command);
        body[field] = value;
        Assert.Null(ReviewV2Wire.ParseRequest(request.Command.Route, "application/json", Encoding.UTF8.GetBytes(body.ToJsonString()), out var parsed));
        return request with { Command = Assert.IsType<ReviewV2LifecycleCommand>(parsed) };
    }

    private async Task<string> ChallengeSnapshot()
    {
        await using var db = Owner();
        Assert.False((await Cutover().InspectAsync(G(1))).ManagedEnabled);
        return H(JsonSerializer.Serialize(new
        {
            sessions = await db.Set<ReviewV2SessionRow>().OrderBy(x => x.SessionHash).ToArrayAsync(),
            secrets = await db.Set<ReviewV2SessionSecretRow>().OrderBy(x => x.SessionHash).ToArrayAsync(),
            challenges = await db.Set<ReviewV2ChallengeRow>().OrderBy(x => x.ChallengeHash).ToArrayAsync(),
            roots = await db.Set<ReviewV2ProofRootRow>().OrderBy(x => x.Id).ToArrayAsync(),
            steps = await db.Set<ReviewV2ProofStepRow>().OrderBy(x => x.ReferenceDigest).ToArrayAsync(),
            enrollment = await db.Set<ReviewEnrollmentRow>().SingleAsync(x => x.Id == candidate.Id)
        }));
    }

    private async Task ChallengeRoundTrip(ReviewerLifecycleAction action, int history)
    {
        var (q, _, _, _) = await ChallengeSetup(action);
        var before = await ChallengeSnapshot();
        var binding = Assert.IsType<CandidateChallengeBinding>(await Challenges().BindAsync(q));
        Assert.Equal("{}", JsonSerializer.Serialize(q));
        Assert.Equal("{}", JsonSerializer.Serialize(binding));
        Assert.Equal(nameof(CandidateChallengeBinding), binding.ToString());
        Assert.True(await Challenges().EligibleAsync(q, binding));
        Assert.True(await Challenges().EligibleAsync(q, binding));
        Assert.Equal(before, await ChallengeSnapshot());
        await LbiCounts(history, history);
        await SourceCounts(3, 0);
    }

    [ReviewPersistenceDatabaseFact] public Task SchValidateMfaReadOnly() => ChallengeRoundTrip(ReviewerLifecycleAction.ValidateMfa, 1);
    [ReviewPersistenceDatabaseFact] public Task SchReviewReadOnly() => ChallengeRoundTrip(ReviewerLifecycleAction.Review, 2);
    [ReviewPersistenceDatabaseFact] public Task SchActivateReadOnly() => ChallengeRoundTrip(ReviewerLifecycleAction.Activate, 3);

    [ReviewPersistenceDatabaseFact]
    public async Task SchOperationReferenceAndCurrentContextAreExact()
    {
        var (q, _, _, _) = await ChallengeSetup();
        var binding = Assert.IsType<CandidateChallengeBinding>(await Challenges().BindAsync(q));
        var other = ChangeChallenge(q, "operationId", G(9922).ToString());
        Assert.NotNull(await Challenges().BindAsync(other));
        Assert.False(await Challenges().EligibleAsync(other, binding));
        var reference = ChangeChallenge(q, "mfaAttestationRef", PostgresReviewStore.BrokerHandle());
        Assert.False(await Challenges().EligibleAsync(reference, binding));
        foreach (var invalid in new[] { ChangeChallenge(q, "operationId", G(9901).ToString()),
            ChangeChallenge(q, "generation", "2"), ChangeChallenge(q, "expectedRevision", "0"),
            ChangeChallenge(q, "authorityBindingDigest", H("foreign")), ChangeChallenge(q, "action", "Activate") })
        {
            Assert.Null(await Challenges().BindAsync(invalid));
            Assert.False(await Challenges().EligibleAsync(invalid, binding));
        }
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SchSiblingSessionsCannotAdoptBinding()
    {
        var (q, _, _, _) = await ChallengeSetup();
        var binding = Assert.IsType<CandidateChallengeBinding>(await Challenges().BindAsync(q));
        var op = Assert.IsType<string>((await IssuerStore().IssueAsync(q.Operator)).Handle);
        var user = await ScsIssue();
        foreach (var alternate in new[] { q with { OperatorHandle = op }, q with { CandidateHandle = user } })
        {
            Assert.NotNull(await Challenges().BindAsync(alternate));
            Assert.False(await Challenges().EligibleAsync(alternate, binding));
        }
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SchPurposeProviderActorAndMfaIsolation()
    {
        var (q, _, _, _) = await ChallengeSetup();
        foreach (var invalid in new[] { q with { Operator = V2Caller() }, q with { OperatorHandle = q.CandidateHandle },
            q with { CandidateHandle = q.OperatorHandle }, q with { CandidateHandle = Local(candidate.Actor, ReviewV2Purpose.CandidateAttestation) },
            q with { Candidate = q.Candidate with { ProviderSessionDigest = H("foreign") } },
            q with { Candidate = q.Candidate with { Actor = proposer.Actor } },
            q with { Candidate = q.Candidate with { Assurance = "weak" } },
            q with { Candidate = q.Candidate with { Client = q.Operator.Client } },
            q with { Operator = q.Operator with { SessionDigest = H("foreign") } } })
            Assert.Null(await Challenges().BindAsync(invalid));
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SchProposerCannotIndependentlyReview()
    {
        var (q, _, _, _) = await ChallengeSetup(ReviewerLifecycleAction.Review);
        var actor = SecurityCaller();
        var local = Assert.IsType<string>((await IssuerStore().IssueAsync(actor)).Handle);
        Assert.Null(await Challenges().BindAsync(q with { Operator = actor, OperatorHandle = local }));
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SchWrongKeyScopeAndExactExpiry()
    {
        var (q, _, _, _) = await ChallengeSetup();
        var binding = Assert.IsType<CandidateChallengeBinding>(await Challenges().BindAsync(q));
        Assert.False(await Challenges(key: proofCipher).EligibleAsync(q, binding));
        Assert.False(await Challenges(scope: G(9)).EligibleAsync(q, binding));
        clock.Set(clock.GetUtcNow().AddSeconds(120));
        Assert.False(await Challenges().EligibleAsync(q, binding));
        Assert.NotNull(await Challenges().BindAsync(q));
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SchExpiryBetweenSnapshotsSuppressesEligibility()
    {
        var (q, _, _, _) = await ChallengeSetup();
        var binding = Assert.IsType<CandidateChallengeBinding>(await Challenges().BindAsync(q));
        var deadline = clock.GetUtcNow().AddSeconds(120);
        var reader = Challenges(_ => { clock.Set(deadline); return Task.CompletedTask; });
        Assert.False(await reader.EligibleAsync(q, binding));
        Assert.Equal(deadline, clock.GetUtcNow());
        Assert.NotNull(await Challenges().BindAsync(q));
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SchRecoveryFenceBetweenSnapshots()
    {
        var (q, _, _, _) = await ChallengeSetup();
        var binding = Assert.IsType<CandidateChallengeBinding>(await Challenges().BindAsync(q));
        var reader = Challenges(_ => Sql("UPDATE \"ReviewV2SubjectFences\" SET \"RecoveryBlocked\"=true, \"Epoch\"=\"Epoch\"+1"));
        Assert.False(await reader.EligibleAsync(q, binding));
        Assert.Null(await Challenges().BindAsync(q));
        await LbiCounts(1, 1);
    }

    private async Task ChallengeWithdrawal(int index, ReviewerLifecycleAction action)
    {
        var (q, sponsor, target, reviewer) = await ChallengeSetup(action);
        var binding = Assert.IsType<CandidateChallengeBinding>(await Challenges().BindAsync(q));
        var before = await ChallengeSnapshot();
        var calls = 0;
        var reader = Challenges(async _ => { calls++; await ManagedWithdraw(new[] { sponsor, target, reviewer }[index]); });
        Assert.False(await reader.EligibleAsync(q, binding));
        Assert.Equal(1, calls);
        Assert.Null(await Challenges().BindAsync(q));
        Assert.Equal(before, await ChallengeSnapshot());
        await SourceCounts(3, 1);
    }

    [ReviewPersistenceDatabaseFact] public Task SchOperatorWithdrawal() => ChallengeWithdrawal(0, ReviewerLifecycleAction.ValidateMfa);
    [ReviewPersistenceDatabaseFact] public Task SchCandidateWithdrawal() => ChallengeWithdrawal(1, ReviewerLifecycleAction.ValidateMfa);
    [ReviewPersistenceDatabaseFact] public Task SchProposerWithdrawal() => ChallengeWithdrawal(0, ReviewerLifecycleAction.Review);
    [ReviewPersistenceDatabaseFact] public Task SchReviewerWithdrawal() => ChallengeWithdrawal(2, ReviewerLifecycleAction.Activate);

    private async Task ChallengeRevoke(bool op)
    {
        var (q, _, _, _) = await ChallengeSetup();
        var binding = Assert.IsType<CandidateChallengeBinding>(await Challenges().BindAsync(q));
        var calls = 0;
        var reader = Challenges(async ct =>
        {
            calls++;
            Assert.Null(op ? await Sessions().RevokeAsync(q.Operator, q.OperatorHandle, ct) :
                await CandidateSessions().RevokeAsync(q.Candidate, q.CandidateHandle, ct));
        });
        Assert.False(await reader.EligibleAsync(q, binding));
        Assert.Equal(1, calls);
        Assert.Null(await Challenges().BindAsync(q));
    }

    [ReviewPersistenceDatabaseFact] public Task SchOperatorRevocation() => ChallengeRevoke(true);
    [ReviewPersistenceDatabaseFact] public Task SchCandidateRevocation() => ChallengeRevoke(false);

    [ReviewPersistenceDatabaseFact]
    public async Task SchWithdrawalDuringBindingSuppressesResult()
    {
        var (q, _, target, _) = await ChallengeSetup();
        var reader = Challenges(_ => ManagedWithdraw(target));
        Assert.Null(await reader.BindAsync(q));
        await SourceCounts(3, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SchSelectOnlyAndOtherPathsFenced()
    {
        var (q, _, _, _) = await ChallengeSetup();
        foreach (var connection in sources.Where(x => x.Key is not (ChallengeRole or IssueRole or SessionRole or CandidateIssue or CandidateLocal))
            .Select(x => x.Value).Concat(privateSources.Values))
        {
            await using var old = new NpgsqlConnection(connection);
            await Assert.ThrowsAnyAsync<NpgsqlException>(() => old.OpenAsync());
        }
        await using var reader = new NpgsqlConnection(sources[ChallengeRole]);
        await reader.OpenAsync();
        foreach (var sql in new[] { "SELECT * FROM \"ReviewV2SessionSecrets\"", "SELECT * FROM \"ReviewV2ProofRoots\"",
            "INSERT INTO \"ReviewV2Challenges\" DEFAULT VALUES", "SELECT * FROM \"ReviewV2SecurityWebRecords\"",
            "UPDATE \"ReviewV2Sessions\" SET \"Revoked\"=true", "DELETE FROM \"ReviewOperations\"" })
        {
            await using var cmd = new NpgsqlCommand(sql, reader);
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await Assert.ThrowsAsync<PostgresException>(() => cmd.ExecuteNonQueryAsync())).SqlState);
        }
        await Sql($"GRANT SELECT ON \"ReviewV2SessionSecrets\" TO \"review_challengereader_{id}\"");
        Assert.Null(await Challenges().BindAsync(q));
    }
}
