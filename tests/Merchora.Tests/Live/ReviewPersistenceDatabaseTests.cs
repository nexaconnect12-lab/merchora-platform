using System.Security.Cryptography;
using System.Text;
using Merchora.Application;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;
using static Merchora.Tests.OfflineReviewEligibilityTests;

namespace Merchora.Tests.Live;

public sealed class ReviewPersistenceDatabaseFactAttribute : FactAttribute
{
    public ReviewPersistenceDatabaseFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("MERCHORA_REVIEW_DATABASE") is null) Skip = "Run scripts/test-review-persistence.mjs with Docker.";
    }
}

[Trait("Category", "Live")]
public sealed partial class ReviewPersistenceDatabaseTests : IAsyncLifetime
{
    private readonly string id = Guid.NewGuid().ToString("N");
    private string schema = "", owner = "", baseline = "";
    private readonly Dictionary<ReviewStorageRole, string> sources = [];
    private readonly List<string> roles = [];
    private readonly Clock clock = new();
    private OfflineReviewPolicy policy = Policy();
    private ReviewAuthority completer = Authority(), decider = Authority("decider", 51), proposer = Authority("fixture-operator", 60), peer = Authority("fixture-peer", 61);
    private readonly IdentityKey producer = Identity("fixture-input-projection");
    private ReviewerEnrollment candidate = null!;
    private SellerProfile seller = null!;
    private Tenant tenant = null!;
    private SellerVerificationCase review = null!;
    private sealed class Clock : TimeProvider
    {
        private long ticks = Now.UtcTicks;
        internal bool Realtime;
        public override DateTimeOffset GetUtcNow() => Realtime ? new(DateTimeOffset.UtcNow.UtcTicks/10*10,TimeSpan.Zero) : new(Interlocked.Read(ref ticks), TimeSpan.Zero);
        public void Set(DateTimeOffset value) => Interlocked.Exchange(ref ticks, value.UtcTicks);
    }
    private PlatformDbContext Owner() => new(new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql(owner).Options);
    private PostgresReviewStore Store(ReviewStorageRole role) => new(sources[role], role, G(1), Trust(), TimeSpan.FromMinutes(20), clock, producer);
    private ReviewCaller Caller(ReviewAuthority? actor = null, ReviewCapability signed = All) => new(Auth((actor ?? completer).Actor, clock.GetUtcNow()), signed);
    private async Task Sql(string sql)
    {
        await using var connection = new NpgsqlConnection(owner); await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection); await command.ExecuteNonQueryAsync();
    }
    public async Task InitializeAsync()
    {
        var raw = sourceProviderNetwork?.Database ?? securityNetwork?.Database ?? Environment.GetEnvironmentVariable("MERCHORA_REVIEW_DATABASE"); if (raw is null) return;
        var settings = new NpgsqlConnectionStringBuilder(raw);
        if (sourceProviderNetwork is null && securityNetwork is null && Environment.GetEnvironmentVariable("MERCHORA_REVIEW_OWNED") != "1" || settings.Host != "127.0.0.1" || settings.Database != "admin_disposable" ||
            settings.Username != "postgres" || settings.IncludeErrorDetail || settings.LogParameters || settings.SearchPath is not null) throw new InvalidOperationException("Owned fixture required.");
        schema = "review_it_" + id; settings.Pooling = false;
        await using (var connection = new NpgsqlConnection(settings.ConnectionString))
        {
            await connection.OpenAsync(); await using var create = new NpgsqlCommand($"CREATE SCHEMA \"{schema}\"", connection); await create.ExecuteNonQueryAsync();
        }
        settings.SearchPath = schema; owner = settings.ConnectionString;
        await using (var db = Owner())
        {
            await db.Database.MigrateAsync(); await db.Database.MigrateAsync();
            var profile = new UserProfile(PublicIssuer, "fixture-owner", Now); seller = new(profile.Id, Now); tenant = new(seller.Id, "Fixture", Now);
            review = new() { Id = Guid.NewGuid(), SellerId = seller.Id, SubmitterProfileId = profile.Id, Eligible = true, ReviewCompleted = true };
            var store = new Store(tenant.Id, "Fixture", "fixture-store", Now);
            db.AddRange(profile, seller, tenant, new TenantMember(tenant.Id, profile.Id, Now), store, review,
                new StoreConfiguration { TenantId = tenant.Id, StoreId = store.Id, BusinessCountry = "SG", DefaultCurrency = "SGD", PreferredLanguage = "en",
                    Revision = 1, UpdatedAt = Now, DeliveryPolicy = "private-fixture-policy" },
                new VerificationReviewerGrant { Issuer = Issuer, Subject = "legacy", Active = true, Revision = 1, Permissions = 15 },
                new VerificationReviewerConflict { Issuer = Issuer, Subject = "legacy", Active = true, CoverageReviewed = true, Revision = 1,
                    ReviewedByIssuer = Issuer, ReviewedBySubject = "fixture-peer", ReviewedAt = Now });
            await db.SaveChangesAsync();
        }
        await SeedReview();
        await ProvisionReviewRoles();
        baseline = await BusinessSnapshot();
    }

    private async Task ProvisionReviewRoles()
    {
        // Keep one owner connection for this fixture's role census. Runtime roles still connect independently.
        await using var connection = new NpgsqlConnection(owner);
        await connection.OpenAsync();
        foreach (var kind in Enum.GetValues<ReviewStorageRole>())
        {
            var role = "review_" + kind.ToString().ToLowerInvariant() + "_" + id; roles.Add(role);
            var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            await using var create = new NpgsqlCommand($"CREATE ROLE \"{role}\" LOGIN NOINHERIT PASSWORD '{password}'", connection);
            await create.ExecuteNonQueryAsync();
            await ReviewPersistencePrivileges.GrantAsync(connection, schema, role, kind);
            sources[kind] = new NpgsqlConnectionStringBuilder(owner) { Username = role, Password = password }.ConnectionString;
        }
    }

    private async Task SeedReview()
    {
        await using var db = Owner();
        db.Add(new ReviewPolicyRow { Id = policy.Id, ScopeId = policy.ScopeId, Version = policy.Version, Digest = policy.Digest, Payload = ReviewSnapshotCodec.Policy(policy) });
        var selection = Selection(policy);
        db.Add(new ReviewScopeRow { ScopeId = policy.ScopeId, PolicyId = policy.Id, Revision = selection.Revision, State = (int)selection.State,
            ValidFrom = selection.ValidFrom, ValidUntil = selection.ValidUntil });
        foreach (var authority in new[] { completer, decider, proposer, peer })
        {
            db.Add(new ReviewEnrollmentRow { Id = authority.EnrollmentId, ScopeId = G(1), Issuer = authority.Actor.Issuer, Subject = authority.Actor.Subject,
                Generation = authority.Generation, Revision = authority.LifecycleRevision, State = (int)authority.State,
                Payload = ReviewSnapshotCodec.Write(new ReviewerEnrollment(authority.EnrollmentId, 1, authority.Actor, authority.HumanReference, G(1), authority.State,
                    authority.LifecycleRevision, proposer.Actor, proposer.HumanReference, Now.AddMinutes(-1), null, null)) });
            db.Add(Row(authority));
        }
        candidate = new(G(70), 1, Identity("fixture-candidate"), G(62), G(1), ReviewerEnrollmentState.Requested, 0, proposer.Actor, proposer.HumanReference, null, null, null);
        db.Add(new ReviewEnrollmentRow { Id = candidate.Id, ScopeId = G(1), Issuer = candidate.Actor.Issuer, Subject = candidate.Actor.Subject,
            Generation = 1, State = 0, Revision = 0, Payload = ReviewSnapshotCodec.Write(candidate) });
        db.Add(Row(Authority(candidate.Actor.Subject, 62) with { EnrollmentId = candidate.Id, State = candidate.State, Active = false, LifecycleRevision = 0 }));
        db.Add(new ReviewInputRow { CaseId = review.Id, SellerId = seller.Id, ScopeId = G(1), Revision = 0, Payload = ReviewSnapshotCodec.Write(new[] { Evidence() }) });
        await db.SaveChangesAsync();
    }
    private static ReviewAuthorityRow Row(ReviewAuthority a) => new() { ScopeId = a.ScopeId, Issuer = a.Actor.Issuer, Subject = a.Actor.Subject,
        EnrollmentId = a.EnrollmentId, Generation = a.Generation, State = (int)a.State, Active = a.Active, LifecycleRevision = a.LifecycleRevision, GrantPayload = ReviewSnapshotCodec.Authority(a) };
    private async Task<ReviewInputBundle> Input()
    {
        await using var db = Owner(); var s = await db.SellerProfiles.SingleAsync(x => x.Id == seller.Id); var r = await db.Set<ReviewInputRow>().SingleAsync(x => x.CaseId == review.Id);
        return new(G(1), new(s.Id, review.Id, tenant.Id, seller.UserProfileId, review.SubmitterProfileId, s.VerificationStatus, s.VerificationRevision, true, false),
            r.Revision, ReviewSnapshotCodec.Read<ReviewEvidenceReference[]>(r.Payload));
    }
    private async Task<ReviewCompletionRequest> Request(Guid? operation = null, Guid? completion = null)
    {
        var input = await Input(); return new(operation ?? Guid.NewGuid(), completion ?? Guid.NewGuid(), input.Binding(policy, Selection(policy)),
            [new ReviewFinding("fixture_identity", ReviewFindingOutcome.Satisfied, G(3))]);
    }
    private async Task SetGrant(ReviewAuthority value)
    {
        await using var db = Owner(); var row = await db.Set<ReviewAuthorityRow>().SingleAsync(x => x.ScopeId == value.ScopeId && x.Issuer == value.Actor.Issuer && x.Subject == value.Actor.Subject);
        row.GrantPayload = ReviewSnapshotCodec.Authority(value); row.Active = value.Active; row.State = (int)value.State; row.LifecycleRevision = value.LifecycleRevision;
        var enrollment = await db.Set<ReviewEnrollmentRow>().SingleAsync(x => x.Id == row.EnrollmentId);
        enrollment.State = row.State; enrollment.Revision = row.LifecycleRevision;
        enrollment.Payload = ReviewSnapshotCodec.Write(ReviewSnapshotCodec.Read<ReviewerEnrollment>(enrollment.Payload) with { State = value.State, Revision = value.LifecycleRevision });
        await db.SaveChangesAsync();
    }
    private async Task Effects(int operations, int audits, int completions, long inputRevision = 0)
    {
        await using var db = Owner(); Assert.Equal(operations, await db.Set<ReviewOperationRow>().CountAsync()); Assert.Equal(audits, await db.Set<ReviewAuditRow>().CountAsync());
        Assert.Equal(completions, await db.Set<ReviewCompletionRow>().CountAsync()); Assert.Equal(inputRevision, (await db.Set<ReviewInputRow>().SingleAsync()).Revision);
        Assert.Equal(baseline, await BusinessSnapshot());
    }
    private async Task<string> BusinessSnapshot()
    {
        await using var connection = new NpgsqlConnection(owner); await connection.OpenAsync(); var values = new List<string>();
        foreach (var table in new[] { "UserProfiles", "SellerProfiles", "Tenants", "TenantMembers", "Stores", "StoreMembers", "StoreMemberships", "StoreConfigurations",
            "SellerVerificationCases", "SellerVerificationEvents", "VerificationReviewerGrants", "VerificationReviewerConflicts" })
        {
            var projection = table == "SellerProfiles" ? "to_jsonb(t)-'ReviewLockMarker'" : "to_jsonb(t)";
            await using var query = new NpgsqlCommand($"SELECT COALESCE(jsonb_agg(v ORDER BY v::text),'[]'::jsonb)::text FROM (SELECT {projection} AS v FROM \"{table}\" t) rows", connection);
            values.Add((string)(await query.ExecuteScalarAsync())!);
        }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', values))));
    }
    public async Task DisposeAsync()
    {
        await CloseSecurityApiAsync();
        if (owner.Length == 0) return;
        if (schema != "review_it_" + id || roles.Any(r => !r.EndsWith("_" + id, StringComparison.Ordinal))) throw new InvalidOperationException("Fixture ownership mismatch.");
        // One owner connection for teardown. Keep every reviewed runtime profile unpooled.
        await using var cleanup = new NpgsqlConnection(owner);
        await cleanup.OpenAsync();
        await using var drop = new NpgsqlCommand($"DROP SCHEMA \"{schema}\" CASCADE", cleanup);
        await drop.ExecuteNonQueryAsync();
        foreach (var role in roles)
        {
            await using var retire = new NpgsqlCommand($"DROP ROLE \"{role}\"", cleanup);
            await retire.ExecuteNonQueryAsync();
        }
    }

    [ReviewPersistenceDatabaseFact]
    public async Task CompletionAndReplayHaveExactEffects()
    {
        var request = await Request(); var store = Store(ReviewStorageRole.Completion);
        var first = await store.CompleteAsync(request, Caller()); Assert.True(first.Succeeded); Assert.False(first.Replayed);
        var reader = Store(ReviewStorageRole.Reader);
        Assert.Equal(first.Receipt, (await reader.ReceiptAsync(request.OperationId, review.Id, Caller())).Receipt);
        Assert.Equal(ReviewPersistenceError.Denied, (await reader.ReceiptAsync(request.OperationId, review.Id, Caller(decider))).Error);
        Assert.Equal(ReviewPersistenceError.Denied, (await reader.ReceiptAsync(request.OperationId, G(99), Caller())).Error);
        var inspected = await Store(ReviewStorageRole.Reader).InspectAsync(review.Id, request.CompletionId, request.Expected, Caller(decider), "fixture_approve");
        Assert.Equal(ReviewCompletionState.Effective, inspected.State); Assert.Null(inspected.ApprovalError);
        await SetGrant(completer with { Capabilities = ReviewCapability.Read, GrantRevision = 4 });
        var replay = await store.CompleteAsync(request, Caller(signed: ReviewCapability.Read)); Assert.True(replay.Replayed); Assert.Equal(first.Receipt, replay.Receipt);
        Assert.Equal(first.Receipt, (await reader.ReceiptAsync(request.OperationId, review.Id, Caller(signed: ReviewCapability.Read))).Receipt);
        Assert.Equal(ReviewPersistenceError.Denied, (await store.CompleteAsync(await Request(), Caller())).Error);
        await Effects(1, 1, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task InputProjectionCompareAndSwapInvalidatesCompletion()
    {
        var request = await Request(); Assert.True((await Store(ReviewStorageRole.Completion).CompleteAsync(request, Caller())).Succeeded);
        var input = Store(ReviewStorageRole.Input); var evidence = new[] { Evidence() with { Digest = new('b', 64) } };
        var responses = await Task.WhenAll(input.ReplaceInputsAsync(Guid.NewGuid(), review.Id, 0, 0, evidence), input.ReplaceInputsAsync(Guid.NewGuid(), review.Id, 0, 0, evidence));
        Assert.Single(responses, x => x.Succeeded); Assert.Single(responses, x => x.Error == ReviewPersistenceError.Conflict);
        var inspected = await Store(ReviewStorageRole.Reader).InspectAsync(review.Id, request.CompletionId, request.Expected, Caller(decider), "fixture_approve");
        Assert.Equal(ReviewCompletionState.Stale, inspected.State); Assert.NotNull(inspected.ApprovalError); await Effects(2, 2, 1, 1);
        // Force only generated fixture counters to prove actual bigint storage/receipt bounds without JS coercion.
        const long large = 9007199254740993;
        await using (var db = Owner()) await db.Set<ReviewInputRow>().ExecuteUpdateAsync(x => x.SetProperty(r => r.Revision, large));
        var aboveDouble = await input.ReplaceInputsAsync(Guid.NewGuid(), review.Id, 0, large, evidence);
        Assert.Equal(large + 1, aboveDouble.Receipt!.Revision);
        await using (var db = Owner()) await db.Set<ReviewInputRow>().ExecuteUpdateAsync(x => x.SetProperty(r => r.Revision, long.MaxValue - 1));
        Assert.Equal(long.MaxValue, (await input.ReplaceInputsAsync(Guid.NewGuid(), review.Id, 0, long.MaxValue - 1, evidence)).Receipt!.Revision);
        Assert.Equal(ReviewPersistenceError.Invalid, (await input.ReplaceInputsAsync(Guid.NewGuid(), review.Id, 0, long.MaxValue, evidence)).Error);
        await Effects(4, 4, 1, long.MaxValue);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task ConcurrentExactReplayHasOneCompletionAndAudit()
    {
        var request = await Request(); var store = Store(ReviewStorageRole.Completion);
        var values = await Task.WhenAll(store.CompleteAsync(request, Caller()), store.CompleteAsync(request, Caller()));
        Assert.All(values, x => Assert.True(x.Succeeded)); Assert.Single(values, x => x.Replayed); Assert.Equal(values[0].Receipt, values[1].Receipt);
        var changed = new ReviewCompletionRequest(request.OperationId, Guid.NewGuid(), request.Expected, request.Findings);
        Assert.Equal(ReviewPersistenceError.OperationConflict, (await store.CompleteAsync(changed, Caller())).Error);
        Assert.Equal(ReviewPersistenceError.OperationConflict, (await Store(ReviewStorageRole.Input).ReplaceInputsAsync(request.OperationId, review.Id, 0, 0, [Evidence()])).Error);
        await Effects(1, 1, 1);
    }

    private async Task<ReviewPersistenceResult> Transition(ReviewerLifecycleAction action)
    {
        await using var db = Owner(); var target = ReviewSnapshotCodec.Read<ReviewerEnrollment>((await db.Set<ReviewEnrollmentRow>().SingleAsync(x => x.Id == candidate.Id)).Payload);
        return await Store(ReviewStorageRole.Lifecycle).TransitionAsync(new(Guid.NewGuid(), target.Id, target.Revision, action, "fixture_lifecycle"),
            Caller(action == ReviewerLifecycleAction.Review ? peer : proposer), new(target.Actor, target.HumanReference, target.ScopeId, G(71), Now.AddMinutes(-2), Now.AddHours(1)),
            Auth(target.Actor, clock.GetUtcNow()));
    }
    private async Task Reviewed()
    {
        foreach (var action in new[] { ReviewerLifecycleAction.BindIdentity, ReviewerLifecycleAction.ValidateMfa, ReviewerLifecycleAction.Review })
            Assert.True((await Transition(action)).Succeeded);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task LifecycleProgressionDisablesAuthorityAtomically()
    {
        var candidateAuthority = Authority(candidate.Actor.Subject, 62) with { EnrollmentId = candidate.Id };
        Assert.Equal(ReviewPersistenceError.Denied, (await Store(ReviewStorageRole.Completion).CompleteAsync(await Request(), Caller(candidateAuthority))).Error);
        await Reviewed(); Assert.True((await Transition(ReviewerLifecycleAction.Activate)).Succeeded);
        var completion = await Request(); Assert.True((await Store(ReviewStorageRole.Completion).CompleteAsync(completion, Caller(candidateAuthority))).Succeeded);
        Assert.True((await Transition(ReviewerLifecycleAction.Suspend)).Succeeded);
        Assert.Equal(ReviewPersistenceError.Denied, (await Store(ReviewStorageRole.Completion).CompleteAsync(completion, Caller(candidateAuthority))).Error);
        var inspected = await Store(ReviewStorageRole.Reader).InspectAsync(review.Id, completion.CompletionId, completion.Expected, Caller(decider), "fixture_approve");
        Assert.Equal(ReviewCompletionState.Stale, inspected.State);
        Assert.True((await Transition(ReviewerLifecycleAction.Revoke)).Succeeded);
        await using var db = Owner(); var row = await db.Set<ReviewAuthorityRow>().SingleAsync(x => x.Subject == candidate.Actor.Subject);
        Assert.False(row.Active); Assert.Equal((int)ReviewerEnrollmentState.Revoked, row.State); Assert.Equal(6, row.LifecycleRevision);
        var audits = await db.Set<ReviewAuditRow>().ToListAsync(); Assert.Equal(7, audits.Count); Assert.All(audits, a => Assert.DoesNotContain("access_token", a.Payload));
        Assert.Contains(audits, a => a.Payload.Contains("ProvenanceId", StringComparison.Ordinal));
        Assert.Contains(audits, a => a.Payload.Contains("actorGrantRevision", StringComparison.Ordinal) && a.Payload.Contains(VerificationDecisionPolicy.RequiredAssurance, StringComparison.Ordinal));
        await Effects(7, 7, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task IndependentReviewPinsGrantAndOperatorGenerations()
    {
        await Reviewed(); var target = Authority(candidate.Actor.Subject, 62) with { EnrollmentId = candidate.Id, LifecycleRevision = 3,
            State = ReviewerEnrollmentState.IndependentlyReviewed, Active = false, GrantRevision = 4 };
        await SetGrant(target); Assert.Equal(ReviewPersistenceError.Conflict, (await Transition(ReviewerLifecycleAction.Activate)).Error);
        target = target with { GrantRevision = 3 }; await SetGrant(target);
        await SetGrant(peer with { Active = false, State = ReviewerEnrollmentState.Suspended, LifecycleRevision = 5 });
        Assert.Equal(ReviewPersistenceError.Conflict, (await Transition(ReviewerLifecycleAction.Activate)).Error);
        await SetGrant(peer); target = target with { ValidUntil = Now }; await SetGrant(target);
        await using (var db = Owner())
        {
            // Even corrupt owner-supplied approval metadata cannot activate an expired prospective grant.
            var row = await db.Set<ReviewEnrollmentRow>().SingleAsync(x => x.Id == candidate.Id);
            var stored = await db.Set<ReviewAuthorityRow>().SingleAsync(x => x.Subject == target.Actor.Subject);
            row.TargetGrantDigest = ReviewSnapshotCodec.Digest(stored.GrantPayload); await db.SaveChangesAsync();
        }
        Assert.Equal(ReviewPersistenceError.Denied, (await Transition(ReviewerLifecycleAction.Activate)).Error); await Effects(3, 3, 0);
    }

    private async Task WaitForLock(ReviewStorageRole role)
    {
        var name = new NpgsqlConnectionStringBuilder(sources[role]).Username;
        for (var attempt = 0; attempt < 100; attempt++)
        {
            await using var connection = new NpgsqlConnection(owner); await connection.OpenAsync();
            await using var query = new NpgsqlCommand("SELECT EXISTS(SELECT 1 FROM pg_stat_activity WHERE usename=@name AND wait_event_type='Lock')", connection);
            query.Parameters.AddWithValue("name", name!); if (await query.ExecuteScalarAsync() is true) return;
            await Task.Delay(10);
        }
        throw new InvalidOperationException("Expected owned lock wait.");
    }
    private async Task<NpgsqlConnection> Hold(string sql)
    {
        var connection = new NpgsqlConnection(owner); await connection.OpenAsync(); await using var command = new NpgsqlCommand("BEGIN; " + sql, connection); await command.ExecuteNonQueryAsync(); return connection;
    }
    private static async Task End(NpgsqlConnection connection) { await using var command = new NpgsqlCommand("COMMIT", connection); await command.ExecuteNonQueryAsync(); }

    [ReviewPersistenceDatabaseFact]
    public async Task RevocationAndAuthenticationExpiryAfterWaitDenyCompletion()
    {
        var request = await Request();
        await using (var blocker = await Hold($"UPDATE \"ReviewAuthorities\" SET \"Active\"=false WHERE \"Subject\"='{completer.Actor.Subject}'"))
        {
            var work = Store(ReviewStorageRole.Completion).CompleteAsync(request, Caller()); await WaitForLock(ReviewStorageRole.Completion); await End(blocker);
            Assert.Equal(ReviewPersistenceError.Denied, (await work).Error);
        }
        await SetGrant(completer);
        await using (var blocker = await Hold("SELECT * FROM \"ReviewScopes\" FOR UPDATE"))
        {
            var work = Store(ReviewStorageRole.Completion).CompleteAsync(request, Caller()); await WaitForLock(ReviewStorageRole.Completion);
            clock.Set(Now.AddMinutes(6)); await End(blocker); Assert.Equal(ReviewPersistenceError.Denied, (await work).Error);
        }
        await Effects(0, 0, 0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task AuditAndStateFailuresRollBackAllEffects()
    {
        await Sql("CREATE FUNCTION fail_review_audit() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'fixture'; END $$; CREATE TRIGGER fail_review_audit BEFORE INSERT ON \"ReviewAudit\" FOR EACH ROW EXECUTE FUNCTION fail_review_audit(); REVOKE ALL ON FUNCTION fail_review_audit() FROM PUBLIC");
        Assert.Equal(ReviewPersistenceError.Unavailable, (await Store(ReviewStorageRole.Completion).CompleteAsync(await Request(), Caller())).Error);
        Assert.Equal(ReviewPersistenceError.Unavailable, (await Store(ReviewStorageRole.Input).ReplaceInputsAsync(Guid.NewGuid(), review.Id, 0, 0, [Evidence()])).Error);
        Assert.Equal(ReviewPersistenceError.Unavailable, (await Transition(ReviewerLifecycleAction.BindIdentity)).Error); await Effects(0, 0, 0);
        await Sql("DROP TRIGGER fail_review_audit ON \"ReviewAudit\"; DROP FUNCTION fail_review_audit(); CREATE FUNCTION fail_review_state() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'fixture'; END $$; CREATE TRIGGER fail_review_state BEFORE UPDATE ON \"ReviewEnrollments\" FOR EACH ROW EXECUTE FUNCTION fail_review_state(); REVOKE ALL ON FUNCTION fail_review_state() FROM PUBLIC");
        Assert.Equal(ReviewPersistenceError.Unavailable, (await Transition(ReviewerLifecycleAction.BindIdentity)).Error); await Effects(0, 0, 0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task LockTimeoutCancellationAndExactRetryRemainSafe()
    {
        var request = await Request(); var store = Store(ReviewStorageRole.Completion);
        await using (var blocker = await Hold("SELECT * FROM \"ReviewInputs\" FOR UPDATE"))
        {
            Assert.Equal(ReviewPersistenceError.Unavailable, (await store.CompleteAsync(request, Caller())).Error);
            using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(150));
            Assert.Equal(ReviewPersistenceError.Unavailable, (await store.CompleteAsync(request, Caller(), cancel.Token)).Error); await Effects(0, 0, 0);
            await End(blocker);
        }
        Assert.True((await store.CompleteAsync(request, Caller())).Succeeded); await Effects(1, 1, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task NarrowRuntimeRolesDenyAuthorityBusinessAndAuditTampering()
    {
        foreach (var kind in Enum.GetValues<ReviewStorageRole>())
        {
            await using var connection = new NpgsqlConnection(sources[kind]); await connection.OpenAsync();
            await ReviewPersistencePrivileges.ValidateAsync(connection, schema, kind);
            await using (var current = new NpgsqlCommand("SELECT current_user", connection))
                Assert.Equal(new NpgsqlConnectionStringBuilder(sources[kind]).Username, await current.ExecuteScalarAsync());
            foreach (var sql in new[] { "SELECT * FROM \"UserProfiles\"", "SELECT * FROM \"StoreConfigurations\"", "SELECT * FROM \"ReviewAudit\"",
                "UPDATE \"ReviewPolicies\" SET \"Payload\"='{}'", "UPDATE \"ReviewAuthorities\" SET \"GrantPayload\"='{}'", "DELETE FROM \"ReviewOperations\"",
                "UPDATE \"ReviewAudit\" SET \"Payload\"='{}'", "UPDATE \"SellerProfiles\" SET \"VerificationStatus\"=1", "CREATE TABLE escape(id int)", "SELECT \"ReserveReviewOperation\"()" })
            {
                // Decision now owns these two status columns; its managed-case atomicity is tested separately.
                if ((kind is ReviewStorageRole.Decision or ReviewStorageRole.ManagedDecision) && sql == "UPDATE \"SellerProfiles\" SET \"VerificationStatus\"=1") continue;
                await using var command = new NpgsqlCommand(sql, connection);
                var error = await Assert.ThrowsAsync<PostgresException>(async () => await command.ExecuteNonQueryAsync()); Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
            }
        }
        Assert.Throws<ArgumentException>(() => new PostgresReviewStore(owner, ReviewStorageRole.Completion, G(1), Trust(), TimeSpan.FromMinutes(20), clock));
        var reserved = Guid.NewGuid();
        await using (var db = Owner())
        {
            db.Add(new ReviewOperationRow { OperationId = reserved, EventId = Guid.NewGuid(), Kind = 1, ScopeId = G(1), TargetId = review.Id,
                Issuer = completer.Actor.Issuer, Subject = completer.Actor.Subject, BindingDigest = new('a', 64), RecordedAt = Now });
            await db.SaveChangesAsync();
        }
        await using (var writer = new NpgsqlConnection(sources[ReviewStorageRole.Completion]))
        {
            await writer.OpenAsync(); await using var forge = new NpgsqlCommand("INSERT INTO \"ReviewAudit\" (\"EventId\",\"OperationId\",\"Payload\") VALUES (@event,@op,'{}')", writer);
            forge.Parameters.AddWithValue("event", Guid.NewGuid()); forge.Parameters.AddWithValue("op", reserved);
            Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, (await Assert.ThrowsAsync<PostgresException>(async () => await forge.ExecuteNonQueryAsync())).SqlState);
        }
        await using (var db = Owner()) await db.Set<ReviewOperationRow>().Where(x => x.OperationId == reserved).ExecuteDeleteAsync();
        var name = new NpgsqlConnectionStringBuilder(sources[ReviewStorageRole.Completion]).Username;
        await Sql($"GRANT SELECT ON \"ReviewAudit\" TO \"{name}\"");
        await using var extra = new NpgsqlConnection(sources[ReviewStorageRole.Completion]); await extra.OpenAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => ReviewPersistencePrivileges.ValidateAsync(extra, schema, ReviewStorageRole.Completion)); await Effects(0, 0, 0);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task MigrationReservationAndLegacyTriggerPreserveOriginalDecisions()
    {
        await using (var db = Owner()) await db.GetService<IMigrator>().MigrateAsync("20261215102004_SellerVerificationPersistence");
        var legacyRole = "review_legacy_" + id; roles.Add(legacyRole); var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        await Sql($"CREATE ROLE \"{legacyRole}\" LOGIN NOINHERIT PASSWORD '{password}'");
        await using (var connection = new NpgsqlConnection(owner)) { await connection.OpenAsync(); await VerificationRuntimePrivileges.GrantAsync(connection, schema, legacyRole); }
        var legacy = new NpgsqlConnectionStringBuilder(owner) { Username = legacyRole, Password = password }.ConnectionString;
        var adapter = new PostgresVerificationDecisions(new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql(legacy).Options,
            new(Issuer, PublicIssuer, "fixture-api", "fixture-web", new([new VerificationReasonRule("fixture_approve", VerificationCommand.Approve), new("fixture_suspend", VerificationCommand.Suspend)])), clock);
        // Current legacy EF queries remain compatible with the pre-slice schema: lock marker is SQL-only.
        var operation = Guid.NewGuid(); var auth = Auth(Identity("legacy")) with { ClientPermissions = (VerificationPermission)15 };
        Assert.Null((await adapter.DecideAsync(new(operation, seller.Id, review.Id, 0, VerificationCommand.Approve, "fixture_approve"), auth)).Error);
        var preservedBusiness = await BusinessSnapshot();
        await using (var db = Owner()) { await db.Database.MigrateAsync(); await db.Database.MigrateAsync(); }
        await SeedReview(); baseline = await BusinessSnapshot(); Assert.Equal(preservedBusiness, baseline);
        await Sql($"GRANT SELECT ON \"ReviewV2ManagedCases\" TO \"{legacyRole}\""); // Recreated fence OID, explicit fixture-owner provisioning.
        // Drop/recreate changes object OIDs. Explicit fixture-owner reprovisioning is required; no runtime repair.
        foreach (var (kind, source) in sources)
        {
            var name = new NpgsqlConnectionStringBuilder(source).Username!;
            Assert.Equal("review_" + kind.ToString().ToLowerInvariant() + "_" + id, name);
            await Sql($"DROP OWNED BY \"{name}\""); // Verified generated non-owner role: revoke only its disposable grants.
            await using var connection = new NpgsqlConnection(owner); await connection.OpenAsync();
            await ReviewPersistencePrivileges.GrantAsync(connection, schema, name, kind);
        }
        await using (var db = Owner()) Assert.Equal(0, (await db.Set<ReviewOperationRow>().SingleAsync()).Kind);
        Assert.Equal(ReviewPersistenceError.OperationConflict, (await Store(ReviewStorageRole.Input).ReplaceInputsAsync(operation, review.Id, 1, 0, [Evidence()])).Error);
        var reservedInput = Guid.NewGuid();
        Assert.True((await Store(ReviewStorageRole.Input).ReplaceInputsAsync(reservedInput, review.Id, 1, 0, [Evidence()])).Succeeded);
        await Assert.ThrowsAsync<DbUpdateException>(() => adapter.DecideAsync(new(reservedInput, seller.Id, review.Id, 1, VerificationCommand.Suspend, "fixture_suspend"), auth));
        Assert.Equal(baseline, await BusinessSnapshot()); // Trigger collision rolls back the legacy status update and event.
        Assert.Null((await adapter.DecideAsync(new(Guid.NewGuid(), seller.Id, review.Id, 1, VerificationCommand.Suspend, "fixture_suspend"), auth)).Error);
        await using (var db = Owner()) { Assert.Equal(3, await db.Set<ReviewOperationRow>().CountAsync()); Assert.Single(await db.Set<ReviewAuditRow>().ToListAsync());
            Assert.Equal(SellerVerificationStatus.Suspended, (await db.SellerProfiles.SingleAsync()).VerificationStatus); }
        // The only status changes in this case are the two explicitly tested legacy fixture decisions.
    }

    [ReviewPersistenceDatabaseFact]
    public async Task HiddenForeignBindingsAndRetiredPolicyDenyNewWorkButPreserveReplay()
    {
        var request = await Request(); var store = Store(ReviewStorageRole.Completion); var first = await store.CompleteAsync(request, Caller()); Assert.True(first.Succeeded);
        Assert.Equal(ReviewPersistenceError.OperationConflict, (await store.CompleteAsync(request, Caller(decider))).Error);
        var foreign = new ReviewCompletionRequest(Guid.NewGuid(), Guid.NewGuid(), request.Expected with { TenantId = G(99) }, request.Findings);
        Assert.Equal(ReviewPersistenceError.Conflict, (await store.CompleteAsync(foreign, Caller())).Error);
        await Sql("UPDATE \"ReviewScopes\" SET \"State\"=3,\"Revision\"=\"Revision\"+1");
        Assert.True((await store.CompleteAsync(request, Caller())).Replayed);
        Assert.True((await Store(ReviewStorageRole.Reader).ReceiptAsync(request.OperationId, review.Id, Caller())).Succeeded);
        Assert.Equal(ReviewPersistenceError.Conflict, (await store.CompleteAsync(await Request(), Caller())).Error);
        await SetGrant(completer with { Conflicts = Conflicts(completer.Actor, profiles: [seller.UserProfileId]) });
        Assert.Equal(ReviewPersistenceError.Denied, (await store.CompleteAsync(request, Caller())).Error); await Effects(1, 1, 1);
    }

    [ReviewPersistenceDatabaseFact]
    public async Task PolicyAndInputLockSerializationRejectsStaleCompletion()
    {
        var request = await Request();
        await using (var blocker = await Hold("UPDATE \"ReviewScopes\" SET \"State\"=3,\"Revision\"=\"Revision\"+1"))
        {
            var work = Store(ReviewStorageRole.Completion).CompleteAsync(request, Caller()); await WaitForLock(ReviewStorageRole.Completion); await End(blocker);
            Assert.Equal(ReviewPersistenceError.Conflict, (await work).Error);
        }
        await Sql("UPDATE \"ReviewScopes\" SET \"State\"=2,\"Revision\"=8");
        await using (var blocker = await Hold("UPDATE \"ReviewInputs\" SET \"Revision\"=1"))
        {
            var work = Store(ReviewStorageRole.Completion).CompleteAsync(request, Caller()); await WaitForLock(ReviewStorageRole.Completion); await End(blocker);
            Assert.Equal(ReviewPersistenceError.Conflict, (await work).Error);
        }
        await Effects(0, 0, 0, 1);
    }
}
