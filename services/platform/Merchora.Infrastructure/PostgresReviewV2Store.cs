using System.Collections.Immutable;
using System.Data;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Application.Sources;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Merchora.Infrastructure;

public sealed record ReviewV2CompletionReceipt(Guid EventId, Guid OperationId, Guid SellerId, Guid CaseId, Guid CompletionId,
    long InputRevision, DateTimeOffset RecordedAt)
{
    public override string ToString() => nameof(ReviewV2CompletionReceipt);
}
public sealed record ReviewV2CompletionResult(ReviewPersistenceError? Error, ReviewV2CompletionReceipt? Receipt, bool Replayed = false)
{
    public bool Succeeded => Error is null && Receipt is not null;
    public override string ToString() => nameof(ReviewV2CompletionResult);
}
public sealed record ReviewV2PublicReference(string CriterionCode, Guid EvidenceRef)
{
    public override string ToString() => nameof(ReviewV2PublicReference);
}
public sealed record ReviewV2ReferenceResult(ReviewPersistenceError? Error, ImmutableArray<ReviewV2PublicReference> References)
{
    public override string ToString() => nameof(ReviewV2ReferenceResult);
}

// Unregistered disposable completion-only extension. No authority/proof/supplier port implementation or JWT parsing.
public sealed partial class PostgresReviewStore
{
    private static ReviewCaller V2Caller(ReviewV2CallerFacts facts) => new(new(facts.Actor, facts.Audience, facts.Client, facts.Assurance,
        facts.AuthenticatedAt, facts.IssuedAt, facts.ExpiresAt, true, true, VerificationPermission.None), facts.Roles.Capabilities);
    private bool V2CallerValid(ReviewV2Route route, ReviewV2CallerFacts caller, string? digest = null) =>
        route.Purpose == ReviewV2Purpose.BusinessReview && ReviewV2PortChecks.AuthorityQuery(new(route, caller, Now(), digest));
    private static ReviewV2CompletionReceipt V2Receipt(ReviewV2CompletionReceiptRow receipt, ReviewOperationRow operation) =>
        new(operation.EventId, operation.OperationId, receipt.SellerId, receipt.CaseId, receipt.CompletionId, receipt.InputRevision, operation.RecordedAt);

    private async Task<ReviewV2ReferenceRow[]?> References(PlatformDbContext db, ReviewInputBundle input, CancellationToken ct)
    {
        var rows = await db.Set<ReviewV2ReferenceRow>().AsNoTracking().Where(x => x.ScopeId == scopeId && x.CaseId == input.Target.CaseId &&
            x.SellerId == input.Target.SellerId && x.InputRevision == input.InputRevision).OrderBy(x => x.CriterionCode).Take(33).ToArrayAsync(ct);
        if (rows.Length != input.Evidence.Length || rows.Length > 32) return null;
        foreach (var row in rows)
            if (!ReviewV2Syntax.Code(row.CriterionCode) || !ReviewV2Syntax.Digest(row.EvidenceDigest) || row.ReferenceId == Guid.Empty ||
                !input.Evidence.Any(e => e.Id == row.EvidenceId && e.CriterionCode == row.CriterionCode && e.ObjectVersion == row.ObjectVersion && e.Digest == row.EvidenceDigest)) return null;
        return rows;
    }

    public async Task<ReviewV2CompletionResult> CompleteV2Async(ReviewV2CompletionCommand command, ReviewV2CallerFacts caller, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command); ArgumentNullException.ThrowIfNull(caller);
        if (role is not(ReviewStorageRole.Completion or ReviewStorageRole.ManagedCompletion) || !ReviewV2Canonical.TryCommand(command, caller.Actor, out var digest) || !V2CallerValid(command.Route, caller, digest))
            return new(ReviewPersistenceError.Denied, null);
        ReviewV2CompletionReceipt? receipt = null;
        var result = await Write(command.OperationId, async (db, token) =>
        {
            SourceDependencySet? sourceBinding=null;
            if(role==ReviewStorageRole.ManagedCompletion){sourceBinding=await SourceCompletionLocks.Acquire(db,schema,scopeId,caller.Actor,sourceCodec,token);if(sourceBinding is null)return Fail(ReviewPersistenceError.Denied);}
            var scope = await Scope(db, true, token); if (scope is null) return Fail(ReviewPersistenceError.Unavailable);
            var authority = await Authority(db, caller.Actor, true, false, token);
            var input = await Inputs(db, command.Route.CaseId, true, false, token); var acting = V2Caller(caller);
            if (input is null || input.Target.SellerId != command.Route.SellerId || !V2CallerValid(command.Route, caller, digest) || !Read(acting, authority, input.Target, Now()))
                return Fail(ReviewPersistenceError.Denied);
            if(role==ReviewStorageRole.ManagedCompletion&&!await SourceManagedReadGuard.Current(db,scopeId,authority,sourceCodec,Now(),token))return Fail(ReviewPersistenceError.Denied);
            // Current original-actor Read precedes replay. Retired policy/references or lost Complete cannot erase a committed receipt.
            var existing = await db.Set<ReviewOperationRow>().AsNoTracking().SingleOrDefaultAsync(x => x.OperationId == command.OperationId, token);
            if (existing is not null)
            {
                var saved = await db.Set<ReviewV2CompletionReceiptRow>().AsNoTracking().SingleOrDefaultAsync(x => x.OperationId == command.OperationId, token);
                if (saved is null || existing.Kind != 1 || existing.ScopeId != scopeId || existing.TargetId != input.Target.CaseId ||
                    existing.Issuer != caller.Actor.Issuer || existing.Subject != caller.Actor.Subject || existing.BindingDigest != digest || saved.CommandDigest != digest)
                    return Fail(ReviewPersistenceError.OperationConflict);
                if(role==ReviewStorageRole.ManagedCompletion&&!SourceCompletionLocks.Original(saved,sourceBinding,sourceCodec))return Fail(ReviewPersistenceError.OperationConflict);
                if(role==ReviewStorageRole.ManagedCompletion&&(!V2CallerValid(command.Route,caller,digest)||!await SourceManagedReadGuard.Current(db,scopeId,authority,sourceCodec,Now(),token)))return Fail(ReviewPersistenceError.Denied);
                receipt = V2Receipt(saved, existing); return new(null, Receipt(existing), true);
            }
            var (policy, selection) = await Policy(db, scope, token); var binding = input.Binding(policy, selection); var expected = command.Binding;
            if (binding.SellerRevision != expected.SellerRevision || binding.InputRevision != expected.InputRevision || binding.PolicyId != expected.PolicyId ||
                binding.PolicyVersion != expected.PolicyVersion || binding.SelectionRevision != expected.SelectionRevision || binding.PolicyDigest != expected.PolicyDigest || binding.BundleDigest != expected.BundleDigest)
                return Fail(ReviewPersistenceError.Conflict);
            var references = await References(db, input, token); if (references is null) return Fail(ReviewPersistenceError.Conflict);
            var findings = new List<ReviewFinding>();
            foreach (var finding in command.Findings)
            {
                var mapped = references.SingleOrDefault(x => x.ReferenceId == finding.EvidenceReference && x.CriterionCode == finding.CriterionCode);
                if (mapped is null) return Fail(ReviewPersistenceError.Conflict);
                findings.Add(new(finding.CriterionCode, ReviewFindingOutcome.Satisfied, mapped.EvidenceId));
            }
            var request = new ReviewCompletionRequest(command.OperationId, command.CompletionId, binding, findings);
            var now = Now(); if (!V2CallerValid(command.Route, caller, digest)) return Fail(ReviewPersistenceError.Denied);
            var evaluation = eligibility.Complete(policy, selection, input, request, new(acting.Authentication, acting.SignedCapabilities, authority!), now);
            if (!evaluation.Allowed) return Fail(evaluation.Error is ReviewEligibilityError.AuthorityDenied or ReviewEligibilityError.ConflictDenied ? ReviewPersistenceError.Denied : ReviewPersistenceError.Conflict);
            var enrollment = await db.Set<ReviewEnrollmentRow>().AsNoTracking().SingleAsync(x => x.Id == authority!.EnrollmentId, token);
            if (!ReviewV2Canonical.TryAuthority(ReviewSnapshotCodec.Read<ReviewerEnrollment>(enrollment.Payload), authority, ReviewV2CaseDecisionPermission.None, out var pins))
                return Fail(ReviewPersistenceError.Unavailable);
            var completed = evaluation.Proposal!;
            if(role==ReviewStorageRole.ManagedCompletion&&(!V2CallerValid(command.Route,caller,digest)||!await SourceManagedReadGuard.Current(db,scopeId,authority,sourceCodec,Now(),token)))return Fail(ReviewPersistenceError.Denied);
            var sealedSource=role==ReviewStorageRole.ManagedCompletion?SourceStorageCodec.Seal(sourceCodec!,"completion-source/"+command.OperationId.ToString("D"),sourceBinding!):null;
            db.Add(new ReviewCompletionRow { Id = completed.Id, OperationId = command.OperationId, ScopeId = scopeId, CaseId = input.Target.CaseId,
                SellerId = input.Target.SellerId, Issuer = caller.Actor.Issuer, Subject = caller.Actor.Subject, Payload = ReviewSnapshotCodec.Write(completed) });
            object audit=role==ReviewStorageRole.ManagedCompletion?
                new {contractVersion=2,commandFormat=1,authorityFormat=1,commandDigest=digest,pins,completed,sourceFormat=1,
                    sourceBinding=sealedSource}:
                new {contractVersion=2,commandFormat=1,authorityFormat=1,commandDigest=digest,pins,completed};
            var original = Record(db, command.OperationId, 1, input.Target.CaseId, caller.Actor, digest!, input.InputRevision,audit, now);
            db.Add(new ReviewV2CompletionReceiptRow { OperationId = command.OperationId, EventId = original.EventId, ScopeId = scopeId,
                SellerId = input.Target.SellerId, CaseId = input.Target.CaseId, CompletionId = completed.Id, InputRevision = input.InputRevision,
                CommandDigest = digest!, AuthorityContextDigest = pins!.ContextDigest, ProspectiveGrantDigest = pins.ProspectiveGrantDigest,
                SourceFormat=sourceBinding is null?0:1,SourceAdmissionId=sourceBinding?.Pins.Single(p=>p.Key.Kind==SourceDependencyKind.Admission).Key.Id,SourceBindingCiphertext=sealedSource });
            receipt = new(original.EventId, original.OperationId, input.Target.SellerId, input.Target.CaseId, completed.Id, input.InputRevision, original.RecordedAt);
            return new(null, original);
        }, ct);
        return new(result.Error, result.Succeeded ? receipt : null, result.Replayed);
    }

    // Read-only repeatable snapshots; no enumeration, latest completion lookup or audit SELECT.
    private async Task<T> V2Read<T>(ReviewV2Route route, ReviewV2CallerFacts caller, T denied, T unavailable,
        Func<PlatformDbContext, ReviewInputBundle, CancellationToken, Task<T>> project, CancellationToken ct)
    {
        if (role is not (ReviewStorageRole.Reader or ReviewStorageRole.Completion) || !V2CallerValid(route, caller)) return denied;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct); deadline.CancelAfter(TimeSpan.FromSeconds(10)); ct = deadline.Token;
        try
        {
            await using var db = Context(); await db.Database.OpenConnectionAsync(ct);
            await ReviewPersistencePrivileges.ValidateAsync((NpgsqlConnection)db.Database.GetDbConnection(), schema, role, ct);
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
            await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY; SET LOCAL statement_timeout='5s'", ct);
            var authority = await Authority(db, caller.Actor, false, false, ct); var input = await Inputs(db, route.CaseId, false, false, ct);
            if (input is null || input.Target.SellerId != route.SellerId || !V2CallerValid(route, caller) || !Read(V2Caller(caller), authority, input.Target, Now())) return denied;
            return await project(db, input, ct);
        }
        catch (Exception error) when (error is NpgsqlException or DbUpdateException or OperationCanceledException) { return unavailable; }
        catch (InvalidOperationException error) when (error.InnerException is NpgsqlException) { return unavailable; }
    }
    public Task<ReviewV2ReferenceResult> ReferencesV2Async(ReviewV2Route route, ReviewV2CallerFacts caller, CancellationToken ct = default) =>
        route.Kind != ReviewV2RouteKind.ReviewContext ? Task.FromResult(new ReviewV2ReferenceResult(ReviewPersistenceError.Denied, [])) :
        V2Read(route, caller, new ReviewV2ReferenceResult(ReviewPersistenceError.Denied, []), new(ReviewPersistenceError.Unavailable, []), async (db, input, token) =>
        {
            var references = await References(db, input, token);
            return references is null ? new(ReviewPersistenceError.Conflict, []) : new ReviewV2ReferenceResult(null, references.Select(x => new ReviewV2PublicReference(x.CriterionCode, x.ReferenceId)).ToImmutableArray());
        }, ct);
    public Task<ReviewV2CompletionResult> ReceiptV2Async(ReviewV2Route route, ReviewV2CallerFacts caller, CancellationToken ct = default) =>
        route.Kind != ReviewV2RouteKind.CaseReceipt ? Task.FromResult(new ReviewV2CompletionResult(ReviewPersistenceError.Denied, null)) :
        V2Read(route, caller, new ReviewV2CompletionResult(ReviewPersistenceError.Denied, null), new(ReviewPersistenceError.Unavailable, null), async (db, input, token) =>
        {
            var operation = await db.Set<ReviewOperationRow>().AsNoTracking().SingleOrDefaultAsync(x => x.OperationId == route.ReferenceId && x.ScopeId == scopeId &&
                x.TargetId == input.Target.CaseId && x.Kind == 1 && x.Issuer == caller.Actor.Issuer && x.Subject == caller.Actor.Subject, token);
            var row = await db.Set<ReviewV2CompletionReceiptRow>().AsNoTracking().SingleOrDefaultAsync(x => x.OperationId == route.ReferenceId, token);
            return operation is null || row is null ? new(ReviewPersistenceError.Denied, null) : new ReviewV2CompletionResult(null, V2Receipt(row, operation));
        }, ct);
}
