using System.Collections.Immutable;
using System.Data;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Merchora.Infrastructure;

// The host receives only this read interface. The private store is forced to the SELECT-only Reader profile.
public sealed class PostgresReviewV2Reads : IReviewV2Reads
{
    private readonly PostgresReviewStore reader;
    public PostgresReviewV2Reads(string source, Guid scope, OfflineReviewTrust trust, TimeProvider clock)
        => reader = new(source, ReviewStorageRole.Reader, scope, trust, TimeSpan.FromMinutes(20), clock);
    public Task<ReviewV2ReadResult> ReadAsync(ReviewV2Route route, ReviewV2CallerFacts caller, CancellationToken ct)
        => reader.ReadContextV2Async(route, caller, ct);
}
public sealed partial class PostgresReviewStore
{
    internal async Task<ReviewV2ReadResult> ReadContextV2Async(ReviewV2Route route, ReviewV2CallerFacts caller, CancellationToken ct)
    {
        static ReviewV2ReadResult FailRead(ReviewV2ReadError error) => new(error);
        if (role != ReviewStorageRole.Reader || route.Kind is not (ReviewV2RouteKind.ReviewContext or ReviewV2RouteKind.CompletionContext or ReviewV2RouteKind.CaseReceipt) ||
            !V2CallerValid(route, caller)) return FailRead(ReviewV2ReadError.Denied);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct); deadline.CancelAfter(TimeSpan.FromSeconds(10)); ct = deadline.Token;
        try
        {
            await using var db = Context(); await db.Database.OpenConnectionAsync(ct);
            await ReviewPersistencePrivileges.ValidateAsync((NpgsqlConnection)db.Database.GetDbConnection(), schema, role, ct);
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
            await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY; SET LOCAL statement_timeout='5s'", ct);
            var authority = await Authority(db, caller.Actor, false, false, ct); var acting = V2Caller(caller);
            if (!trust.Acting(new(acting.Authentication, acting.SignedCapabilities, authority!), scopeId, ReviewCapability.Read, Now())) return FailRead(ReviewV2ReadError.Denied);
            var input = await Inputs(db, route.CaseId, false, false, ct);
            if (input is null || input.Target.SellerId != route.SellerId || !Read(acting, authority, input.Target, Now())) return FailRead(ReviewV2ReadError.Missing);
            if (route.Kind == ReviewV2RouteKind.CaseReceipt)
            {
                var op = await db.Set<ReviewOperationRow>().AsNoTracking().SingleOrDefaultAsync(x => x.OperationId == route.ReferenceId && x.Kind == 1 && x.ScopeId == scopeId &&
                    x.TargetId == route.CaseId && x.Issuer == caller.Actor.Issuer && x.Subject == caller.Actor.Subject, ct);
                var receipt = await db.Set<ReviewV2CompletionReceiptRow>().AsNoTracking().SingleOrDefaultAsync(x => x.OperationId == route.ReferenceId, ct);
                return op is null || receipt is null ? FailRead(ReviewV2ReadError.Missing) : new(null, Receipt: new(op.EventId, op.OperationId,
                    receipt.SellerId, receipt.CaseId, receipt.CompletionId, receipt.InputRevision, op.RecordedAt));
            }
            var scope = await Scope(db, false, ct); if (scope is null) return FailRead(ReviewV2ReadError.Missing);
            var (policy, selection) = await Policy(db, scope, ct); var now = Now(); var binding = input.Binding(policy, selection);
            if (!V2CallerValid(route, caller) || !Read(acting, authority, input.Target, now)) return FailRead(ReviewV2ReadError.Denied);
            if (route.Kind == ReviewV2RouteKind.ReviewContext)
            {
                if (eligibility.InspectInputs(policy, selection, input, now) is not null) return FailRead(ReviewV2ReadError.Missing);
                var references = await References(db, input, ct); if (references is null) return FailRead(ReviewV2ReadError.Missing);
                // No new stored Suspend/Reopen grants exist. Only ordinary Decide/Reject can be advertised here.
                var options = ImmutableArray<ReviewV2DecisionOption>.Empty;
                if (input.Target.Status == SellerVerificationStatus.PendingVerification && input.Target.Revision < long.MaxValue &&
                    trust.Acting(new(acting.Authentication, acting.SignedCapabilities, authority!), scopeId, ReviewCapability.Read | ReviewCapability.Decide, now))
                {
                    var reasons = policy.Reasons.CodesFor(VerificationCommand.Reject).Order(StringComparer.Ordinal).ToImmutableArray();
                    if (!reasons.IsEmpty) options = [new(VerificationCommand.Reject, reasons)];
                }
                return new(null, new(route.SellerId, route.CaseId, null, input.Target.Status, null, binding,
                    references.Select(x => new ReviewV2CriterionView(x.CriterionCode, x.ReferenceId)).ToImmutableArray(), options));
            }
            var row = await db.Set<ReviewCompletionRow>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == route.ReferenceId && x.ScopeId == scopeId && x.CaseId == route.CaseId && x.SellerId == route.SellerId, ct);
            // Only completion records carrying the v2 projection can enter this versioned known-reference surface.
            if (row is null || !await db.Set<ReviewV2CompletionReceiptRow>().AnyAsync(x => x.CompletionId == row.Id && x.OperationId == row.OperationId, ct)) return FailRead(ReviewV2ReadError.Missing);
            var completion = ReviewSnapshotCodec.Read<ReviewCompletion>(row.Payload);
            if (completion.Id != row.Id || completion.OperationId != row.OperationId || completion.Actor.Issuer != row.Issuer || completion.Actor.Subject != row.Subject ||
                completion.Binding.SellerId != route.SellerId || completion.Binding.CaseId != route.CaseId) return FailRead(ReviewV2ReadError.Unavailable);
            var completingAuthority = await Authority(db, completion.Actor, false, false, ct); now = Now();
            if (!V2CallerValid(route, caller) || !Read(acting, authority, input.Target, now)) return FailRead(ReviewV2ReadError.Denied);
            var state = eligibility.CompletionState(policy, selection, input, completion, completingAuthority, now);
            var approvalReasons = policy.Reasons.CodesFor(VerificationCommand.Approve).Where(reason => eligibility.Approve(policy, selection, input, binding, completion,
                completingAuthority, new(acting.Authentication, acting.SignedCapabilities, authority!), reason, now) is null).Order(StringComparer.Ordinal).ToImmutableArray();
            ImmutableArray<ReviewV2DecisionOption> decisions = approvalReasons.IsEmpty ? [] : [new(VerificationCommand.Approve, approvalReasons)];
            return new(null, new(route.SellerId, route.CaseId, row.Id, input.Target.Status, state, binding, [], decisions));
        }
        catch (Exception error) when (error is NpgsqlException or DbUpdateException or OperationCanceledException or InvalidOperationException or System.Text.Json.JsonException or ArgumentException)
        { return FailRead(ReviewV2ReadError.Unavailable); }
    }
}
