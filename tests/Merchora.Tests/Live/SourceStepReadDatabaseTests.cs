using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;
using static Merchora.Tests.OfflineReviewEligibilityTests;

namespace Merchora.Tests.Live;

public sealed partial class ReviewPersistenceDatabaseTests
{
    private SourceCandidateStepReader StoredSteps(Func<CancellationToken, Task>? barrier = null,
        ReviewV2PrivateCodec? key = null, Guid? scope = null)
    {
        var p = ReviewV2Profile.For(ReviewV2Purpose.SecurityManagement);
        return new(sources[ReviewStorageRole.StepReader], scope ?? G(1), new(Issuer, PublicIssuer, p.Audience, p.Client),
            clock, sourceCodec, challengeKey, key ?? proofCipher, barrier);
    }

    private async Task StoredStepSuccess(ReviewerLifecycleAction action, int history)
    {
        var (q, facts, _) = await CallbackSetup(action, true, true, true);
        Assert.Null(await RootWriter().ConsumeAsync(q, facts));
        Assert.Null(await StepWriter().DeriveAsync(q, facts.Binding));
        var before = await ChallengeSnapshot();
        Assert.True(await StoredSteps().EligibleAsync(q, facts.Binding));
        Assert.True(await StoredSteps().EligibleAsync(q, facts.Binding));
        Assert.False(await CallbackReader().EligibleAsync(q, facts));
        Assert.Equal(before, await ChallengeSnapshot());
        await ConsentEffects(1, 1, history: history, extraRoots: 1, extraSteps: 1);
    }

    [ReviewPersistenceDatabaseFact] public Task SpeValidate() => StoredStepSuccess(ReviewerLifecycleAction.ValidateMfa, 1);
    [ReviewPersistenceDatabaseFact] public Task SpeReview() => StoredStepSuccess(ReviewerLifecycleAction.Review, 2);
    [ReviewPersistenceDatabaseFact] public Task SpeActivate() => StoredStepSuccess(ReviewerLifecycleAction.Activate, 3);

    [ReviewPersistenceDatabaseFact]
    public async Task SpeMissingAndSubstituted()
    {
        var (q, facts, _) = await CallbackSetup(roots: true, steps: true, stepReads: true);
        var b = facts.Binding;
        Assert.False(await StoredSteps().EligibleAsync(q, b));
        Assert.Null(await RootWriter().ConsumeAsync(q, facts));
        Assert.False(await StoredSteps().EligibleAsync(q, b));
        Assert.Null(await StepWriter().DeriveAsync(q, b));
        var before = await ChallengeSnapshot();
        foreach (var invalid in new[] { ChangeChallenge(q, "operationId", G(9901).ToString()),
            ChangeChallenge(q, "generation", "2"), ChangeChallenge(q, "expectedRevision", "0"),
            ChangeChallenge(q, "authorityBindingDigest", H("foreign")), ChangeChallenge(q, "action", "Activate"),
            ChangeChallenge(q, "mfaAttestationRef", PostgresReviewStore.BrokerHandle()),
            q with { OperatorHandle = H("foreign") }, q with { CandidateHandle = H("foreign") } })
            Assert.False(await StoredSteps().EligibleAsync(invalid, b));
        Assert.False(await StoredSteps(scope: G(2)).EligibleAsync(q, b));
        Assert.False(await StoredSteps(key: challengeKey).EligibleAsync(q, b));
        Assert.Equal(before, await ChallengeSnapshot());
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SpeSelectOnly()
    {
        var (q, facts, _) = await CallbackSetup(roots: true, steps: true, stepReads: true);
        Assert.Null(await RootWriter().ConsumeAsync(q, facts));
        Assert.Null(await StepWriter().DeriveAsync(q, facts.Binding));
        await using var connection = new NpgsqlConnection(sources[ReviewStorageRole.StepReader]);
        await connection.OpenAsync();
        foreach (var sql in new[] { "SELECT * FROM \"ReviewV2SessionSecrets\"", "SELECT \"Payload\" FROM \"ReviewV2Consumptions\"",
            "DELETE FROM \"ReviewV2ProofSteps\"", "UPDATE \"ReviewV2ProofSteps\" SET \"Withdrawn\"=true",
            "INSERT INTO \"ReviewV2ProofSteps\" DEFAULT VALUES", "INSERT INTO \"ReviewV2Consumptions\" DEFAULT VALUES" })
        {
            await using var cmd = new NpgsqlCommand(sql, connection);
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await Assert.ThrowsAsync<PostgresException>(() => cmd.ExecuteNonQueryAsync())).SqlState);
        }
        Assert.True(await StoredSteps().EligibleAsync(q, facts.Binding));
        await Sql($"GRANT SELECT ON \"ReviewV2Consumptions\" TO \"review_stepreader_{id}\"");
        Assert.False(await StoredSteps().EligibleAsync(q, facts.Binding));
        await ConsentEffects(1, 1, extraRoots: 1, extraSteps: 1);
    }

    private async Task StoredStepRace(string change, ReviewerLifecycleAction action = ReviewerLifecycleAction.ValidateMfa,
        int participant = 0)
    {
        var (q, facts, plans) = await CallbackSetup(action, true, true, true);
        Assert.Null(await RootWriter().ConsumeAsync(q, facts));
        var end = CbiNow().AddSeconds(1);
        if (change == "expire")
            await SeedShortStep(q, end, false);
        else
            Assert.Null(await StepWriter().DeriveAsync(q, facts.Binding));
        var calls = 0;
        var reader = StoredSteps(async ct =>
        {
            calls++;
            switch (change)
            {
                case "withdraw": await ManagedWithdraw(plans[participant]); break;
                case "operator": Assert.Null(await Sessions().RevokeAsync(q.Operator, q.OperatorHandle, ct)); break;
                case "candidate": Assert.Null(await CandidateSessions().RevokeAsync(q.Candidate, q.CandidateHandle, ct)); break;
                case "cancel": Assert.Null(await CancelReservation(q, facts.Binding)); break;
                case "expire": clock.Set(end); break;
                case "root": await Sql("UPDATE \"ReviewV2ProofRoots\" SET \"Withdrawn\"=true"); break;
                case "step": await Sql("UPDATE \"ReviewV2ProofSteps\" SET \"Withdrawn\"=true WHERE \"Kind\"=1"); break;
                case "consume":
                    await Sql("""
                        INSERT INTO "ReviewV2Consumptions" ("ReferenceDigest","OperationId","Payload")
                        SELECT s."ReferenceDigest", c."OperationId", c."Payload"
                        FROM "ReviewV2ProofSteps" s CROSS JOIN "ReviewV2Consumptions" c WHERE s."Kind"=1
                        """);
                    break;
                default: throw new InvalidOperationException();
            }
        });
        Assert.False(await reader.EligibleAsync(q, facts.Binding));
        Assert.Equal(1, calls);
        Assert.False(await StoredSteps().EligibleAsync(q, facts.Binding));
        if (change == "consume") await LbiCounts(1, 2);
        else await ConsentEffects(1, 1, change == "withdraw" ? 1 : 0,
            action == ReviewerLifecycleAction.Activate ? 3 : action == ReviewerLifecycleAction.Review ? 2 : 1, 1, 1);
    }

    [ReviewPersistenceDatabaseFact] public Task SpeOperatorWithdrawal() => StoredStepRace("withdraw");
    [ReviewPersistenceDatabaseFact] public Task SpeCandidateWithdrawal() => StoredStepRace("withdraw", participant: 1);
    [ReviewPersistenceDatabaseFact] public Task SpeProposerWithdrawal() => StoredStepRace("withdraw", ReviewerLifecycleAction.Review);
    [ReviewPersistenceDatabaseFact] public Task SpeReviewerWithdrawal() => StoredStepRace("withdraw", ReviewerLifecycleAction.Activate, 2);
    [ReviewPersistenceDatabaseFact] public Task SpeOperatorRevocation() => StoredStepRace("operator");
    [ReviewPersistenceDatabaseFact] public Task SpeCandidateRevocation() => StoredStepRace("candidate");
    [ReviewPersistenceDatabaseFact] public Task SpeCancellation() => StoredStepRace("cancel");
    [ReviewPersistenceDatabaseFact] public Task SpeStepExpiry() => StoredStepRace("expire");
    [ReviewPersistenceDatabaseFact] public Task SpeRootWithdrawal() => StoredStepRace("root");
    [ReviewPersistenceDatabaseFact] public Task SpeStepWithdrawal() => StoredStepRace("step");
    // Step history is immutable. Seed the exceptional shape at insertion with the fixture owner.
    private async Task SeedShortStep(CandidateChallengeRequest q, DateTimeOffset end, bool corrupt)
    {
        await using var db = Owner();
        var saved = await db.Set<ReviewV2ProofRootRow>().SingleAsync();
        var root = proofCipher.Open<ReviewV2MfaRoot>(PostgresReviewStore.CandidateRootBinding(G(1), saved), saved.Ciphertext);
        var reservation = await db.Set<ReviewV2ChallengeRow>().SingleAsync(x => x.ChallengeHash == saved.ChallengeHash);
        var session = ReviewSnapshotCodec.Read<ReviewV2SessionPin>((await db.Set<ReviewV2SessionRow>()
            .SingleAsync(x => x.SessionHash == reservation.OperatorSessionHash)).PinPayload);
        var source = ReviewSnapshotCodec.Read<ReviewV2SourcePin>((await db.Set<ReviewV2LifecycleSourceRow>()
            .SingleAsync(x => x.EnrollmentId == saved.EnrollmentId)).PinPayload);
        var c = q.Command;
        Assert.True(ReviewV2Canonical.TryCommand(c, q.Operator.Actor, out var canonical));
        var binding = new ReviewV2ProofBinding(q.Operator.Actor, q.Operator.SessionDigest, q.Candidate.Actor,
            candidate.HumanReference, G(1), candidate.Id, c.Generation, c.ExpectedRevision, c.AuthorityBindingDigest,
            c.OperationId, c.Action, canonical!);
        Assert.True(ReviewV2LifecycleFacts.TryDeriveMfa(root, source, session, binding, c.MfaAttestation!.Value,
            CbiNow(), end, out var step));
        var row = new ReviewV2ProofStepRow
        {
            ReferenceDigest = step!.ReferenceDigest, RootId = saved.Id, Kind = 1, SourceDigest = saved.SourceDigest,
            OperatorSessionHash = reservation.OperatorSessionHash, EnrollmentId = saved.EnrollmentId,
            Generation = saved.Generation, ValidUntil = end
        };
        row.Ciphertext = proofCipher.Seal(PostgresReviewStore.CandidateStepBinding(corrupt ? G(2) : G(1), row), step);
        db.Add(row);
        await db.SaveChangesAsync();
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SpeForeignStepEnvelope()
    {
        var (q, facts, _) = await CallbackSetup(roots: true, steps: true, stepReads: true);
        Assert.Null(await RootWriter().ConsumeAsync(q, facts));
        await SeedShortStep(q, CbiNow().AddSeconds(20), true);
        Assert.False(await StoredSteps().EligibleAsync(q, facts.Binding));
        await ConsentEffects(1, 1, extraRoots: 1, extraSteps: 1);
    }
    [ReviewPersistenceDatabaseFact] public Task SpeConsumed() => StoredStepRace("consume");
}
