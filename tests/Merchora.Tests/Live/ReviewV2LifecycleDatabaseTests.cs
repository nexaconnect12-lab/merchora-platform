using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;
using static Merchora.Tests.OfflineReviewEligibilityTests;

namespace Merchora.Tests.Live;

public sealed partial class ReviewPersistenceDatabaseTests
{
    private readonly Dictionary<ReviewV2PrivateRole, string> privateSources = [];
    private ReviewV2PrivateCodec proofCipher = new(RandomNumberGenerator.GetBytes(32), "proof");
    private readonly ReviewV2PrivateCodec sessionCipher = new(RandomNumberGenerator.GetBytes(32), "session");
    private static string H(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    private static string Local(IdentityKey actor, ReviewV2Purpose purpose = ReviewV2Purpose.SecurityManagement) => H(actor.Subject + "/" + purpose);
    private static ReviewV2ReconciliationBudget OutboxBudget() => new(5, 5, TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(5));
    private PostgresReviewStore LifecycleStore() => new(sources[ReviewStorageRole.LifecycleV2], ReviewStorageRole.LifecycleV2, G(1),
        new(Issuer, PublicIssuer, ReviewV2Profile.For(ReviewV2Purpose.SecurityManagement).Audience, ReviewV2Profile.For(ReviewV2Purpose.SecurityManagement).Client), TimeSpan.FromMinutes(20), clock);
    private ReviewV2CallerFacts SecurityCaller(ReviewAuthority? a = null, string[]? roleCodes = null)
    {
        var profile = ReviewV2Profile.For(ReviewV2Purpose.SecurityManagement); var now = clock.GetUtcNow();
        Assert.True(ReviewV2RoleMapping.TryMap(ReviewV2Purpose.SecurityManagement, roleCodes ?? ["review.enrollment.manage", "review.enrollment.approve", "review.authority.deny"], out var roleSet));
        return new((a ?? proposer).Actor, ReviewV2Purpose.SecurityManagement, profile.Client, profile.Audience, ProviderDigest((a ?? proposer).Actor),
            VerificationDecisionPolicy.RequiredAssurance, now.AddMinutes(-1), now.AddMinutes(-1), now.AddMinutes(4), roleSet!);
    }
    private async Task Session(ReviewAuthority a, ReviewV2Purpose purpose)
    {
        var p = ReviewV2Profile.For(purpose); var now = clock.GetUtcNow(); var hash = Local(a.Actor, purpose);
        var pin = new ReviewV2SessionPin(ReviewV2SessionPin.Version, a.Actor, purpose, p.Client, ProviderDigest(a.Actor), hash, 1,
            now.AddMinutes(-1), now.AddMinutes(4), false);
        if (securityNetwork is not null) { var identity = securityNetwork.Identities.Values.Single(x => x.Subject == a.Actor.Subject);
            pin = pin with { ValidFrom = DateTimeOffset.FromUnixTimeSeconds(identity.IssuedAt), ValidUntil = DateTimeOffset.FromUnixTimeSeconds(Math.Min(identity.ExpiresAt,identity.AuthenticatedAt+300)) }; }
        await using var db = Owner();
        db.Add(new ReviewV2SessionRow { SessionHash = hash, EnrollmentId = a.EnrollmentId, Generation = a.Generation, Epoch = 1, ValidUntil = pin.ValidUntil, PinPayload = ReviewSnapshotCodec.Write(pin) });
        db.Add(new ReviewV2SessionSecretRow { SessionHash = hash, Ciphertext = sessionCipher.Seal("session/" + hash, new { Token = "synthetic-private-session-material" }) });
        await db.SaveChangesAsync();
    }
    private async Task LbiSetup(bool sharedSubject = false, ReviewV2SourcePin? admitted = null)
    {
        foreach (var kind in Enum.GetValues<ReviewV2PrivateRole>())
        {
            var name = "review_private_" + kind.ToString().ToLowerInvariant() + "_" + id; roles.Add(name);
            var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)); await Sql($"CREATE ROLE \"{name}\" LOGIN NOINHERIT PASSWORD '{password}'");
            await using var connection = new NpgsqlConnection(owner); await connection.OpenAsync();
            await ReviewV2LifecyclePrivileges.GrantAsync(connection, schema, name, kind);
            privateSources[kind] = new NpgsqlConnectionStringBuilder(owner) { Username = name, Password = password }.ConnectionString;
        }
        var source = admitted ?? new ReviewV2SourcePin(ReviewV2SourcePin.FormatVersion, G(90), 1, G(1), candidate.Actor, candidate.HumanReference, G(91), 1, 0,
            clock.GetUtcNow().AddHours(-1), clock.GetUtcNow().AddHours(1), false);
        var plan = new ReviewV2ContainmentPlan([new(ReviewV2DenyEffect.LocalSessions, "fixture_sessions", [G(1)]),
            new(ReviewV2DenyEffect.ProviderLogout, "fixture_provider", sharedSubject ? [G(1), G(99)] : [G(1)])]);
        await using (var db = Owner())
        {
            db.Add(new ReviewV2SubjectFenceRow { Issuer = candidate.Actor.Issuer, Subject = candidate.Actor.Subject });
            db.Add(new ReviewV2LifecycleSourceRow { EnrollmentId = candidate.Id, Generation = 1, Version = 1, PinPayload = ReviewSnapshotCodec.Write(source) });
            db.Add(new ReviewV2ContainmentRow { Id = G(92), EnrollmentId = candidate.Id, Generation = 1, Version = 1,
                PlanDigest = ReviewV2ContainmentPlan.Digest(plan)!, PlanPayload = ReviewSnapshotCodec.Write(plan) });
            await db.SaveChangesAsync();
            db.Add(new ReviewV2LifecycleStateRow { EnrollmentId = candidate.Id, Generation = 1 }); await db.SaveChangesAsync();
        }
        await Session(proposer, ReviewV2Purpose.SecurityManagement); await Session(peer, ReviewV2Purpose.SecurityManagement);
        if(securityNetwork?.CandidateBroker!=true)
            await Session(Authority(candidate.Actor.Subject, 62) with { Actor = candidate.Actor, EnrollmentId = candidate.Id, Generation = candidate.Generation }, ReviewV2Purpose.CandidateAttestation);
    }
    private async Task<ReviewV2LifecycleCommand> LbiRequest(ReviewerLifecycleAction action, Guid? operation = null, ReviewAuthority? actorOverride = null, bool addProof = true)
    {
        await using var db = Owner(); var row = await db.Set<ReviewEnrollmentRow>().SingleAsync(x => x.Id == candidate.Id);
        var enrollment = ReviewSnapshotCodec.Read<ReviewerEnrollment>(row.Payload);
        var a = actorOverride ?? (action == ReviewerLifecycleAction.Review ? peer : proposer); var caller = SecurityCaller(a); var now = clock.GetUtcNow();
        var authority = ReviewSnapshotCodec.Authority(await db.Set<ReviewAuthorityRow>().SingleAsync(x => x.EnrollmentId == candidate.Id));
        var source = ReviewSnapshotCodec.Read<ReviewV2SourcePin>((await db.Set<ReviewV2LifecycleSourceRow>().SingleAsync(x => x.EnrollmentId == enrollment.Id)).PinPayload);
        var c = await db.Set<ReviewV2ContainmentRow>().SingleAsync(x => x.EnrollmentId == enrollment.Id);
        var f = await db.Set<ReviewV2SubjectFenceRow>().SingleAsync(x => x.Issuer == enrollment.Actor.Issuer && x.Subject == enrollment.Actor.Subject);
        var pin = new ReviewV2ContainmentPin(c.Id, c.Version, enrollment.Actor, enrollment.Id, enrollment.Generation, c.PlanDigest, c.RecoveryBlocked || f.RecoveryBlocked);
        var decision = await db.Set<ReviewV2DecisionGrant>().SingleOrDefaultAsync(x => x.EnrollmentId == enrollment.Id);
        Assert.True(ReviewV2LifecycleFacts.TryAuthority(enrollment, authority, source, pin, out var pins, (ReviewV2CaseDecisionPermission)(decision?.Permissions ?? 0)));
        var reference = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var body = new JsonObject { ["contractVersion"] = "2", ["operationId"] = (operation ?? Guid.NewGuid()).ToString(), ["expectedRevision"] = row.Revision.ToString(CultureInfo.InvariantCulture),
            ["generation"] = row.Generation.ToString(CultureInfo.InvariantCulture), ["authorityBindingDigest"] = pins!.ContextDigest, ["action"] = action.ToString(), ["reasonCode"] = "fixture_lifecycle",
            ["identityAttestationRef"] = action == ReviewerLifecycleAction.BindIdentity ? reference : null,
            ["mfaAttestationRef"] = action is ReviewerLifecycleAction.ValidateMfa or ReviewerLifecycleAction.Review or ReviewerLifecycleAction.Activate ? reference : null };
        Assert.True(ReviewV2Wire.TryRoute("POST", $"/api/admin/v2/reviewer-enrollments/{candidate.Id:D}/transitions", out var route));
        Assert.Null(ReviewV2Wire.ParseRequest(route!, "application/json", Encoding.UTF8.GetBytes(body.ToJsonString()), out var parsed)); var command = Assert.IsType<ReviewV2LifecycleCommand>(parsed);
        if (!addProof || action is ReviewerLifecycleAction.Suspend or ReviewerLifecycleAction.Revoke) return command;
        var session = ReviewSnapshotCodec.Read<ReviewV2SessionPin>((await db.Set<ReviewV2SessionRow>().SingleAsync(x => x.SessionHash == Local(a.Actor))).PinPayload);
        Assert.True(ReviewV2Canonical.TryCommand(command, a.Actor, out var digest));
        var binding = new ReviewV2ProofBinding(a.Actor, caller.SessionDigest, enrollment.Actor, enrollment.HumanReference, G(1), enrollment.Id, enrollment.Generation, enrollment.Revision,
            pins.ContextDigest, command.OperationId, action, digest!);
        var handle = command.IdentityAttestation ?? command.MfaAttestation!.Value; var referenceDigest = ReviewV2LifecycleFacts.ReferenceDigest(handle)!;
        var until = new[] { now.AddMinutes(2), session.ValidUntil }.Min();
        var step = new ReviewV2ProofStepRow { ReferenceDigest = referenceDigest, EnrollmentId = enrollment.Id, Generation = enrollment.Generation,
            Kind = action == ReviewerLifecycleAction.BindIdentity ? 0 : 1, OperatorSessionHash = session.LocalSessionDigest, SourceDigest = ReviewV2LifecycleFacts.SourceDigest(source)!, ValidUntil = until };
        if (step.Kind == 0)
        {
            var identity = new ReviewV2IdentityStep(new(binding, source.ProvenanceId, source.SourceEnrollmentId, now, until, false),
                ReviewV2LifecycleFacts.SessionDigest(session)!, ReviewV2LifecycleFacts.SourceDigest(source)!, referenceDigest);
            step.Ciphertext = proofCipher.Seal(PostgresReviewStore.StepEnvelopeBinding(step), identity);
        }
        else
        {
            var candidateSession = ReviewSnapshotCodec.Read<ReviewV2SessionPin>((await db.Set<ReviewV2SessionRow>().SingleAsync(x => x.SessionHash == Local(candidate.Actor, ReviewV2Purpose.CandidateAttestation))).PinPayload);
            var cp = ReviewV2Profile.For(ReviewV2Purpose.CandidateAttestation); var rootUntil = new[] { now.AddMinutes(4), source.ValidUntil, candidateSession.ValidUntil }.Min();
            var root = new ReviewV2MfaRoot(Guid.NewGuid(), enrollment.Actor, enrollment.HumanReference, G(1), enrollment.Id, enrollment.Generation,
                ReviewV2LifecycleFacts.SessionDigest(candidateSession)!, ReviewV2LifecycleFacts.SourceDigest(source)!, H("fixture-consent"),
                [ReviewerLifecycleAction.ValidateMfa, ReviewerLifecycleAction.Review, ReviewerLifecycleAction.Activate], cp.Client, cp.Audience,
                VerificationDecisionPolicy.RequiredAssurance, now.AddMinutes(-1), now.AddMinutes(-1), now.AddMinutes(4), now, rootUntil, false);
            var challengeHash = H("challenge/" + root.Id); db.Add(new ReviewV2ChallengeRow { ChallengeHash = challengeHash, EnrollmentId = enrollment.Id, Generation = enrollment.Generation,
                OperatorSessionHash = session.LocalSessionDigest, BindingDigest = digest!, ValidUntil = until, Ciphertext = proofCipher.Seal("challenge/" + challengeHash, new { BoundIntent = digest }) });
            var rr = new ReviewV2ProofRootRow { Id = root.Id, ChallengeHash = challengeHash, EnrollmentId = enrollment.Id, Generation = enrollment.Generation,
                CandidateSessionHash = candidateSession.LocalSessionDigest, SourceDigest = ReviewV2LifecycleFacts.SourceDigest(source)!, ValidUntil = rootUntil };
            rr.Ciphertext = proofCipher.Seal(PostgresReviewStore.RootEnvelopeBinding(rr), root); db.Add(rr);
            Assert.True(ReviewV2LifecycleFacts.TryDeriveMfa(root, source, session, binding, handle, now, until, out var mfa));
            step.RootId = root.Id; step.Ciphertext = proofCipher.Seal(PostgresReviewStore.StepEnvelopeBinding(step), mfa!);
        }
        db.Add(step); await db.SaveChangesAsync(); return command;
    }
    private Task<ReviewPersistenceResult> LbiSend(ReviewV2LifecycleCommand command, ReviewAuthority? actor = null, ReviewV2PrivateCodec? key = null)
    {
        var a = actor ?? (command.Action == ReviewerLifecycleAction.Review ? peer : proposer);
        return LifecycleStore().TransitionV2Async(command, SecurityCaller(a), Local(a.Actor), key ?? proofCipher);
    }
    private async Task LbiActive()
    {
        foreach (var action in new[] { ReviewerLifecycleAction.BindIdentity, ReviewerLifecycleAction.ValidateMfa, ReviewerLifecycleAction.Review, ReviewerLifecycleAction.Activate })
            Assert.True((await LbiSend(await LbiRequest(action))).Succeeded);
    }
    private async Task LbiCounts(int count, int consumed, int effects = 0)
    {
        await using var db = Owner();
        await db.Database.OpenConnectionAsync(); Assert.Equal(count, await db.Set<ReviewV2LifecycleReceiptRow>().CountAsync());
        Assert.Equal(count, await db.Set<ReviewOperationRow>().CountAsync()); Assert.Equal(count, await db.Set<ReviewAuditRow>().CountAsync());
        Assert.Equal(consumed, await db.Set<ReviewV2ConsumptionRow>().CountAsync()); Assert.Equal(effects, await db.Set<ReviewV2DenialEffectRow>().CountAsync());
        Assert.Equal(baseline, await BusinessSnapshot());
    }

    [ReviewPersistenceDatabaseFact]
    public async Task LbiCompleteLifecycleConsumesFourDistinctStepsAndRetainsReviewBinding()
    {
        await LbiSetup(); await LbiActive(); await LbiCounts(4, 4);
        await using var db = Owner(); var enrollment = await db.Set<ReviewEnrollmentRow>().SingleAsync(x => x.Id == candidate.Id);
        Assert.Equal(4, enrollment.State); Assert.Equal(4, enrollment.Revision);
        Assert.NotNull((await db.Set<ReviewV2LifecycleStateRow>().SingleAsync()).ReviewPinPayload);
        var receipt = await db.Set<ReviewV2LifecycleReceiptRow>().SingleAsync(x => x.Action == 2); Assert.Equal(2, receipt.Format);
        Assert.DoesNotContain("synthetic-private-session-material", string.Join('\n', await db.Set<ReviewV2SessionSecretRow>().Select(x => x.Ciphertext).ToArrayAsync()));
    }
    [ReviewPersistenceDatabaseFact]
    public async Task LbiConcurrentExactReplayConsumesOnceAndCrossActorOrBindingConflicts()
    {
        await LbiSetup(); var command = await LbiRequest(ReviewerLifecycleAction.BindIdentity);
        var results = await Task.WhenAll(LbiSend(command), LbiSend(command)); Assert.All(results, x => Assert.True(x.Succeeded)); Assert.Single(results, x => x.Replayed);
        Assert.Equal(results[0].Receipt, results[1].Receipt); await LbiCounts(1, 1);
        Assert.Equal(ReviewPersistenceError.OperationConflict, (await LbiSend(command, peer)).Error);
        Assert.Equal(ReviewPersistenceError.OperationConflict, (await LbiSend(await LbiRequest(ReviewerLifecycleAction.ValidateMfa, command.OperationId))).Error);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task LbiReplayPrecedesFreshProofAndActionButRequiresCurrentSessionCoverage()
    {
        await LbiSetup(); var command = await LbiRequest(ReviewerLifecycleAction.BindIdentity); Assert.True((await LbiSend(command)).Succeeded);
        await SetGrant(proposer with { Capabilities = ReviewCapability.SuspendAuthority, GrantRevision = 5 });
        clock.Set(Now.AddMinutes(3));
        Assert.True((await LifecycleStore().TransitionV2Async(command, SecurityCaller(proposer, ["review.authority.deny"]), Local(proposer.Actor), proofCipher)).Replayed);
        await Sql($"UPDATE \"ReviewV2Sessions\" SET \"Revoked\"=true,\"Epoch\"=\"Epoch\"+1 WHERE \"SessionHash\"='{Local(proposer.Actor)}'");
        Assert.Equal(ReviewPersistenceError.Denied, (await LbiSend(command)).Error); await LbiCounts(1, 1);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task LbiSameRevisionCompetitionAndSingleUseReferenceHaveOneWinner()
    {
        await LbiSetup(); var first = await LbiRequest(ReviewerLifecycleAction.BindIdentity); var second = await LbiRequest(ReviewerLifecycleAction.BindIdentity);
        var result = await Task.WhenAll(LbiSend(first), LbiSend(second)); Assert.Single(result, x => x.Succeeded); Assert.Single(result, x => x.Error == ReviewPersistenceError.Conflict);
        await LbiCounts(1, 1);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, (await Assert.ThrowsAsync<PostgresException>(() => Sql("INSERT INTO \"ReviewV2Consumptions\" SELECT * FROM \"ReviewV2Consumptions\""))).SqlState);
        Assert.Equal(PostgresErrorCodes.CheckViolation, (await Assert.ThrowsAsync<PostgresException>(() => Sql("UPDATE \"ReviewV2Consumptions\" SET \"Payload\"='{}'"))).SqlState);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task LbiAuditReceiptConsumptionFailuresRollBackAllStateAndAllowOriginalRetry()
    {
        await LbiSetup(); var command = await LbiRequest(ReviewerLifecycleAction.BindIdentity);
        foreach (var table in new[] { "ReviewAudit", "ReviewV2LifecycleReceipts", "ReviewV2Consumptions" })
        {
            await Sql($"CREATE FUNCTION fail_lbi() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'fixture'; END $$; REVOKE ALL ON FUNCTION fail_lbi() FROM PUBLIC; CREATE TRIGGER fail_lbi BEFORE INSERT ON \"{table}\" FOR EACH ROW EXECUTE FUNCTION fail_lbi()");
            Assert.Equal(ReviewPersistenceError.Unavailable, (await LbiSend(command)).Error); await LbiCounts(0, 0);
            await Sql($"DROP TRIGGER fail_lbi ON \"{table}\"; DROP FUNCTION fail_lbi()");
        }
        Assert.True((await LbiSend(command)).Succeeded); await LbiCounts(1, 1);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task LbiDenialCommitsEpochsFencesAndExactOutboxAtomically()
    {
        await LbiSetup(); await LbiActive(); await MapV2();
        await using var snapshot = Owner(); var current = ReviewSnapshotCodec.Authority(await snapshot.Set<ReviewAuthorityRow>().AsNoTracking().SingleAsync(x => x.EnrollmentId == candidate.Id));
        var reader = new PostgresReviewV2Reads(sources[ReviewStorageRole.Reader], G(1), new(Issuer, PublicIssuer, "merchora-review-api-v2", "fixture-review-web-v2"), clock);
        Assert.Null((await reader.ReadAsync(V2Route("/review-context", "GET"), V2Caller(current, true), default)).Error);
        var command = await LbiRequest(ReviewerLifecycleAction.Suspend); Assert.True((await LbiSend(command)).Succeeded);
        Assert.Equal(ReviewV2ReadError.Denied, (await reader.ReadAsync(V2Route("/review-context", "GET"), V2Caller(current, true), default)).Error);
        await LbiCounts(5, 4, 2); await using var db = Owner(); Assert.True((await db.Set<ReviewV2SubjectFenceRow>().SingleAsync()).RecoveryBlocked);
        Assert.All(await db.Set<ReviewV2ProofStepRow>().ToArrayAsync(), x => Assert.True(x.Withdrawn));
        Assert.All(await db.Set<ReviewV2SessionRow>().Where(x => x.EnrollmentId == candidate.Id).ToArrayAsync(), x => { Assert.True(x.Revoked); Assert.Equal(2, x.Epoch); });
        Assert.Null((await db.Set<ReviewV2LifecycleStateRow>().SingleAsync()).ReviewPinPayload);
        Assert.True((await LbiSend(command)).Replayed); await LbiCounts(5, 4, 2);
        await using (var forge = Owner())
        {
            var original = await forge.Set<ReviewV2DenialEffectRow>().AsNoTracking().FirstAsync();
            var foreign = ReviewSnapshotCodec.Read<ReviewV2EffectTarget>(original.TargetPayload) with { ObligationId = Guid.NewGuid(), Target = Identity("unrelated-provider-subject") };
            foreign = foreign with { IdempotencyDigest = ReviewV2Reconciliation.Idempotency(foreign)! };
            forge.Add(new ReviewV2DenialEffectRow { Id = foreign.ObligationId, OperationId = foreign.OperationId, EnrollmentId = foreign.EnrollmentId, Generation = foreign.Generation,
                DenialRevision = foreign.DenialRevision, Effect = (int)foreign.Effect, DestinationCode = foreign.DestinationCode, IdempotencyDigest = foreign.IdempotencyDigest,
                TargetPayload = ReviewSnapshotCodec.Write(foreign), StatePayload = ReviewSnapshotCodec.Write(new ReviewV2EffectSnapshot(foreign, ReviewV2EffectState.Pending, 0, 0, null, null, Now, false, false, null)) });
            Assert.Equal(PostgresErrorCodes.CheckViolation, ((PostgresException)(await Assert.ThrowsAsync<DbUpdateException>(() => forge.SaveChangesAsync())).InnerException!).SqlState);
        }
        var copy = await db.Set<ReviewV2SessionRow>().SingleAsync(x => x.EnrollmentId == candidate.Id);
        db.Add(new ReviewV2SessionRow { SessionHash = H("late-session"), EnrollmentId = copy.EnrollmentId, Generation = 1, Epoch = 1, ValidUntil = copy.ValidUntil, PinPayload = copy.PinPayload });
        Assert.Equal(PostgresErrorCodes.CheckViolation, ((PostgresException)(await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync())).InnerException!).SqlState);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task LbiOutboxFailureRollsBackDenialEpochProofWithdrawalAndAudit()
    {
        await LbiSetup(); await LbiActive(); var command = await LbiRequest(ReviewerLifecycleAction.Suspend);
        await Sql("CREATE FUNCTION fail_lbi() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'fixture'; END $$; REVOKE ALL ON FUNCTION fail_lbi() FROM PUBLIC; CREATE TRIGGER fail_lbi BEFORE INSERT ON \"ReviewV2DenialEffects\" FOR EACH ROW EXECUTE FUNCTION fail_lbi()");
        Assert.Equal(ReviewPersistenceError.Unavailable, (await LbiSend(command)).Error); await LbiCounts(4, 4);
        await using var db = Owner(); Assert.False((await db.Set<ReviewV2SubjectFenceRow>().SingleAsync()).RecoveryBlocked);
        Assert.All(await db.Set<ReviewV2ProofStepRow>().ToArrayAsync(), x => Assert.False(x.Withdrawn));
        Assert.Equal(4, (await db.Set<ReviewEnrollmentRow>().SingleAsync(x => x.Id == candidate.Id)).State);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task LbiSharedProviderSubjectBlocksBroadEffectWithoutBlockingScopedDenial()
    {
        await LbiSetup(true); await LbiActive();
        await using (var state = Owner())
        {
            var self = ReviewSnapshotCodec.Authority(await state.Set<ReviewAuthorityRow>().SingleAsync(x => x.EnrollmentId == candidate.Id));
            await Session(self, ReviewV2Purpose.SecurityManagement);
            var command = await LbiRequest(ReviewerLifecycleAction.Revoke, actorOverride: self); Assert.True((await LbiSend(command, self)).Succeeded);
            Assert.Equal(ReviewPersistenceError.Denied, (await LbiSend(command, self)).Error);
        }
        await using var db = Owner(); var effects = await db.Set<ReviewV2DenialEffectRow>().ToArrayAsync();
        Assert.Equal(ReviewV2EffectState.Blocked, ReviewSnapshotCodec.Read<ReviewV2EffectSnapshot>(effects.Single(x => x.Effect == 1).StatePayload).State);
        Assert.Equal(ReviewV2EffectState.Pending, ReviewSnapshotCodec.Read<ReviewV2EffectSnapshot>(effects.Single(x => x.Effect == 2).StatePayload).State); await LbiCounts(5, 4, 2);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task LbiEncryptedProofRejectsWrongKeyTamperBindingAndExpiredPostWaitInputs()
    {
        await LbiSetup(); var command = await LbiRequest(ReviewerLifecycleAction.BindIdentity);
        Assert.Equal(ReviewPersistenceError.Unavailable, (await LbiSend(command, key: new(RandomNumberGenerator.GetBytes(32), "proof"))).Error);
        Assert.Equal(ReviewPersistenceError.Unavailable, (await LbiSend(command, key: sessionCipher)).Error);
        await using (var db = Owner())
        {
            var step = await db.Set<ReviewV2ProofStepRow>().SingleAsync();
            Assert.ThrowsAny<CryptographicException>(() => proofCipher.Open<ReviewV2IdentityStep>("another-row", step.Ciphertext));
            var bytes = Convert.FromBase64String(step.Ciphertext); bytes[^1] ^= 1;
            Assert.ThrowsAny<CryptographicException>(() => proofCipher.Open<ReviewV2IdentityStep>(PostgresReviewStore.StepEnvelopeBinding(step), Convert.ToBase64String(bytes)));
        }
        clock.Set(Now.AddMinutes(2)); Assert.Equal(ReviewPersistenceError.Conflict, (await LbiSend(command)).Error); await LbiCounts(0, 0);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task LbiPrivateRolesAndOldRolesCannotCrossPayloadAuthorityOrHistoryBoundaries()
    {
        await LbiSetup();
        foreach (var pair in privateSources)
        {
            await using var conn = new NpgsqlConnection(pair.Value); await conn.OpenAsync(); await ReviewV2LifecyclePrivileges.ValidateAsync(conn, schema, pair.Key);
            foreach (var query in new[] { "SELECT * FROM \"ReviewAudit\"", "UPDATE \"ReviewAuthorities\" SET \"GrantPayload\"='{}'", "DELETE FROM \"ReviewV2Consumptions\"", "CREATE TABLE escape(id int)", "SELECT \"ValidateReviewV2Lifecycle\"()" })
            { await using var cmd = new NpgsqlCommand(query, conn); Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await Assert.ThrowsAsync<PostgresException>(() => cmd.ExecuteNonQueryAsync())).SqlState); }
        }
        foreach (var kind in Enum.GetValues<ReviewStorageRole>())
        {
            await using var conn = new NpgsqlConnection(sources[kind]); await conn.OpenAsync(); await ReviewPersistencePrivileges.ValidateAsync(conn, schema, kind);
            await using var cmd = new NpgsqlCommand("SELECT * FROM \"ReviewV2SessionSecrets\"", conn);
            if(kind==ReviewStorageRole.SecurityWebV2)await cmd.ExecuteNonQueryAsync();
            else Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await Assert.ThrowsAsync<PostgresException>(() => cmd.ExecuteNonQueryAsync())).SqlState);
        }
        await Sql($"GRANT SELECT ON \"ReviewV2SessionSecrets\" TO \"review_lifecyclev2_{id}\"");
        await using var unsafeConn = new NpgsqlConnection(sources[ReviewStorageRole.LifecycleV2]); await unsafeConn.OpenAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => ReviewPersistencePrivileges.ValidateAsync(unsafeConn, schema, ReviewStorageRole.LifecycleV2));
    }
    [ReviewPersistenceDatabaseFact]
    public async Task LbiLegacyWriterAndForgedParentCannotAdvanceManagedEnrollment()
    {
        var legacy = await Transition(ReviewerLifecycleAction.BindIdentity); Assert.True(legacy.Succeeded);
        await LbiSetup();
        Assert.Equal(ReviewPersistenceError.OperationConflict, (await LbiSend(await LbiRequest(ReviewerLifecycleAction.ValidateMfa, legacy.Receipt!.OperationId))).Error);
        Assert.Equal(ReviewPersistenceError.Unavailable, (await Transition(ReviewerLifecycleAction.ValidateMfa)).Error);
        await using (var verify = Owner())
        {
            Assert.Single(await verify.Set<ReviewOperationRow>().ToArrayAsync()); Assert.Single(await verify.Set<ReviewAuditRow>().ToArrayAsync());
            Assert.Empty(await verify.Set<ReviewV2LifecycleReceiptRow>().ToArrayAsync()); Assert.Empty(await verify.Set<ReviewV2ConsumptionRow>().ToArrayAsync());
            Assert.Equal(baseline, await BusinessSnapshot());
        }
        await using var db = Owner(); var row = await db.Set<ReviewEnrollmentRow>().SingleAsync(x => x.Id == candidate.Id); row.Revision++;
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
    [ReviewPersistenceDatabaseFact]
    public async Task LbiOutboxCASUnknownDeliveryAndProbePreserveRecoveryFence()
    {
        await LbiSetup(); await LbiActive(); Assert.True((await LbiSend(await LbiRequest(ReviewerLifecycleAction.Suspend))).Succeeded);
        await using var db = Owner(); var effect = await db.Set<ReviewV2DenialEffectRow>().FirstAsync();
        var store = new PostgresReviewV2Outbox(privateSources[ReviewV2PrivateRole.Outbox], OutboxBudget(), clock); var lease = Guid.NewGuid();
        var claims = await Task.WhenAll(store.ChangeAsync(effect.Id, 0, new(ReviewV2OutboxAction.Claim, lease)), store.ChangeAsync(effect.Id, 0, new(ReviewV2OutboxAction.Claim, Guid.NewGuid())));
        Assert.Single(claims, x => x.Error is null); Assert.Single(claims, x => x.Error == ReviewPersistenceError.Conflict);
        clock.Set(Now.AddSeconds(15)); var unknown = await store.ChangeAsync(effect.Id, 1, new(ReviewV2OutboxAction.Expire, Guid.Empty)); Assert.Null(unknown.Error);
        Assert.Equal(ReviewV2EffectState.Unknown, unknown.Snapshot!.State);
        Assert.Equal(ReviewPersistenceError.Conflict, (await store.ChangeAsync(effect.Id, 2, new(ReviewV2OutboxAction.Settle, lease, true, true, H("fixture-evidence")))).Error);
        var probe = await store.ChangeAsync(effect.Id, 2, new(ReviewV2OutboxAction.Probe, Guid.Empty, true, false, H("fixture-evidence"))); Assert.Null(probe.Error); Assert.True(probe.Snapshot!.UnsafeDelivery);
        await Assert.ThrowsAsync<PostgresException>(() => Sql("UPDATE \"ReviewV2SubjectFences\" SET \"RecoveryBlocked\"=false"));
        Assert.True((await db.Set<ReviewV2SubjectFenceRow>().AsNoTracking().SingleAsync()).RecoveryBlocked); await LbiCounts(5, 4, 2);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task LbiPopulatedDowngradeRefusesAndExactHistoryRemains()
    {
        await LbiSetup(); Assert.True((await LbiSend(await LbiRequest(ReviewerLifecycleAction.BindIdentity))).Succeeded);
        await using var db = Owner(); await Assert.ThrowsAsync<PostgresException>(() => db.GetService<IMigrator>().MigrateAsync("20261217063036_ReviewV2DecisionIntegration"));
        await LbiCounts(1, 1); Assert.False(db.Database.HasPendingModelChanges());
    }
    [ReviewPersistenceDatabaseFact]
    public async Task LbiEmptyDowngradeUpgradePreservesPriorBusinessAndReviewHistory()
    {
        var original = await BusinessSnapshot(); await using var db = Owner();
        await db.GetService<IMigrator>().MigrateAsync("20261217063036_ReviewV2DecisionIntegration"); await db.Database.MigrateAsync(); await db.Database.MigrateAsync();
        Assert.Equal(original, await BusinessSnapshot()); Assert.Equal(5, await db.Set<ReviewEnrollmentRow>().CountAsync());
    }
    [ReviewPersistenceDatabaseFact]
    public async Task LbiRealScopeWaitExpiresProofBeforeConsumption()
    {
        await LbiSetup(); var command = await LbiRequest(ReviewerLifecycleAction.BindIdentity);
        await using var blocker = await Hold("SELECT * FROM \"ReviewScopes\" FOR UPDATE");
        var work = LbiSend(command); await WaitForLock(ReviewStorageRole.LifecycleV2); clock.Set(Now.AddMinutes(2)); await End(blocker);
        Assert.Equal(ReviewPersistenceError.Conflict, (await work).Error); await LbiCounts(0, 0);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task LbiSessionRevocationAndSourceWithdrawalSerializeWithConsumption()
    {
        await LbiSetup(); var command = await LbiRequest(ReviewerLifecycleAction.BindIdentity);
        await using (var blocker = await Hold($"UPDATE \"ReviewV2Sessions\" SET \"Revoked\"=true,\"Epoch\"=\"Epoch\"+1 WHERE \"SessionHash\"='{Local(proposer.Actor)}'"))
        {
            var work = LbiSend(command); await WaitForLock(ReviewStorageRole.LifecycleV2); await End(blocker);
            Assert.Equal(ReviewPersistenceError.Denied, (await work).Error);
        }
        var peerCommand = await LbiRequest(ReviewerLifecycleAction.BindIdentity, actorOverride: peer);
        await using (var blocker = await Hold("SELECT * FROM \"ReviewV2LifecycleSources\" FOR UPDATE"))
        {
            var work = LbiSend(peerCommand, peer); await WaitForLock(ReviewStorageRole.LifecycleV2);
            await using var db = Owner(); var current = await db.Set<ReviewV2LifecycleSourceRow>().AsNoTracking().SingleAsync();
            var source = ReviewSnapshotCodec.Read<ReviewV2SourcePin>(current.PinPayload) with { Version = 2, WithdrawalEpoch = 1, Withdrawn = true };
            await using var update = new NpgsqlCommand("UPDATE \"ReviewV2LifecycleSources\" SET \"Version\"=2,\"WithdrawalEpoch\"=1,\"Withdrawn\"=true,\"PinPayload\"=@payload", blocker);
            update.Parameters.AddWithValue("payload", NpgsqlTypes.NpgsqlDbType.Jsonb, ReviewSnapshotCodec.Write(source)); await update.ExecuteNonQueryAsync(); await End(blocker);
            Assert.False((await work).Succeeded);
        }
        await LbiCounts(0, 0);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task LbiSavedReviewRejectsFreshCommandWithChangedProspectiveDecisionGrant()
    {
        await LbiSetup();
        foreach (var action in new[] { ReviewerLifecycleAction.BindIdentity, ReviewerLifecycleAction.ValidateMfa, ReviewerLifecycleAction.Review }) Assert.True((await LbiSend(await LbiRequest(action))).Succeeded);
        await using (var db = Owner())
        {
            db.Add(new ReviewV2DecisionGrant { ScopeId = G(1), Issuer = candidate.Actor.Issuer, Subject = candidate.Actor.Subject, EnrollmentId = candidate.Id,
                Generation = 1, GrantRevision = 3, Permissions = 3 }); await db.SaveChangesAsync();
        }
        Assert.Equal(ReviewPersistenceError.Conflict, (await LbiSend(await LbiRequest(ReviewerLifecycleAction.Activate))).Error); await LbiCounts(3, 3);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task LbiOutboxBudgetsSurviveRestartAndStaleRootsCannotClaimOrReuseSubject()
    {
        await LbiSetup(); await LbiActive(); Assert.True((await LbiSend(await LbiRequest(ReviewerLifecycleAction.Suspend))).Succeeded);
        await using var db = Owner(); var effect = await db.Set<ReviewV2DenialEffectRow>().FirstAsync(); long version = 0;
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            var store = new PostgresReviewV2Outbox(privateSources[ReviewV2PrivateRole.Outbox], OutboxBudget(), clock); var lease = Guid.NewGuid();
            var claimed = await store.ChangeAsync(effect.Id, version++, new(ReviewV2OutboxAction.Claim, lease)); Assert.Null(claimed.Error);
            var settled = await store.ChangeAsync(effect.Id, version++, new(ReviewV2OutboxAction.Settle, lease, false, true, H("fixture-failed-effect"))); Assert.Null(settled.Error);
            Assert.Equal(attempt, settled.Snapshot!.Attempts); clock.Set(settled.Snapshot.NextAttemptAt);
        }
        var restarted = new PostgresReviewV2Outbox(privateSources[ReviewV2PrivateRole.Outbox], OutboxBudget(), clock);
        Assert.Equal(ReviewPersistenceError.Conflict, (await restarted.ChangeAsync(effect.Id, version, new(ReviewV2OutboxAction.Claim, Guid.NewGuid()))).Error);
        var other = await db.Set<ReviewV2DenialEffectRow>().FirstAsync(x => x.Id != effect.Id);
        await Sql("UPDATE \"ReviewV2Containments\" SET \"Version\"=\"Version\"+1");
        Assert.Equal(ReviewPersistenceError.Conflict, (await restarted.ChangeAsync(other.Id, 0, new(ReviewV2OutboxAction.Claim, Guid.NewGuid()))).Error);
        var next = candidate with { Id = G(999), Generation = 2 };
        db.Add(new ReviewEnrollmentRow { Id = next.Id, ScopeId = next.ScopeId, Issuer = next.Actor.Issuer, Subject = next.Actor.Subject, Generation = 2, Payload = ReviewSnapshotCodec.Write(next) }); await db.SaveChangesAsync();
        db.Add(new ReviewV2LifecycleStateRow { EnrollmentId = next.Id, Generation = 2 });
        Assert.Equal(PostgresErrorCodes.CheckViolation, ((PostgresException)(await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync())).InnerException!).SqlState);
    }
    [ReviewPersistenceDatabaseFact]
    public async Task LbiPostgresMicrosecondRoundTripPreservesOriginalSessionAndProofPins()
    {
        clock.Set(Now.AddTicks(1)); await LbiSetup();
        foreach (var action in new[] { ReviewerLifecycleAction.BindIdentity, ReviewerLifecycleAction.ValidateMfa, ReviewerLifecycleAction.Review, ReviewerLifecycleAction.Activate })
        {
            var command = await LbiRequest(action); clock.Set(clock.GetUtcNow().AddMilliseconds(1));
            var result = await LbiSend(command); Assert.True(result.Succeeded);
            Assert.True((await LbiSend(command)).Replayed);
        }
        await LbiCounts(4, 4);
    }
}
