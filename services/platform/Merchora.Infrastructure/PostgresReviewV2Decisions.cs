using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Domain;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed record ReviewV2DecisionReceipt(Guid EventId, Guid OperationId, Guid SellerId, Guid CaseId, long Revision, DateTimeOffset DecidedAt)
{ public override string ToString() => nameof(ReviewV2DecisionReceipt); }
public sealed record ReviewV2DecisionResult(ReviewPersistenceError? Error, ReviewV2DecisionReceipt? Receipt, bool Replayed = false)
{ public override string ToString() => nameof(ReviewV2DecisionResult); }

public sealed partial class PostgresReviewStore
{
    public async Task<ReviewV2DecisionResult> DecideV2Async(ReviewV2DecisionCommand command, ReviewV2CallerFacts caller, CancellationToken ct = default)
    {
        if (role is not(ReviewStorageRole.Decision or ReviewStorageRole.ManagedDecision) || !ReviewV2Canonical.TryCommand(command, caller.Actor, out var digest) || !V2CallerValid(command.Route, caller, digest))
            return new(ReviewPersistenceError.Denied, null);
        ReviewV2DecisionReceipt? receipt = null;
        var result = await Write(command.OperationId, async (db, token) =>
        {
            SourceDecisionBinding? sources=null;
            if(role==ReviewStorageRole.ManagedDecision){sources=await SourceDecisionLocks.Acquire(db,schema,scopeId,command,caller.Actor,sourceCodec,token);if(sources is null)return Fail(ReviewPersistenceError.Denied);}
            var scope = await Scope(db, true, token); if (scope is null) return Fail(ReviewPersistenceError.Unavailable);
            var replaying = await db.Set<ReviewOperationRow>().AsNoTracking().AnyAsync(x => x.OperationId == command.OperationId, token);
            // Completion rows are immutable to runtime. Resolve the lock participants before taking any authority lock.
            var candidate = (!replaying||role==ReviewStorageRole.ManagedDecision) && command.CompletionId is { } id ? await db.Set<ReviewCompletionRow>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.ScopeId == scopeId &&
                x.SellerId == command.Route.SellerId && x.CaseId == command.Route.CaseId, token) : null;
            var actors = candidate is null ? new[] { caller.Actor } : new[] { caller.Actor, new IdentityKey(candidate.Issuer, candidate.Subject) };
            var authorities = await Authorities(db, actors, null, token); var authority = authorities[caller.Actor];
            var grant = replaying ? null : await db.Set<ReviewV2DecisionGrant>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2DecisionGrants\" WHERE \"ScopeId\"={scopeId} AND \"Issuer\"={caller.Actor.Issuer} AND \"Subject\"={caller.Actor.Subject} FOR SHARE").AsNoTracking().SingleOrDefaultAsync(token);
            var input = await Inputs(db, command.Route.CaseId, true, false, token); var acting = V2Caller(caller);
            if (input is null || input.Target.SellerId != command.Route.SellerId || !V2CallerValid(command.Route, caller, digest) || !Read(acting, authority, input.Target, Now())) return Fail(ReviewPersistenceError.Denied);
            var sourceCompleter=sources?.Completer is {} completingSource?authorities[completingSource.Target.Actor]:null;
            if(sources is not null&&!await DecisionSourcesCurrent(db,sources,authority,sourceCompleter,input.Target,token))return Fail(ReviewPersistenceError.Denied);
            var managed = await db.Set<ReviewV2ManagedCase>().AsNoTracking().SingleOrDefaultAsync(x => x.SellerId == command.Route.SellerId, token);
            if (managed is null || managed.CaseId != command.Route.CaseId || managed.ScopeId != scopeId) return Fail(ReviewPersistenceError.Conflict);
            var existing = await db.Set<ReviewOperationRow>().AsNoTracking().SingleOrDefaultAsync(x => x.OperationId == command.OperationId, token);
            if (existing is not null)
            {
                var saved = await db.Set<ReviewV2DecisionReceiptRow>().AsNoTracking().SingleOrDefaultAsync(x => x.OperationId == command.OperationId, token);
                if (saved is null || existing.Kind != 4 || existing.ScopeId != scopeId || existing.TargetId != command.Route.CaseId || existing.Issuer != caller.Actor.Issuer ||
                    existing.Subject != caller.Actor.Subject || existing.BindingDigest != digest || saved.CommandDigest != digest) return Fail(ReviewPersistenceError.OperationConflict);
                if(sources is not null&&!SourceDecisionLocks.Original(saved,sources,sourceCodec))return Fail(ReviewPersistenceError.OperationConflict);
                if(sources is not null&&(!V2CallerValid(command.Route,caller,digest)||!await DecisionSourcesCurrent(db,sources,authority,sourceCompleter,input.Target,token)))return Fail(ReviewPersistenceError.Denied);
                receipt = new(existing.EventId, existing.OperationId, saved.SellerId, saved.CaseId, saved.Revision, existing.RecordedAt);
                return new(null, Receipt(existing), true);
            }
            var (policy, selection) = await Policy(db, scope, token);
            var permissions = grant is not null && grant.EnrollmentId == authority!.EnrollmentId && grant.Generation == authority.Generation && grant.GrantRevision == authority.GrantRevision ?
                (ReviewV2CaseDecisionPermission)grant.Permissions : ReviewV2CaseDecisionPermission.None;
            ReviewCompletion? completion = null; ReviewAuthority? completer = null;
            if (candidate is not null)
            {
                if (!await db.Set<ReviewV2CompletionReceiptRow>().AnyAsync(x => x.CompletionId == candidate.Id && x.OperationId == candidate.OperationId, token)) return Fail(ReviewPersistenceError.Conflict);
                var locked = await db.Set<ReviewCompletionRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewCompletions\" WHERE \"Id\"={candidate.Id} FOR SHARE").AsNoTracking().SingleOrDefaultAsync(token);
                if (locked is null || locked.ScopeId != scopeId || locked.SellerId != candidate.SellerId || locked.CaseId != candidate.CaseId ||
                    locked.Issuer != candidate.Issuer || locked.Subject != candidate.Subject || locked.OperationId != candidate.OperationId) return Fail(ReviewPersistenceError.Conflict);
                completion = ReviewSnapshotCodec.Read<ReviewCompletion>(locked.Payload);
                if (completion.Id != candidate.Id || completion.OperationId != candidate.OperationId || completion.Actor != new IdentityKey(candidate.Issuer, candidate.Subject) ||
                    completion.Binding.SellerId != command.Route.SellerId || completion.Binding.CaseId != command.Route.CaseId) return Fail(ReviewPersistenceError.Conflict);
                completer = authorities[completion.Actor];
            }
            var now = Now(); if (!V2CallerValid(command.Route, caller, digest)) return Fail(ReviewPersistenceError.Denied);
            var error = ReviewV2Decisions.Evaluate(trust, policy, selection, input, command, caller, authority!, permissions, completion, completer, now);
            if (error is not null) return Fail(error is ReviewEligibilityError.AuthorityDenied or ReviewEligibilityError.ConflictDenied ? ReviewPersistenceError.Denied : ReviewPersistenceError.Conflict);
            var enrollment = await db.Set<ReviewEnrollmentRow>().AsNoTracking().SingleAsync(x => x.Id == authority!.EnrollmentId, token);
            if (!ReviewV2Canonical.TryAuthority(ReviewSnapshotCodec.Read<ReviewerEnrollment>(enrollment.Payload), authority, permissions, out var pins)) return Fail(ReviewPersistenceError.Unavailable);
            var next = SellerVerificationTransitions.Target(input.Target.Status, command.Command)!.Value;
            if(sources is not null&&(!V2CallerValid(command.Route,caller,digest)||!await DecisionSourcesCurrent(db,sources,authority,sourceCompleter,input.Target,token)))return Fail(ReviewPersistenceError.Denied);
            var sealedSources=sources is null?null:SourceStorageCodec.Seal(sourceCodec!,"decision-source/"+command.OperationId.ToString("D"),sources);
            if (await db.SellerProfiles.Where(x => x.Id == input.Target.SellerId && x.VerificationRevision == input.Target.Revision && x.VerificationStatus == input.Target.Status)
                .ExecuteUpdateAsync(x => x.SetProperty(s => s.VerificationStatus, next).SetProperty(s => s.VerificationRevision, input.Target.Revision + 1), token) != 1) return Fail(ReviewPersistenceError.Conflict);
            var original = Record(db, command.OperationId, 4, command.Route.CaseId, caller.Actor, digest!, input.Target.Revision + 1,
                new { contractVersion = 2, commandFormat = 1, authorityFormat = 1, commandDigest = digest, pins, command.Command, command.ReasonCode,
                    command.CompletionId, binding = input.Binding(policy, selection), previous = input.Target.Status, next, authenticatedAt = caller.AuthenticatedAt,
                    completion, completer, sourceFormat=sources is null?0:1,sourceBinding=sealedSources }, now);
            db.Add(new ReviewV2DecisionReceiptRow { OperationId = command.OperationId, EventId = original.EventId, ScopeId = scopeId, SellerId = command.Route.SellerId,
                CaseId = command.Route.CaseId, CompletionId = command.CompletionId, ExpectedRevision = input.Target.Revision, Revision = input.Target.Revision + 1,
                Command = (int)command.Command, ReasonCode = command.ReasonCode, PreviousStatus = (int)input.Target.Status, NextStatus = (int)next, CommandDigest = digest!, AuthorityDigest = pins!.ContextDigest,
                SourceFormat=sources is null?0:1,SourceBindingCiphertext=sealedSources,ActorAdmissionId=sources?.Actor.Pins.Single(p=>p.Key.Kind==Merchora.Application.Sources.SourceDependencyKind.Admission).Key.Id,
                CompleterAdmissionId=sources?.Completer?.Pins.Single(p=>p.Key.Kind==Merchora.Application.Sources.SourceDependencyKind.Admission).Key.Id });
            receipt = new(original.EventId, original.OperationId, command.Route.SellerId, command.Route.CaseId, original.Revision, now);
            return new(null, original);
        }, ct);
        return new(result.Error, result.Succeeded ? receipt : null, result.Replayed);
    }
}
