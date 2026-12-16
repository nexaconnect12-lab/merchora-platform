using System.Security.Cryptography;
using Merchora.Application;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;

namespace Merchora.Tests.Live;

public sealed class VerificationDatabaseFactAttribute : FactAttribute
{
    public VerificationDatabaseFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("MERCHORA_VERIFICATION_DATABASE") is null)
            Skip = "Run scripts/test-verification-database.mjs with Docker for a disposable PostgreSQL gate.";
    }
}

// Each test owns a unique schema and non-owner role in the runner's NEW disposable container.
// This fixture intentionally cannot attach to a shared Merchora database.
[Trait("Category", "Live")]
public sealed class VerificationDatabaseTests : IAsyncLifetime
{
    private const string Admin = "https://identity.test/realms/admin", Public = "https://identity.test/realms/public";
    private readonly string suffix = Guid.NewGuid().ToString("N");
    private string schema = "", role = "", ownerConnection = "";
    private bool schemaCreated, roleCreated;
    private DbContextOptions<PlatformDbContext> ownerOptions = null!, runtimeOptions = null!;
    private readonly IdentityKey actor = new(Admin, "reviewer");
    private SellerProfile seller = null!;
    private Tenant tenant = null!;
    private SellerVerificationCase review = null!;
    private PostgresVerificationDecisions adapter = null!;
    private DateTimeOffset Now => DateTimeOffset.UtcNow;
    private static VerificationReasonCatalog Reasons => new(Enum.GetValues<VerificationCommand>()
        .Select(x => new VerificationReasonRule("fixture_" + x.ToString().ToLowerInvariant(), x)));
    private static VerificationDecisionPolicy Policy => new(Admin, Public, "admin-api", "admin-web", Reasons);
    private VerificationAuthentication Authentication(IdentityKey? identity = null) => new(identity ?? actor, "admin-api", "admin-web",
        VerificationDecisionPolicy.RequiredAssurance, Now.AddMinutes(-1), Now.AddMinutes(-1), Now.AddMinutes(3), true, true,
        VerificationPermission.Read | VerificationPermission.Decide | VerificationPermission.Suspend | VerificationPermission.Reopen);
    private VerificationDecisionRequest Request(VerificationCommand command = VerificationCommand.Approve, long revision = 0, Guid? operation = null)
        => new(operation ?? Guid.NewGuid(), seller.Id, review.Id, revision, command, "fixture_" + command.ToString().ToLowerInvariant());
    private PlatformDbContext Owner() => new(ownerOptions);

    public async Task InitializeAsync()
    {
        var source = Environment.GetEnvironmentVariable("MERCHORA_VERIFICATION_DATABASE");
        if (source is null) return;
        var settings = new NpgsqlConnectionStringBuilder(source);
        if (settings.Host != "127.0.0.1" || settings.Database != "verification_disposable" || settings.Username != "postgres" ||
            settings.IncludeErrorDetail || settings.LogParameters || Environment.GetEnvironmentVariable("MERCHORA_VERIFICATION_OWNED") != "1")
            throw new InvalidOperationException("Only the explicit disposable PostgreSQL runner is supported.");
        schema = "verification_it_" + suffix; role = "verification_role_" + suffix;
        var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        ownerConnection = source;
        try
        {
            await Sql($"CREATE SCHEMA \"{schema}\"; CREATE ROLE \"{role}\" LOGIN NOINHERIT PASSWORD '{password}';");
            schemaCreated = roleCreated = true;
            settings.SearchPath = schema;
            ownerOptions = new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql(settings.ConnectionString).Options;
            await using (var db = Owner())
            {
                // Migrate an existing pre-slice seller, proving additive preservation, then repeat.
                var migrator = db.GetService<IMigrator>();
                await migrator.MigrateAsync("20261208073035_StoreConfiguration");
                var profile = new UserProfile(Public, "owner", Now);
                // Old schema has no revision column, so seed old shape explicitly.
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO "UserProfiles" ("Id","Issuer","Subject","CreatedAt") VALUES ({profile.Id},{profile.Issuer},{profile.Subject},{profile.CreatedAt})
                    """);
                seller = new SellerProfile(profile.Id, Now);
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO "SellerProfiles" ("Id","UserProfileId","VerificationStatus","CreatedAt") VALUES ({seller.Id},{profile.Id},{1},{Now})
                    """);
                await db.Database.MigrateAsync();
                await db.Database.MigrateAsync();
                Assert.Equal(SellerVerificationStatus.Verified, (await db.SellerProfiles.SingleAsync()).VerificationStatus);
                Assert.Equal(0, (await db.SellerProfiles.SingleAsync()).VerificationRevision);
                // Only disposable fixture setup resets its synthetic status for decision cases.
                await db.SellerProfiles.ExecuteUpdateAsync(s => s.SetProperty(x => x.VerificationStatus, SellerVerificationStatus.PendingVerification));
                tenant = new Tenant(seller.Id, "Fixture", Now);
                review = new() { Id = Guid.NewGuid(), SellerId = seller.Id, SubmitterProfileId = profile.Id, Eligible = true, ReviewCompleted = true };
                db.AddRange(tenant, new TenantMember(tenant.Id, profile.Id, Now), new Store(tenant.Id, "Fixture", "fixture-store", Now), review,
                    new VerificationReviewerGrant { Issuer = Admin, Subject = actor.Subject, Active = true, Revision = 3, Permissions = 15 },
                    new VerificationReviewerConflict { Issuer = Admin, Subject = actor.Subject, Active = true, CoverageReviewed = true,
                        Revision = 2, ReviewedAt = Now, ReviewedByIssuer = Admin, ReviewedBySubject = "peer" });
                await db.SaveChangesAsync();
            }
            await using (var connection = new NpgsqlConnection(source))
            {
                await connection.OpenAsync();
                await VerificationRuntimePrivileges.GrantAsync(connection, schema, role);
            }
            settings.Username = role; settings.Password = password; settings.Pooling = false;
            runtimeOptions = new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql(settings.ConnectionString).Options;
            adapter = new(runtimeOptions, Policy, TimeProvider.System);
        }
        catch { await DisposeAsync(); throw; }
    }

    public async Task DisposeAsync()
    {
        if (string.IsNullOrEmpty(ownerConnection)) return;
        // No enumeration, no arbitrary paths; identifiers are generated in this fixture only.
        if (schema != "verification_it_" + suffix || role != "verification_role_" + suffix)
            throw new InvalidOperationException("Fixture ownership mismatch.");
        if (schemaCreated) { await Sql($"DROP SCHEMA \"{schema}\" CASCADE"); schemaCreated = false; }
        if (roleCreated) { await Sql($"DROP ROLE \"{role}\""); roleCreated = false; }
    }

    private async Task Sql(string sql)
    {
        await using var connection = new NpgsqlConnection(ownerConnection);
        await connection.OpenAsync(); await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private async Task AssertEffects(long revision, int events, SellerVerificationStatus status, int businesses = 1)
    {
        await using var db = Owner();
        var actual = await db.SellerProfiles.SingleAsync(x => x.Id == seller.Id);
        Assert.Equal(revision, actual.VerificationRevision); Assert.Equal(status, actual.VerificationStatus);
        Assert.Equal(events, await db.Set<SellerVerificationEvent>().CountAsync());
        Assert.Equal(businesses, await db.UserProfiles.CountAsync()); Assert.Equal(businesses, await db.SellerProfiles.CountAsync());
        Assert.Equal(businesses, await db.Tenants.CountAsync()); Assert.Equal(businesses, await db.TenantMembers.CountAsync());
        Assert.Equal(businesses, await db.Stores.CountAsync());
        Assert.All(await db.Stores.ToListAsync(), s => Assert.Equal(StorePublicationStatus.Unpublished, s.PublicationStatus));
        Assert.All(await db.SellerProfiles.Where(x => x.Id != seller.Id).ToListAsync(), s =>
        { Assert.Equal(0, s.VerificationRevision); Assert.Equal(SellerVerificationStatus.PendingVerification, s.VerificationStatus); });
        Assert.Empty(await db.StoreMembers.ToListAsync()); Assert.Empty(await db.StoreConfigurations.ToListAsync());
        Assert.Empty(await db.StoreMemberships.ToListAsync());
    }

    [VerificationDatabaseFact]
    public async Task AllFiveEdgesAreAtomicAndReopeningRequiresFreshReview()
    {
        var first = await adapter.DecideAsync(Request(), Authentication()); Assert.Null(first.Error);
        Assert.NotNull(first.Receipt); await AssertEffects(1, 1, SellerVerificationStatus.Verified);
        Assert.Null((await adapter.DecideAsync(Request(VerificationCommand.Suspend, 1), Authentication())).Error);
        Assert.Null((await adapter.DecideAsync(Request(VerificationCommand.Reopen, 2), Authentication())).Error);
        Assert.Equal(VerificationPersistenceError.DecisionConflict, (await adapter.DecideAsync(Request(VerificationCommand.Approve, 3), Authentication())).Error);
        Assert.Null((await adapter.DecideAsync(Request(VerificationCommand.Reject, 3), Authentication())).Error);
        Assert.Null((await adapter.DecideAsync(Request(VerificationCommand.Reopen, 4), Authentication())).Error);
        await AssertEffects(5, 5, SellerVerificationStatus.PendingVerification);
        await using var db = Owner();
        await db.Set<SellerVerificationCase>().ExecuteUpdateAsync(x => x.SetProperty(c => c.ReviewedRevision, 5));
        Assert.Null((await adapter.DecideAsync(Request(VerificationCommand.Approve, 5), Authentication())).Error);
        await AssertEffects(6, 6, SellerVerificationStatus.Verified);
        var entries = await db.Set<SellerVerificationEvent>().OrderBy(x => x.NextRevision).ToListAsync();
        Assert.Equal(new long[] { 1, 2, 3, 4, 5, 6 }, entries.Select(x => x.NextRevision));
        Assert.All(entries, e => { Assert.Equal(actor.Issuer, e.ActorIssuer); Assert.Equal(actor.Subject, e.ActorSubject);
            Assert.Equal(3, e.GrantRevision); Assert.Equal(2, e.ConflictDeclarationRevision); Assert.Equal(tenant.Id, e.TenantId);
            Assert.Equal(VerificationDecisionPolicy.RequiredAssurance, e.Assurance); Assert.Equal(TimeSpan.Zero, e.DecidedAt.Offset); });
    }

    [VerificationDatabaseFact]
    public async Task ConcurrentExpectedRevisionHasOneWinnerAndConcurrentExactReplayHasOneEvent()
    {
        var results = await Task.WhenAll(adapter.DecideAsync(Request(), Authentication()), adapter.DecideAsync(Request(VerificationCommand.Reject), Authentication()));
        Assert.Single(results, x => x.Error is null);
        Assert.Equal(VerificationPersistenceError.RevisionConflict, Assert.Single(results, x => x.Error is not null).Error);
        var winner = results.Single(x => x.Error is null).Receipt!;
        await using var db = Owner(); var entry = await db.Set<SellerVerificationEvent>().SingleAsync();
        var exact = Request((VerificationCommand)entry.Command, 0, winner.OperationId);
        var retries = await Task.WhenAll(adapter.DecideAsync(exact, Authentication()), adapter.DecideAsync(exact, Authentication()));
        Assert.All(retries, x => { Assert.True(x.Replayed); Assert.Equal(winner, x.Receipt); });
        await AssertEffects(1, 1, entry.NextStatus);
        var next = Request(entry.NextStatus == SellerVerificationStatus.Verified ? VerificationCommand.Suspend : VerificationCommand.Reopen, 1);
        var duplicates = await Task.WhenAll(adapter.DecideAsync(next, Authentication()), adapter.DecideAsync(next, Authentication()));
        Assert.Single(duplicates, x => x.Replayed); Assert.All(duplicates, x => Assert.Null(x.Error));
        Assert.Equal(duplicates[0].Receipt, duplicates[1].Receipt);
        await AssertEffects(2, 2, entry.NextStatus == SellerVerificationStatus.Verified ? SellerVerificationStatus.Suspended : SellerVerificationStatus.PendingVerification);
    }

    [VerificationDatabaseFact]
    public async Task OperationBindingReadbackAndCurrentRevocationAreEnforced()
    {
        var request = Request(); var result = await adapter.DecideAsync(request, Authentication());
        foreach (var changed in new[] { request with { ReasonCode = "fixture_reject" }, request with { ExpectedRevision = 1 },
            request with { Command = VerificationCommand.Reject } })
            Assert.Equal(VerificationPersistenceError.OperationConflict, (await adapter.DecideAsync(changed, Authentication())).Error);
        await using var db = Owner();
        var otherActor = new IdentityKey(Admin, "other-reviewer");
        db.AddRange(new VerificationReviewerGrant { Issuer = Admin, Subject = otherActor.Subject, Active = true, Revision = 1, Permissions = 15 },
            new VerificationReviewerConflict { Issuer = Admin, Subject = otherActor.Subject, Active = true, CoverageReviewed = true, Revision = 1,
                ReviewedAt = Now, ReviewedByIssuer = Admin, ReviewedBySubject = "peer" });
        var profile = new UserProfile(Public, "other-owner", Now); var otherSeller = new SellerProfile(profile.Id, Now);
        var otherTenant = new Tenant(otherSeller.Id, "Other fixture", Now);
        var otherCase = new SellerVerificationCase { Id = Guid.NewGuid(), SellerId = otherSeller.Id, SubmitterProfileId = profile.Id,
            Eligible = true, ReviewCompleted = true };
        db.AddRange(profile, otherSeller, otherTenant, new TenantMember(otherTenant.Id, profile.Id, Now),
            new Store(otherTenant.Id, "Other fixture", "other-fixture-store", Now), otherCase);
        await db.SaveChangesAsync();
        Assert.Equal(VerificationPersistenceError.OperationConflict, (await adapter.DecideAsync(request, Authentication(otherActor))).Error);
        Assert.Equal(VerificationPersistenceError.OperationConflict, (await adapter.DecideAsync(request with { SellerId = otherSeller.Id, CaseId = otherCase.Id }, Authentication())).Error);
        await db.Set<VerificationReviewerGrant>().ExecuteUpdateAsync(x => x.SetProperty(g => g.Permissions, 1));
        var replay = await adapter.DecideAsync(request, Authentication() with { ClientPermissions = VerificationPermission.Read });
        Assert.True(replay.Replayed); Assert.Equal(result.Receipt, replay.Receipt);
        await db.Set<VerificationReviewerGrant>().ExecuteUpdateAsync(x => x.SetProperty(g => g.Active, false));
        Assert.Equal(VerificationPersistenceError.Denied, (await adapter.DecideAsync(request, Authentication())).Error);
        await AssertEffects(1, 1, SellerVerificationStatus.Verified, 2);
    }

    [VerificationDatabaseFact]
    public async Task WrongIssuerConflictsAndIneligibleCaseWriteNothing()
    {
        Assert.Equal(VerificationPersistenceError.Denied, (await adapter.DecideAsync(Request(), Authentication(new(Public, actor.Subject)))).Error);
        Assert.Equal(VerificationPersistenceError.Unavailable, (await adapter.DecideAsync(Request() with { CaseId = Guid.NewGuid() }, Authentication())).Error);
        await using var db = Owner();
        await db.Set<VerificationReviewerConflict>().ExecuteUpdateAsync(x => x.SetProperty(c => c.PublicProfileIds, new[] { seller.UserProfileId }));
        Assert.Equal(VerificationPersistenceError.Unavailable, (await adapter.DecideAsync(Request(), Authentication())).Error);
        await db.Set<VerificationReviewerConflict>().ExecuteUpdateAsync(x => x.SetProperty(c => c.PublicProfileIds, Array.Empty<Guid>()).SetProperty(c => c.RelatedSellerIds, new[] { seller.Id }));
        Assert.Equal(VerificationPersistenceError.Unavailable, (await adapter.DecideAsync(Request(), Authentication())).Error);
        await db.Set<VerificationReviewerConflict>().ExecuteUpdateAsync(x => x.SetProperty(c => c.RelatedSellerIds, Array.Empty<Guid>()));
        var submitter = new UserProfile(Public, "submitter", Now); db.Add(submitter); await db.SaveChangesAsync();
        await db.Set<SellerVerificationCase>().ExecuteUpdateAsync(x => x.SetProperty(c => c.SubmitterProfileId, submitter.Id));
        await db.Set<VerificationReviewerConflict>().ExecuteUpdateAsync(x => x.SetProperty(c => c.PublicProfileIds, new[] { submitter.Id }));
        Assert.Equal(VerificationPersistenceError.Unavailable, (await adapter.DecideAsync(Request(), Authentication())).Error);
        await db.Set<VerificationReviewerConflict>().ExecuteUpdateAsync(x => x.SetProperty(c => c.PublicProfileIds, Array.Empty<Guid>()));
        await db.Set<SellerVerificationCase>().ExecuteUpdateAsync(x => x.SetProperty(c => c.SubmitterProfileId, seller.UserProfileId));
        await db.UserProfiles.Where(x => x.Id == submitter.Id).ExecuteDeleteAsync();
        await db.Set<SellerVerificationCase>().ExecuteUpdateAsync(x => x.SetProperty(c => c.Eligible, false));
        Assert.Equal(VerificationPersistenceError.Unavailable, (await adapter.DecideAsync(Request(), Authentication())).Error);
        await AssertEffects(0, 0, SellerVerificationStatus.PendingVerification);
    }

    [VerificationDatabaseFact]
    public async Task AuditAndStateFailuresRollBackBothAndRuntimePrivilegesDenyMutation()
    {
        await using var db = Owner();
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"SellerVerificationEvents\" ADD CONSTRAINT \"fixture_failure\" CHECK (false)");
        await Assert.ThrowsAsync<DbUpdateException>(() => adapter.DecideAsync(Request(), Authentication()));
        await AssertEffects(0, 0, SellerVerificationStatus.PendingVerification);
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"SellerVerificationEvents\" DROP CONSTRAINT \"fixture_failure\"");
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"SellerProfiles\" ADD CONSTRAINT \"fixture_failure\" CHECK (\"VerificationStatus\" = 0)");
        await Assert.ThrowsAsync<PostgresException>(() => adapter.DecideAsync(Request(), Authentication()));
        await AssertEffects(0, 0, SellerVerificationStatus.PendingVerification);
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"SellerProfiles\" DROP CONSTRAINT \"fixture_failure\"");
        Assert.Null((await adapter.DecideAsync(Request(), Authentication())).Error);
        await using var runtime = new PlatformDbContext(runtimeOptions);
        foreach (var sql in new[] { "UPDATE \"SellerVerificationEvents\" SET \"ReasonCode\" = 'tamper'", "DELETE FROM \"SellerVerificationEvents\"",
            "TRUNCATE \"SellerVerificationEvents\"", "UPDATE \"VerificationReviewerGrants\" SET \"Active\" = false",
            "UPDATE \"VerificationReviewerConflicts\" SET \"CoverageReviewed\" = false", "UPDATE \"SellerVerificationCases\" SET \"ReviewCompleted\" = true",
            "UPDATE \"SellerProfiles\" SET \"UserProfileId\" = gen_random_uuid()", "SELECT * FROM \"UserProfiles\"", "SELECT * FROM \"StoreConfigurations\"",
            "CREATE ROLE forbidden",
            "CREATE TABLE \"forbidden\" (id int)", "CREATE TABLE public.\"forbidden\" (id int)" })
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => runtime.Database.ExecuteSqlRawAsync(sql));
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, error.SqlState);
        }
        await AssertEffects(1, 1, SellerVerificationStatus.Verified);
    }

    [VerificationDatabaseFact]
    public async Task GrantOrDeclarationRevokedWhileWaitingCannotAuthorizeDecision()
    {
        foreach (var table in new[] { "VerificationReviewerGrants", "VerificationReviewerConflicts" })
        {
            await using var db = Owner(); await using var transaction = await db.Database.BeginTransactionAsync();
            var revokeSql = table == "VerificationReviewerGrants" ? "UPDATE \"VerificationReviewerGrants\" SET \"Active\" = false" : "UPDATE \"VerificationReviewerConflicts\" SET \"Active\" = false";
            await db.Database.ExecuteSqlRawAsync(revokeSql);
            var pending = adapter.DecideAsync(Request(), Authentication());
            // Observe a real server-side lock wait, rather than assuming timing from a sleep.
            await WaitForLock(); await transaction.CommitAsync();
            Assert.Equal(VerificationPersistenceError.Denied, (await pending).Error);
            await AssertEffects(0, 0, SellerVerificationStatus.PendingVerification);
            var restoreSql = table == "VerificationReviewerGrants" ? "UPDATE \"VerificationReviewerGrants\" SET \"Active\" = true" : "UPDATE \"VerificationReviewerConflicts\" SET \"Active\" = true";
            await db.Database.ExecuteSqlRawAsync(restoreSql);
        }
        var clock = new AdjustableClock(Now);
        var timed = new PostgresVerificationDecisions(runtimeOptions, Policy, clock);
        await using var blocker = Owner(); await using var held = await blocker.Database.BeginTransactionAsync();
        await blocker.Database.ExecuteSqlRawAsync("UPDATE \"VerificationReviewerGrants\" SET \"LockMarker\" = true");
        var stale = timed.DecideAsync(Request(), Authentication());
        await WaitForLock(); clock.Advance(TimeSpan.FromMinutes(6)); await held.CommitAsync();
        Assert.Equal(VerificationPersistenceError.Denied, (await stale).Error);
        await AssertEffects(0, 0, SellerVerificationStatus.PendingVerification);
    }

    private async Task WaitForLock()
    {
        await using var connection = new NpgsqlConnection(ownerConnection); await connection.OpenAsync();
        for (var attempt = 0; attempt < 100; attempt++)
        {
            await using var command = new NpgsqlCommand("SELECT EXISTS (SELECT 1 FROM pg_stat_activity WHERE usename = @role AND wait_event_type = 'Lock')", connection);
            command.Parameters.AddWithValue("role", role);
            if (await command.ExecuteScalarAsync() is true) return;
            await Task.Delay(25);
        }
        throw new InvalidOperationException("Expected fixture lock wait was not observed.");
    }

    private sealed class AdjustableClock(DateTimeOffset now) : TimeProvider
    {
        private long ticks = now.UtcTicks;
        public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref ticks), TimeSpan.Zero);
        public void Advance(TimeSpan amount) => Interlocked.Add(ref ticks, amount.Ticks);
    }

    [VerificationDatabaseFact]
    public async Task ReadOnlyRoleCanDiscoverCasesButCannotWriteOrReadPrivateTables()
    {
        var readerRole = "verification_read_" + suffix;
        var readerPassword = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        await Sql($"CREATE ROLE \"{readerRole}\" LOGIN NOINHERIT PASSWORD '{readerPassword}'");
        try
        {
            await using (var connection = new NpgsqlConnection(ownerConnection))
            {
                await connection.OpenAsync();
                await VerificationRuntimePrivileges.GrantReadOnlyAsync(connection, schema, readerRole);
            }
            var settings = new NpgsqlConnectionStringBuilder(ownerConnection) { SearchPath = schema, Username = readerRole, Password = readerPassword, Pooling = false };
            await using var readerDb = new PlatformDbContext(new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql(settings.ConnectionString).Options);
            var reads = new VerificationReads(readerDb, Policy, TimeProvider.System);
            var first = await reads.ListAsync(Authentication(), 1, null, null, null, default);
            Assert.False(first.Denied); Assert.Equal(seller.Id, Assert.Single(first.Value!.Items).SellerId);
            var next = await reads.ListAsync(Authentication(), 1, seller.Id, first.GrantRevision, first.DeclarationRevision, default);
            Assert.Empty(next.Value!.Items);
            Assert.Equal(seller.Id, (await reads.FindAsync(Authentication(), seller.Id, default)).Value!.SellerId);
            foreach (var sql in new[] { "UPDATE \"SellerProfiles\" SET \"VerificationStatus\" = 1", "DELETE FROM \"VerificationReviewerGrants\"",
                "UPDATE \"VerificationReviewerConflicts\" SET \"LockMarker\" = true", "SELECT * FROM \"UserProfiles\"", "SELECT * FROM \"StoreConfigurations\"",
                "SELECT * FROM \"SellerVerificationEvents\"", "CREATE TABLE \"forbidden\" (id int)" })
                Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, (await Assert.ThrowsAsync<PostgresException>(() => readerDb.Database.ExecuteSqlRawAsync(sql))).SqlState);
            await using var owner = Owner();
            await owner.Set<VerificationReviewerGrant>().ExecuteUpdateAsync(x => x.SetProperty(g => g.Active, false));
            Assert.True((await reads.ListAsync(Authentication(), 1, null, null, null, default)).Denied);
            await AssertEffects(0, 0, SellerVerificationStatus.PendingVerification);
        }
        finally { await Sql($"DROP OWNED BY \"{readerRole}\"; DROP ROLE \"{readerRole}\""); }
    }

    [VerificationDatabaseFact]
    public async Task MigrationDownUpAndUnsafeRoleAssignmentAreExplicit()
    {
        await using (var connection = new NpgsqlConnection(ownerConnection))
        {
            await connection.OpenAsync();
            await Assert.ThrowsAsync<InvalidOperationException>(() => VerificationRuntimePrivileges.GrantAsync(connection, schema, "postgres"));
            await Assert.ThrowsAsync<InvalidOperationException>(() => VerificationRuntimePrivileges.GrantAsync(connection, schema, role));
            await Assert.ThrowsAsync<ArgumentException>(() => VerificationRuntimePrivileges.GrantAsync(connection, schema, "invalid;role"));
        }
        await using var db = Owner();
        await db.GetService<IMigrator>().MigrateAsync("20261208073035_StoreConfiguration");
        await db.Database.MigrateAsync(); await db.Database.MigrateAsync();
        await AssertEffects(0, 0, SellerVerificationStatus.PendingVerification);
    }
}
