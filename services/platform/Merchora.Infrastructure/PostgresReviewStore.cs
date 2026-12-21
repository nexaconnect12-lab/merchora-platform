using System.Collections.Immutable;
using System.Data;
using System.Text.RegularExpressions;
using Merchora.Application;
using Merchora.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Merchora.Infrastructure;

public enum ReviewPersistenceError { Invalid, Denied, Unavailable, Conflict, OperationConflict }
public sealed record ReviewCaller(VerificationAuthentication Authentication, ReviewCapability SignedCapabilities)
{
    public override string ToString() => nameof(ReviewCaller);
}
public sealed record ReviewPersistenceReceipt(Guid EventId, Guid OperationId, Guid TargetId, long Revision, DateTimeOffset RecordedAt)
{
    public override string ToString() => nameof(ReviewPersistenceReceipt);
}
public sealed record ReviewPersistenceResult(ReviewPersistenceError? Error, ReviewPersistenceReceipt? Receipt, bool Replayed = false)
{
    public bool Succeeded => Error is null && Receipt is not null;
}

// Unregistered generated-disposable adapter. No migration, role grants, provider I/O or owner fallback.
public sealed partial class PostgresReviewStore
{
    private readonly string source, schema;
    private readonly Guid scopeId;
    private readonly ReviewStorageRole role;
    private readonly OfflineReviewTrust trust;
    private readonly OfflineReviewEligibility eligibility;
    private readonly OfflineReviewerLifecycle lifecycle;
    private readonly Merchora.Application.ReviewV2.OfflineReviewV2Lifecycle lifecycleV2;
    private readonly TimeProvider clock;
    private readonly IdentityKey? inputProducer;
    private readonly ReviewV2PrivateCodec? sourceCodec;
    private readonly Func<CancellationToken,Task>? beforeSourceFinal;
    private readonly bool sourceBoundReceipts;
    private readonly bool sourceBoundDecisions;
    public PostgresReviewStore(string connection, ReviewStorageRole role, Guid scopeId, OfflineReviewTrust trust,
        TimeSpan independentReviewLifetime, TimeProvider clock, IdentityKey? inputProducer = null,ReviewV2PrivateCodec? sourceCodec=null,Func<CancellationToken,Task>? beforeSourceFinal=null,bool sourceBoundReceipts=false,bool sourceBoundDecisions=false)
    {
        ArgumentNullException.ThrowIfNull(trust); ArgumentNullException.ThrowIfNull(clock);
        var settings = new NpgsqlConnectionStringBuilder(connection); schema = settings.SearchPath ?? "";
        var match = Regex.Match(schema, "^review_it_([a-f0-9]{32})$");
        if (!Enum.IsDefined(role) || scopeId == Guid.Empty || !match.Success || settings.Host != "127.0.0.1" || settings.Port <= 1024 ||
            settings.Database != "admin_disposable" || settings.Username != "review_" + role.ToString().ToLowerInvariant() + "_" + match.Groups[1].Value ||
            settings.IncludeErrorDetail || settings.LogParameters || !string.IsNullOrEmpty(settings.Options) ||
            settings.Password is not { Length: 64 } || !Regex.IsMatch(settings.Password, "^[A-Fa-f0-9]{64}$") ||
            role == ReviewStorageRole.Input && (inputProducer is null || !UserProfile.IsValidIdentity(inputProducer.Issuer, inputProducer.Subject)))
            throw new ArgumentException("Exact generated disposable review profile required.");
        settings.Pooling = false; settings.Timeout = 2; settings.CommandTimeout = 5;
        source = settings.ConnectionString; this.role = role; this.scopeId = scopeId; this.trust = trust; this.clock = clock; this.inputProducer = inputProducer;
        this.sourceCodec=sourceCodec;this.beforeSourceFinal=beforeSourceFinal;
        this.sourceBoundReceipts=sourceBoundReceipts;
        this.sourceBoundDecisions=sourceBoundDecisions;
        eligibility = new(trust); lifecycle = new(trust, independentReviewLifetime); lifecycleV2 = new(trust, independentReviewLifetime);
    }
    private PlatformDbContext Context() => new(new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql(source)
        .UseLoggerFactory(NullLoggerFactory.Instance).EnableDetailedErrors(false).EnableSensitiveDataLogging(false).Options);
    private DateTimeOffset Now() { var value = clock.GetUtcNow(); return new(value.UtcTicks - value.UtcTicks % 10, TimeSpan.Zero); }
    private static ReviewPersistenceResult Fail(ReviewPersistenceError error) => new(error, null);
    private static ReviewPersistenceReceipt Receipt(ReviewOperationRow row) => new(row.EventId, row.OperationId, row.TargetId, row.Revision, row.RecordedAt);

    private async Task<ReviewScopeRow?> Scope(PlatformDbContext db, bool locks, CancellationToken ct) => locks
        ? await db.Set<ReviewScopeRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewScopes\" WHERE \"ScopeId\"={scopeId} FOR SHARE").AsNoTracking().SingleOrDefaultAsync(ct)
        : await db.Set<ReviewScopeRow>().AsNoTracking().SingleOrDefaultAsync(x => x.ScopeId == scopeId, ct);
    private async Task<ReviewAuthority?> Authority(PlatformDbContext db, IdentityKey actor, bool locks, bool exclusive, CancellationToken ct)
    {
        var query = !locks ? db.Set<ReviewAuthorityRow>().Where(x => x.ScopeId == scopeId && x.Issuer == actor.Issuer && x.Subject == actor.Subject)
            : exclusive ? db.Set<ReviewAuthorityRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewAuthorities\" WHERE \"ScopeId\"={scopeId} AND \"Issuer\"={actor.Issuer} AND \"Subject\"={actor.Subject} FOR UPDATE")
            : db.Set<ReviewAuthorityRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewAuthorities\" WHERE \"ScopeId\"={scopeId} AND \"Issuer\"={actor.Issuer} AND \"Subject\"={actor.Subject} FOR SHARE");
        var row = await query.AsNoTracking().SingleOrDefaultAsync(ct); if (row is null) return null;
        var authority = ReviewSnapshotCodec.Authority(row);
        // Lifecycle writes hold this authority row before changing either projection in one transaction.
        var enrolled = await db.Set<ReviewEnrollmentRow>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == row.EnrollmentId, ct);
        if (enrolled is null || enrolled.ScopeId != scopeId || enrolled.Issuer != row.Issuer || enrolled.Subject != row.Subject ||
            enrolled.Generation != row.Generation || enrolled.Revision != row.LifecycleRevision || enrolled.State != row.State)
            throw new InvalidOperationException("Enrollment projection mismatch.");
        var snapshot = ReviewSnapshotCodec.Read<ReviewerEnrollment>(enrolled.Payload);
        if (snapshot.Id != enrolled.Id || snapshot.ScopeId != scopeId || snapshot.Actor != authority.Actor || snapshot.HumanReference != authority.HumanReference ||
            snapshot.Generation != enrolled.Generation || snapshot.Revision != enrolled.Revision || (int)snapshot.State != enrolled.State)
            throw new InvalidOperationException("Enrollment snapshot mismatch.");
        return authority;
    }
    private async Task<Dictionary<IdentityKey, ReviewAuthority?>> Authorities(PlatformDbContext db, IEnumerable<IdentityKey> actors,
        IdentityKey? exclusive, CancellationToken ct)
    {
        var values = new Dictionary<IdentityKey, ReviewAuthority?>();
        foreach (var actor in actors.Distinct().OrderBy(x => x.Issuer, StringComparer.Ordinal).ThenBy(x => x.Subject, StringComparer.Ordinal))
            values.Add(actor, await Authority(db, actor, true, actor == exclusive, ct));
        return values;
    }
    private async Task<ReviewInputBundle?> Inputs(PlatformDbContext db, Guid caseId, bool locks, bool exclusive, CancellationToken ct)
    {
        // Candidate is not authority: recheck its identity/scope after seller -> case -> input locks.
        var candidate = await db.Set<ReviewInputRow>().AsNoTracking().SingleOrDefaultAsync(x => x.CaseId == caseId && x.ScopeId == scopeId, ct);
        if (candidate is null) return null;
        var seller = locks && role is ReviewStorageRole.Decision or ReviewStorageRole.ManagedDecision ? await db.SellerProfiles.FromSqlInterpolated($"SELECT * FROM \"SellerProfiles\" WHERE \"Id\"={candidate.SellerId} FOR UPDATE").AsNoTracking().SingleOrDefaultAsync(ct)
            : locks ? await db.SellerProfiles.FromSqlInterpolated($"SELECT * FROM \"SellerProfiles\" WHERE \"Id\"={candidate.SellerId} FOR SHARE").AsNoTracking().SingleOrDefaultAsync(ct)
            : await db.SellerProfiles.AsNoTracking().SingleOrDefaultAsync(x => x.Id == candidate.SellerId, ct);
        var review = locks ? await db.Set<SellerVerificationCase>().FromSqlInterpolated($"SELECT * FROM \"SellerVerificationCases\" WHERE \"Id\"={caseId} FOR SHARE").AsNoTracking().SingleOrDefaultAsync(ct)
            : await db.Set<SellerVerificationCase>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == caseId, ct);
        var row = !locks ? candidate : exclusive
            ? await db.Set<ReviewInputRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewInputs\" WHERE \"CaseId\"={caseId} FOR UPDATE").AsNoTracking().SingleOrDefaultAsync(ct)
            : await db.Set<ReviewInputRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewInputs\" WHERE \"CaseId\"={caseId} FOR SHARE").AsNoTracking().SingleOrDefaultAsync(ct);
        if (row is null || row.ScopeId != scopeId || row.SellerId != candidate.SellerId || seller is null || review is null || review.SellerId != seller.Id) return null;
        var tenant = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(x => x.SellerProfileId == seller.Id, ct);
        if (tenant is null) return null;
        return new(scopeId, new(seller.Id, review.Id, tenant.Id, seller.UserProfileId, review.SubmitterProfileId, seller.VerificationStatus,
            seller.VerificationRevision, review.Eligible, false), row.Revision, ReviewSnapshotCodec.Read<ReviewEvidenceReference[]>(row.Payload));
    }
    private async Task<(OfflineReviewPolicy Policy, ReviewPolicySelection Selection)> Policy(PlatformDbContext db, ReviewScopeRow scope, CancellationToken ct)
    {
        var row = await db.Set<ReviewPolicyRow>().AsNoTracking().SingleAsync(x => x.Id == scope.PolicyId && x.ScopeId == scopeId, ct);
        var policy = ReviewSnapshotCodec.Policy(row.Payload);
        if (policy.Id != row.Id || policy.ScopeId != row.ScopeId || policy.Version != row.Version || policy.Digest != row.Digest) throw new InvalidOperationException("Policy binding mismatch.");
        return (policy, new(row.Id, row.Digest, scopeId, scope.Revision, (ReviewPolicyState)scope.State, scope.ValidFrom, scope.ValidUntil));
    }
    private bool Read(ReviewCaller caller, ReviewAuthority? authority, VerificationCase target, DateTimeOffset now) =>
        trust.Acting(new(caller.Authentication, caller.SignedCapabilities, authority!), scopeId, ReviewCapability.Read, now) &&
        target.Eligible && target.SellerId != Guid.Empty && target.CaseId != Guid.Empty && target.TenantId != Guid.Empty && target.OwnerProfileId != Guid.Empty &&
        target.SubmitterProfileId != Guid.Empty && target.Revision >= 0 && Enum.IsDefined(target.Status) &&
        !authority!.Conflicts.PublicProfileIds.Contains(target.OwnerProfileId) && !authority.Conflicts.PublicProfileIds.Contains(target.SubmitterProfileId) &&
        !authority.Conflicts.RelatedSellerIds.Contains(target.SellerId);
    private bool SecurityRead(ReviewCaller caller, ReviewAuthority? authority, DateTimeOffset now) =>
        new[] { ReviewCapability.ManageEnrollment, ReviewCapability.ApproveEnrollment, ReviewCapability.SuspendAuthority }
            .Any(cap => trust.Acting(new(caller.Authentication, caller.SignedCapabilities, authority!), scopeId, cap, now));
    private async Task<ReviewPersistenceResult?> Replay(PlatformDbContext db, Guid operationId, int kind, Guid target, IdentityKey actor, string digest, CancellationToken ct)
    {
        var existing = await db.Set<ReviewOperationRow>().AsNoTracking().SingleOrDefaultAsync(x => x.OperationId == operationId, ct);
        if (existing is null) return null;
        return existing.Kind == kind && existing.ScopeId == scopeId && existing.TargetId == target && existing.Issuer == actor.Issuer && existing.Subject == actor.Subject && existing.BindingDigest == digest
            ? new(null, Receipt(existing), true) : Fail(ReviewPersistenceError.OperationConflict);
    }
    private ReviewPersistenceReceipt Record(PlatformDbContext db, Guid operationId, int kind, Guid targetId, IdentityKey actor, string digest, long revision, object audit, DateTimeOffset now)
    {
        var operation = new ReviewOperationRow { OperationId = operationId, Kind = kind, ScopeId = scopeId, TargetId = targetId, Issuer = actor.Issuer,
            Subject = actor.Subject, BindingDigest = digest, EventId = Guid.NewGuid(), Revision = revision, RecordedAt = now };
        db.AddRange(operation, new ReviewAuditRow { EventId = operation.EventId, OperationId = operationId, Payload = ReviewSnapshotCodec.Write(audit) });
        return Receipt(operation);
    }
    private async Task<ReviewPersistenceResult> Write(Guid operationId, Func<PlatformDbContext, CancellationToken, Task<ReviewPersistenceResult>> action, CancellationToken ct)
    {
        if (operationId == Guid.Empty) return Fail(ReviewPersistenceError.Invalid);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct); deadline.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            await using var db = Context(); await db.Database.OpenConnectionAsync(deadline.Token);
            await ReviewPersistencePrivileges.ValidateAsync((NpgsqlConnection)db.Database.GetDbConnection(), schema, role, deadline.Token);
            await using var transaction = await db.Database.BeginTransactionAsync(deadline.Token);
            await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout='2s'; SET LOCAL statement_timeout='5s'", deadline.Token);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({operationId.ToString("D")},0))", deadline.Token);
            var result = await action(db, deadline.Token);
            if (result.Succeeded) { await db.SaveChangesAsync(deadline.Token); await transaction.CommitAsync(deadline.Token); }
            return result;
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }) { return Fail(ReviewPersistenceError.OperationConflict); }
        catch (Exception error) when (error is NpgsqlException or DbUpdateException or OperationCanceledException) { return Fail(ReviewPersistenceError.Unavailable); }
        catch (InvalidOperationException error) when (error.InnerException is NpgsqlException) { return Fail(ReviewPersistenceError.Unavailable); }
        catch (Exception error) when ((role is ReviewStorageRole.StepConsumer or ReviewStorageRole.LifecycleV2 or ReviewStorageRole.ManagedCompletion or ReviewStorageRole.ManagedDecision) && error is System.Security.Cryptography.CryptographicException or
            System.Text.Json.JsonException or FormatException or InvalidOperationException or ArgumentException) { return Fail(ReviewPersistenceError.Unavailable); }
    }

    public Task<ReviewPersistenceResult> CompleteAsync(ReviewCompletionRequest request, ReviewCaller caller, CancellationToken ct = default)
    {
        if (role != ReviewStorageRole.Completion) return Task.FromResult(Fail(ReviewPersistenceError.Denied));
        var digest = ReviewSnapshotCodec.Digest(new { kind = 1, request.CompletionId, request.Expected, request.Findings });
        return Write(request.OperationId, async (db, token) =>
        {
            var scope = await Scope(db, true, token); if (scope is null) return Fail(ReviewPersistenceError.Unavailable);
            var authority = await Authority(db, caller.Authentication.Actor, true, false, token);
            var input = await Inputs(db, request.Expected.CaseId, true, false, token); var now = Now();
            if (input is null || !Read(caller, authority, input.Target, now)) return Fail(ReviewPersistenceError.Denied);
            if (await Replay(db, request.OperationId, 1, input.Target.CaseId, caller.Authentication.Actor, digest, token) is { } replay)
                return Read(caller, authority, input.Target, Now()) ? replay : Fail(ReviewPersistenceError.Denied);
            var (policy, selection) = await Policy(db, scope, token);
            now = Now();
            var result = eligibility.Complete(policy, selection, input, request, new(caller.Authentication, caller.SignedCapabilities, authority!), now);
            if (!result.Allowed) return Fail(result.Error is ReviewEligibilityError.AuthorityDenied or ReviewEligibilityError.ConflictDenied ? ReviewPersistenceError.Denied : ReviewPersistenceError.Conflict);
            var completion = result.Proposal!;
            db.Add(new ReviewCompletionRow { Id = completion.Id, OperationId = request.OperationId, ScopeId = scopeId, CaseId = input.Target.CaseId,
                SellerId = input.Target.SellerId, Issuer = completion.Actor.Issuer, Subject = completion.Actor.Subject, Payload = ReviewSnapshotCodec.Write(completion) });
            return new(null, Record(db, request.OperationId, 1, input.Target.CaseId, completion.Actor, digest, completion.Binding.InputRevision, completion, now));
        }, ct);
    }

    // Trusted internal projection port. The configured producer/scope is NOT a reviewer/API authorization mechanism.
    // A future input integration must establish ownership/provenance before invoking it; no such integration is registered.
    public Task<ReviewPersistenceResult> ReplaceInputsAsync(Guid operationId, Guid caseId, long expectedSellerRevision, long expectedInputRevision,
        IEnumerable<ReviewEvidenceReference> references, CancellationToken ct = default)
    {
        if (role != ReviewStorageRole.Input) return Task.FromResult(Fail(ReviewPersistenceError.Denied));
        ArgumentNullException.ThrowIfNull(references);
        var items = references.Take(33).ToArray();
        if (items.Length > 32 || items.Any(x => x is null)) return Task.FromResult(Fail(ReviewPersistenceError.Invalid));
        var evidence = items.OrderBy(x => x.CriterionCode, StringComparer.Ordinal).ThenBy(x => x.Id).ToArray();
        if (evidence.Select(x => x.Id).Distinct().Count() != evidence.Length || evidence.Any(x => x.Id == Guid.Empty) ||
            expectedInputRevision < 0 || expectedInputRevision == long.MaxValue || expectedSellerRevision < 0) return Task.FromResult(Fail(ReviewPersistenceError.Invalid));
        var digest = ReviewSnapshotCodec.Digest(new { kind = 2, caseId, expectedSellerRevision, expectedInputRevision, evidence });
        return Write(operationId, async (db, token) =>
        {
            if (await Scope(db, true, token) is null) return Fail(ReviewPersistenceError.Unavailable);
            var input = await Inputs(db, caseId, true, true, token); if (input is null) return Fail(ReviewPersistenceError.Denied);
            if (await Replay(db, operationId, 2, caseId, inputProducer!, digest, token) is { } replay) return replay;
            if (input.InputRevision != expectedInputRevision || input.Target.Revision != expectedSellerRevision) return Fail(ReviewPersistenceError.Conflict);
            var payload = ReviewSnapshotCodec.Write(evidence);
            var changed = await db.Set<ReviewInputRow>().Where(x => x.CaseId == caseId && x.ScopeId == scopeId && x.Revision == expectedInputRevision)
                .ExecuteUpdateAsync(x => x.SetProperty(r => r.Revision, expectedInputRevision + 1).SetProperty(r => r.Payload, payload), token);
            if (changed != 1) return Fail(ReviewPersistenceError.Conflict);
            return new(null, Record(db, operationId, 2, caseId, inputProducer!, digest, expectedInputRevision + 1,
                new { caseId, sellerRevision = expectedSellerRevision, previousRevision = expectedInputRevision, nextRevision = expectedInputRevision + 1,
                    previousDigest = ReviewSnapshotCodec.Digest(input.Evidence), nextDigest = ReviewSnapshotCodec.Digest(evidence) }, Now()));
        }, ct);
    }

    public Task<ReviewPersistenceResult> TransitionAsync(ReviewerLifecycleRequest request, ReviewCaller caller, ReviewerIdentityProof? identityProof,
        VerificationAuthentication? targetMfa, CancellationToken ct = default)
    {
        if (role != ReviewStorageRole.Lifecycle) return Task.FromResult(Fail(ReviewPersistenceError.Denied));
        // Proof times are preconditions, not immutable command binding: explicit reauthentication may recover an exact operation.
        var digest = ReviewSnapshotCodec.Digest(new { kind = 3, request.EnrollmentId, request.ExpectedRevision, request.Action, request.ReasonCode });
        return Write(request.OperationId, async (db, token) =>
        {
            if (await Scope(db, true, token) is null) return Fail(ReviewPersistenceError.Unavailable);
            var candidateRow = await db.Set<ReviewEnrollmentRow>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.EnrollmentId && x.ScopeId == scopeId, token);
            if (candidateRow is null) return Fail(ReviewPersistenceError.Denied);
            var candidate = ReviewSnapshotCodec.Read<ReviewerEnrollment>(candidateRow.Payload);
            var actors = new[] { caller.Authentication.Actor, candidate.Actor, candidate.ProposedBy }.Concat(candidate.IndependentReview is { } peer ? [peer.Actor] : Array.Empty<IdentityKey>());
            var authorities = await Authorities(db, actors, candidate.Actor, token);
            var row = await db.Set<ReviewEnrollmentRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewEnrollments\" WHERE \"Id\"={request.EnrollmentId} FOR UPDATE").SingleAsync(token);
            var enrollment = ReviewSnapshotCodec.Read<ReviewerEnrollment>(row.Payload);
            if (enrollment.Actor != candidate.Actor || enrollment.ProposedBy != candidate.ProposedBy || enrollment.IndependentReview?.Actor != candidate.IndependentReview?.Actor ||
                row.ScopeId != scopeId || row.Issuer != enrollment.Actor.Issuer || row.Subject != enrollment.Actor.Subject || row.Generation != enrollment.Generation ||
                row.Revision != enrollment.Revision || row.State != (int)enrollment.State || row.Id != enrollment.Id) return Fail(ReviewPersistenceError.Conflict);
            var authority = authorities[caller.Authentication.Actor]; var target = authorities[enrollment.Actor]; var now = Now();
            if (!SecurityRead(caller, authority, now)) return Fail(ReviewPersistenceError.Denied);
            if (await Replay(db, request.OperationId, 3, row.Id, caller.Authentication.Actor, digest, token) is { } replay)
                return SecurityRead(caller, authority, Now()) ? replay : Fail(ReviewPersistenceError.Denied);
            if (target is null || target.EnrollmentId != row.Id || target.Generation != row.Generation || target.LifecycleRevision != row.Revision ||
                target.State != enrollment.State || target.HumanReference != enrollment.HumanReference) return Fail(ReviewPersistenceError.Conflict);
            var grantRow = await db.Set<ReviewAuthorityRow>().SingleAsync(x => x.ScopeId == scopeId && x.Issuer == target.Actor.Issuer && x.Subject == target.Actor.Subject, token);
            var targetDigest = ReviewSnapshotCodec.Digest(grantRow.GrantPayload);
            if (request.Action == ReviewerLifecycleAction.Activate && row.TargetGrantDigest != targetDigest) return Fail(ReviewPersistenceError.Conflict);
            now = Now();
            var result = lifecycle.Evaluate(enrollment, request, new(caller.Authentication, caller.SignedCapabilities, authority!), identityProof, targetMfa,
                authorities[enrollment.ProposedBy], enrollment.IndependentReview is { } reviewed ? authorities[reviewed.Actor] : null, now);
            if (!result.Allowed) return Fail(result.Error is ReviewerLifecycleError.AuthorityDenied or ReviewerLifecycleError.IndependenceRequired ? ReviewPersistenceError.Denied : ReviewPersistenceError.Conflict);
            var proposal = result.Proposal!;
            if (request.Action == ReviewerLifecycleAction.Activate && !trust.Current(target with { State = ReviewerEnrollmentState.Active,
                Active = true, LifecycleRevision = proposal.Next.Revision }, scopeId, target.Capabilities, now)) return Fail(ReviewPersistenceError.Denied);
            row.Revision = proposal.Next.Revision; row.State = (int)proposal.Next.State; row.Payload = ReviewSnapshotCodec.Write(proposal.Next);
            row.TargetGrantDigest = request.Action == ReviewerLifecycleAction.Review ? targetDigest : request.Action == ReviewerLifecycleAction.Activate ? row.TargetGrantDigest : null;
            grantRow.LifecycleRevision = row.Revision; grantRow.State = row.State; grantRow.Active = proposal.Next.State == ReviewerEnrollmentState.Active;
            return new(null, Record(db, request.OperationId, 3, row.Id, caller.Authentication.Actor, digest, row.Revision,
                new { proposal, targetGrantDigest = targetDigest, reconcileSessions = proposal.ReconcileSessions,
                    actorGrantRevision = authority!.GrantRevision, actorLifecycleRevision = authority.LifecycleRevision,
                    actorEnrollmentId = authority.EnrollmentId, actorGeneration = authority.Generation, actorConflictRevision = authority.Conflicts.Revision,
                    assurance = caller.Authentication.Assurance, authenticatedAt = caller.Authentication.AuthenticatedAt,
                    identityProof = request.Action == ReviewerLifecycleAction.BindIdentity ? identityProof : null,
                    targetAuthenticatedAt = !proposal.DisableAuthority && request.Action != ReviewerLifecycleAction.BindIdentity ? targetMfa?.AuthenticatedAt : null }, now));
        }, ct);
    }

    public async Task<(ReviewCompletionState State, ReviewEligibilityError? ApprovalError)> InspectAsync(Guid caseId, Guid completionId,
        ReviewBinding expected, ReviewCaller caller, string reasonCode, CancellationToken ct = default)
    {
        if (role is not (ReviewStorageRole.Reader or ReviewStorageRole.Completion)) return (ReviewCompletionState.Missing, ReviewEligibilityError.AuthorityDenied);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct); deadline.CancelAfter(TimeSpan.FromSeconds(10)); ct = deadline.Token;
        await using var db = Context(); await db.Database.OpenConnectionAsync(ct);
        await ReviewPersistencePrivileges.ValidateAsync((NpgsqlConnection)db.Database.GetDbConnection(), schema, role, ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY; SET LOCAL statement_timeout='5s'", ct);
        var scope = await Scope(db, false, ct); var authority = await Authority(db, caller.Authentication.Actor, false, false, ct);
        var input = await Inputs(db, caseId, false, false, ct);
        if (scope is null || input is null || !Read(caller, authority, input.Target, Now())) return (ReviewCompletionState.Missing, ReviewEligibilityError.AuthorityDenied);
        var row = await db.Set<ReviewCompletionRow>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == completionId && x.ScopeId == scopeId && x.CaseId == caseId, ct);
        var completion = row is null ? null : ReviewSnapshotCodec.Read<ReviewCompletion>(row.Payload);
        var completer = completion is null ? null : await Authority(db, completion.Actor, false, false, ct);
        var (policy, selection) = await Policy(db, scope, ct); var now = Now();
        if (!Read(caller, authority, input.Target, now)) return (ReviewCompletionState.Missing, ReviewEligibilityError.AuthorityDenied);
        return (eligibility.CompletionState(policy, selection, input, completion, completer, now),
            eligibility.Approve(policy, selection, input, expected, completion, completer, new(caller.Authentication, caller.SignedCapabilities, authority!), reasonCode, now));
    }

    public async Task<ReviewPersistenceResult> ReceiptAsync(Guid operationId, Guid targetId, ReviewCaller caller, CancellationToken ct = default)
    {
        if (role is ReviewStorageRole.Input or ReviewStorageRole.ManagedReader or ReviewStorageRole.ManagedCompletion or ReviewStorageRole.ManagedDecision or ReviewStorageRole.ManagedLifecycleReader or ReviewStorageRole.ManagedSession or ReviewStorageRole.ManagedSessionIssuer or ReviewStorageRole.CandidateIssuer or ReviewStorageRole.CandidateSession or ReviewStorageRole.ChallengeReader or ReviewStorageRole.ChallengeReserve or ReviewStorageRole.ChallengeCancel or ReviewStorageRole.ChallengeConsent or ReviewStorageRole.ChallengeClaim or ReviewStorageRole.ClaimedReader or ReviewStorageRole.CandidateRoot or ReviewStorageRole.CandidateStep or ReviewStorageRole.StepReader or ReviewStorageRole.StepConsumer || operationId == Guid.Empty || targetId == Guid.Empty) return Fail(ReviewPersistenceError.Denied);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct); deadline.CancelAfter(TimeSpan.FromSeconds(10)); ct = deadline.Token;
        try
        {
            await using var db = Context(); await db.Database.OpenConnectionAsync(ct);
            await ReviewPersistencePrivileges.ValidateAsync((NpgsqlConnection)db.Database.GetDbConnection(), schema, role, ct);
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
            await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY; SET LOCAL statement_timeout='5s'", ct);
            var actor = caller.Authentication.Actor;
            var authority = await Authority(db, actor, false, false, ct);
            var row = await db.Set<ReviewOperationRow>().AsNoTracking().SingleOrDefaultAsync(x => x.OperationId == operationId && x.ScopeId == scopeId &&
                x.TargetId == targetId && x.Issuer == actor.Issuer && x.Subject == actor.Subject, ct);
            if (row is null || row.Kind == 0) return Fail(ReviewPersistenceError.Denied);
            if (row.Kind == 3)
            {
                if (!await db.Set<ReviewEnrollmentRow>().AnyAsync(x => x.Id == targetId && x.ScopeId == scopeId, ct) || !SecurityRead(caller, authority, Now()))
                    return Fail(ReviewPersistenceError.Denied);
            }
            else
            {
                if (role == ReviewStorageRole.Lifecycle) return Fail(ReviewPersistenceError.Denied);
                var input = await Inputs(db, targetId, false, false, ct);
                if (input is null || !Read(caller, authority, input.Target, Now())) return Fail(ReviewPersistenceError.Denied);
            }
            return new(null, Receipt(row));
        }
        catch (Exception error) when (error is NpgsqlException or DbUpdateException or OperationCanceledException) { return Fail(ReviewPersistenceError.Unavailable); }
        catch (InvalidOperationException error) when (error.InnerException is NpgsqlException) { return Fail(ReviewPersistenceError.Unavailable); }
    }
}
