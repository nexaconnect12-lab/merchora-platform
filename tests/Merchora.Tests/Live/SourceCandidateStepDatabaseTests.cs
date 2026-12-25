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
    private const ReviewStorageRole StepRole = ReviewStorageRole.CandidateStep;

    private SourceCandidateSteps StepWriter(ReviewV2PrivateCodec? key = null)
    {
        var p = ReviewV2Profile.For(ReviewV2Purpose.SecurityManagement);
        return new(sources[StepRole], G(1), new(Issuer, PublicIssuer, p.Audience, p.Client),
            clock, sourceCodec, challengeKey, key ?? proofCipher);
    }

    [ReviewPersistenceDatabaseFact] public Task SptOperatorWithdrawalFirst() => ProofOrder(true, true, 0);
    [ReviewPersistenceDatabaseFact] public Task SptStepBeforeOperatorWithdrawal() => ProofOrder(true, false, 0);
    [ReviewPersistenceDatabaseFact] public Task SptCandidateWithdrawalFirst() => ProofOrder(true, true, 1);
    [ReviewPersistenceDatabaseFact] public Task SptStepBeforeCandidateWithdrawal() => ProofOrder(true, false, 1);
    [ReviewPersistenceDatabaseFact] public Task SptProposerWithdrawalFirst() => ProofOrder(true, true, 0, ReviewerLifecycleAction.Review);
    [ReviewPersistenceDatabaseFact] public Task SptStepBeforeProposerWithdrawal() => ProofOrder(true, false, 0, ReviewerLifecycleAction.Review);
    [ReviewPersistenceDatabaseFact] public Task SptReviewerWithdrawalFirst() => ProofOrder(true, true, 2, ReviewerLifecycleAction.Activate);
    [ReviewPersistenceDatabaseFact] public Task SptStepBeforeReviewerWithdrawal() => ProofOrder(true, false, 2, ReviewerLifecycleAction.Activate);

    private async Task StepRollback(bool deferred)
    {
        var (q, facts, _) = await CallbackSetup(roots: true, steps: true);
        Assert.Null(await RootWriter().ConsumeAsync(q, facts));
        var before = await ChallengeSnapshot();
        var trigger = deferred ? "CONSTRAINT TRIGGER fail_step AFTER INSERT ON \"ReviewV2ProofSteps\" DEFERRABLE INITIALLY DEFERRED"
            : "TRIGGER fail_step AFTER INSERT ON \"ReviewV2ProofSteps\"";
        await Sql($"CREATE FUNCTION fail_step() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'fixture'; END $$; REVOKE ALL ON FUNCTION fail_step() FROM PUBLIC; CREATE {trigger} FOR EACH ROW EXECUTE FUNCTION fail_step()");
        Assert.Equal(ReviewPersistenceError.Unavailable, await StepWriter().DeriveAsync(q, facts.Binding));
        Assert.Equal(before, await ChallengeSnapshot());
        await ConsentEffects(1, 1, extraRoots: 1);
        Assert.False(await CallbackReader().EligibleAsync(q, facts));
        await Sql("DROP TRIGGER fail_step ON \"ReviewV2ProofSteps\"; DROP FUNCTION fail_step()");
        Assert.Null(await StepWriter().DeriveAsync(q, facts.Binding));
        await ConsentEffects(1, 1, extraRoots: 1, extraSteps: 1);
    }

    [ReviewPersistenceDatabaseFact] public Task SptInsertRollback() => StepRollback(false);
    [ReviewPersistenceDatabaseFact] public Task SptCommitRollback() => StepRollback(true);

    private async Task<(CandidateChallengeRequest Request, CandidateChallengeBinding Binding)> StepSetup()
    {
        var (q, facts, _) = await CallbackSetup(roots: true, steps: true);
        Assert.Null(await RootWriter().ConsumeAsync(q, facts));
        return (q, facts.Binding);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SptConcurrentExactBinding()
    {
        var (q, b) = await StepSetup();
        var results = await Task.WhenAll(StepWriter().DeriveAsync(q, b), StepWriter().DeriveAsync(q, b));
        Assert.Single(results, x => x is null);
        Assert.Single(results, x => x == ReviewPersistenceError.Conflict);
        await using var db = Owner();
        var row = await db.Set<ReviewV2ProofStepRow>().SingleAsync(x => x.Kind == 1);
        var step = proofCipher.Open<ReviewV2MfaStep>(PostgresReviewStore.CandidateStepBinding(G(1), row), row.Ciphertext);
        var saved = await db.Set<ReviewV2ProofRootRow>().SingleAsync();
        var root = proofCipher.Open<ReviewV2MfaRoot>(PostgresReviewStore.CandidateRootBinding(G(1), saved), saved.Ciphertext);
        var session = ReviewSnapshotCodec.Read<ReviewV2SessionPin>((await db.Set<ReviewV2SessionRow>()
            .SingleAsync(x => x.SessionHash == row.OperatorSessionHash)).PinPayload);
        var source = ReviewSnapshotCodec.Read<ReviewV2SourcePin>((await db.Set<ReviewV2LifecycleSourceRow>()
            .SingleAsync(x => x.EnrollmentId == row.EnrollmentId)).PinPayload);
        var c = q.Command;
        Assert.True(ReviewV2Canonical.TryCommand(c, q.Operator.Actor, out var canonical));
        var binding = new ReviewV2ProofBinding(q.Operator.Actor, q.Operator.SessionDigest, q.Candidate.Actor,
            candidate.HumanReference, G(1), candidate.Id, c.Generation, c.ExpectedRevision, c.AuthorityBindingDigest,
            c.OperationId, c.Action, canonical!);
        Assert.True(ReviewV2LifecycleFacts.MfaStep(step, root, source, session,
            new(c.MfaAttestation!.Value, binding, CbiNow(), null), null));
        Assert.True(row.ReferenceDigest == step.ReferenceDigest && row.SourceDigest == step.SourceDigest &&
            row.RootId == saved.Id && row.ValidUntil == step.Fact.ValidUntil && !row.Withdrawn);
        Assert.ThrowsAny<System.Security.Cryptography.CryptographicException>(() =>
            proofCipher.Open<ReviewV2MfaStep>(PostgresReviewStore.StepEnvelopeBinding(row), row.Ciphertext));
        await ConsentEffects(1, 1, extraRoots: 1, extraSteps: 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SptRejectSubstitutionAndCancellation()
    {
        var (q, b) = await StepSetup();
        var before = await ChallengeSnapshot();
        foreach (var invalid in new[] { ChangeChallenge(q, "operationId", G(9901).ToString()),
            ChangeChallenge(q, "generation", "2"), ChangeChallenge(q, "expectedRevision", "0"),
            ChangeChallenge(q, "authorityBindingDigest", H("foreign")), ChangeChallenge(q, "action", "Activate"),
            ChangeChallenge(q, "mfaAttestationRef", PostgresReviewStore.BrokerHandle()),
            q with { OperatorHandle = H("foreign") }, q with { CandidateHandle = H("foreign") } })
            Assert.NotNull(await StepWriter().DeriveAsync(invalid, b));
        Assert.NotNull(await StepWriter(challengeKey).DeriveAsync(q, b));
        Assert.Equal(before, await ChallengeSnapshot());
        Assert.Null(await CancelReservation(q, b));
        Assert.Equal(ReviewPersistenceError.Denied, await StepWriter().DeriveAsync(q, b));
        await ConsentEffects(1, 1, extraRoots: 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SptMissingAndExpiredRoot()
    {
        var (q, facts, _) = await CallbackSetup(roots: true, steps: true);
        Assert.Equal(ReviewPersistenceError.Denied, await StepWriter().DeriveAsync(q, facts.Binding));
        var end = CbiNow().AddSeconds(1);
        Assert.Null(await RootWriter().ConsumeAsync(q, facts with { Authentication = facts.Authentication with { ExpiresAt = end } }));
        clock.Set(end);
        Assert.Equal(ReviewPersistenceError.Denied, await StepWriter().DeriveAsync(q, facts.Binding));
        await ConsentEffects(1, 1, extraRoots: 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task SptWithdrawnRoot()
    {
        var (q, b) = await StepSetup();
        await Sql("UPDATE \"ReviewV2ProofRoots\" SET \"Withdrawn\" = true");
        Assert.Equal(ReviewPersistenceError.Denied, await StepWriter().DeriveAsync(q, b));
        await ConsentEffects(1, 1, extraRoots: 1);
    }

    private async Task StepRevocation(bool op)
    {
        var (q, b) = await StepSetup();
        Assert.Null(op ? await Sessions().RevokeAsync(q.Operator, q.OperatorHandle, default) :
            await CandidateSessions().RevokeAsync(q.Candidate, q.CandidateHandle, default));
        Assert.Equal(ReviewPersistenceError.Denied, await StepWriter().DeriveAsync(q, b));
        await ConsentEffects(1, 1, extraRoots: 1);
    }

    [ReviewPersistenceDatabaseFact] public Task SptOperatorRevocation() => StepRevocation(true);
    [ReviewPersistenceDatabaseFact] public Task SptCandidateRevocation() => StepRevocation(false);

    [ReviewPersistenceDatabaseFact]
    public async Task SptRoleIsolation()
    {
        var (q, b) = await StepSetup();
        await using var connection = new NpgsqlConnection(sources[StepRole]);
        await connection.OpenAsync();
        foreach (var sql in new[] { "SELECT * FROM \"ReviewV2SessionSecrets\"", "DELETE FROM \"ReviewV2ProofSteps\"",
            "UPDATE \"ReviewV2ProofSteps\" SET \"Withdrawn\"=true", "INSERT INTO \"ReviewV2ProofRoots\" DEFAULT VALUES",
            "INSERT INTO \"ReviewV2Consumptions\" DEFAULT VALUES", "UPDATE \"ReviewV2ProofRoots\" SET \"Withdrawn\"=true",
            "UPDATE \"ReviewV2Challenges\" SET \"Attempts\"=1" })
        {
            await using var cmd = new NpgsqlCommand(sql, connection);
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await Assert.ThrowsAsync<PostgresException>(() => cmd.ExecuteNonQueryAsync())).SqlState);
        }
        await Sql($"GRANT SELECT ON \"ReviewV2SessionSecrets\" TO \"review_candidatestep_{id}\"");
        Assert.Equal(ReviewPersistenceError.Unavailable, await StepWriter().DeriveAsync(q, b));
        await ConsentEffects(1, 1, extraRoots: 1);
    }
}
