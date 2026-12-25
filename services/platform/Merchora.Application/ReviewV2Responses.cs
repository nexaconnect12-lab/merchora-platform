using System.Text.Json;
using Merchora.Domain;

namespace Merchora.Application.ReviewV2;

public static partial class ReviewV2Wire
{
    public static bool ValidateSuccess(ReviewV2Route route, ReadOnlyMemory<byte> body, ReviewV2Command? expectedCommand = null)
    {
        ArgumentNullException.ThrowIfNull(route);
        if (route.IsPost && expectedCommand is null) return false;
        if (expectedCommand is not null && (!route.IsPost || !SameRoute(route, expectedCommand.Route))) return false;
        var context = route.Kind is ReviewV2RouteKind.ReviewContext or ReviewV2RouteKind.CompletionContext or ReviewV2RouteKind.LifecycleContext or ReviewV2RouteKind.SecurityConfirmation;
        if (!Document(body, context ? 16384 : 2048, out var document)) return false;
        using (document)
        {
            var root = document!.RootElement;
            if (Text(root, "contractVersion") != "2") return false;
            if(route.Kind==ReviewV2RouteKind.SecurityConfirmation){
                if(!Closed(root,"contractVersion","enrollmentId","generation","revision","authorityBindingDigest","targetAlias","scopeAlias","capabilityCodes")||
                    !Id(root,"enrollmentId",out var enrollment)||enrollment!=route.EnrollmentId||!Revision(root,"generation",out _,positive:true)||!Revision(root,"revision",out _)||
                    !ReviewV2Syntax.Digest(Text(root,"authorityBindingDigest"))||!ConfirmationAlias(Text(root,"targetAlias"))||!ConfirmationAlias(Text(root,"scopeAlias")))return false;
                var codes=root.GetProperty("capabilityCodes");if(codes.ValueKind!=JsonValueKind.Array||codes.GetArrayLength()>8)return false;
                var values=codes.EnumerateArray().Select(x=>x.ValueKind==JsonValueKind.String?x.GetString():null).ToArray();
                return values.All(x=>x is "review.read" or "review.complete" or "review.decide" or "review.enrollment.manage" or "review.enrollment.approve" or "review.authority.deny" or "review.decision.suspend" or "review.decision.reopen")&&
                    values.Distinct(StringComparer.Ordinal).Count()==values.Length&&values.SequenceEqual(values.Order(StringComparer.Ordinal));
            }
            if (route.Kind == ReviewV2RouteKind.ReviewContext)
            {
                if (!Closed(root, "contractVersion", "sellerId", "caseId", "status", "binding", "criteria", "completionRequired", "decisionOptions") ||
                    !CaseTarget(root, route) || !Named<SellerVerificationStatus>(Text(root, "status"), out _) || !Binding(root.GetProperty("binding"), out _) ||
                    root.GetProperty("completionRequired").ValueKind is not (JsonValueKind.True or JsonValueKind.False) || !Criteria(root.GetProperty("criteria"))) return false;
                return Options(root.GetProperty("decisionOptions"), allowApprove: false);
            }
            if (route.Kind == ReviewV2RouteKind.CompletionContext)
            {
                if (!Closed(root, "contractVersion", "sellerId", "caseId", "completionId", "state", "binding", "decisionOptions") || !CaseTarget(root, route) ||
                    !Id(root, "completionId", out var id) || id != route.ReferenceId || !Binding(root.GetProperty("binding"), out _) ||
                    !Named<ReviewCompletionState>(Text(root, "state"), out var state) || state == ReviewCompletionState.Missing) return false;
                return Options(root.GetProperty("decisionOptions"), state == ReviewCompletionState.Effective);
            }
            if (route.Kind == ReviewV2RouteKind.LifecycleContext)
            {
                if (!Closed(root, "contractVersion", "enrollmentId", "generation", "revision", "state", "authorityBindingDigest", "actions", "reconciliation") ||
                    !Id(root, "enrollmentId", out var id) || id != route.EnrollmentId || !Revision(root, "generation", out _, positive: true) || !Revision(root, "revision", out _) ||
                    !Named<ReviewerEnrollmentState>(Text(root, "state"), out _) || !ReviewV2Syntax.Digest(Text(root, "authorityBindingDigest")) ||
                    Text(root, "reconciliation") is not ("NotRequired" or "Pending" or "Blocked" or "Confirmed")) return false;
                var array = root.GetProperty("actions"); var actions = new HashSet<ReviewerLifecycleAction>(); var reasons = 0;
                if (array.ValueKind != JsonValueKind.Array || array.GetArrayLength() > 32) return false;
                foreach (var item in array.EnumerateArray())
                {
                    if (!Closed(item, "action", "reasonCodes", "identityProofRequired", "mfaProofRequired") || !Named<ReviewerLifecycleAction>(Text(item, "action"), out var action) ||
                        !actions.Add(action) || !Reasons(item.GetProperty("reasonCodes"), ref reasons)) return false;
                    var needsIdentity = action == ReviewerLifecycleAction.BindIdentity;
                    var needsMfa = action is ReviewerLifecycleAction.ValidateMfa or ReviewerLifecycleAction.Review or ReviewerLifecycleAction.Activate;
                    if (item.GetProperty("identityProofRequired").ValueKind != (needsIdentity ? JsonValueKind.True : JsonValueKind.False) ||
                        item.GetProperty("mfaProofRequired").ValueKind != (needsMfa ? JsonValueKind.True : JsonValueKind.False)) return false;
                }
                return true;
            }
            if (!Closed(root, route.IsPost ? ["contractVersion", "kind", "receipt", "replayed"] : ["contractVersion", "kind", "receipt"]) ||
                route.IsPost && root.GetProperty("replayed").ValueKind is not (JsonValueKind.True or JsonValueKind.False)) return false;
            var kind = Text(root, "kind"); var receipt = root.GetProperty("receipt");
            if (!Id(receipt, "eventId", out _) || !Id(receipt, "operationId", out var operation)) return false;
            if (!route.IsPost && operation != route.ReferenceId || expectedCommand is not null && operation != expectedCommand.OperationId) return false;
            if (kind == "Completion" && route.Kind is ReviewV2RouteKind.Complete or ReviewV2RouteKind.CaseReceipt)
                return Closed(receipt, "eventId", "operationId", "sellerId", "caseId", "completionId", "inputRevision", "recordedAt") && CaseTarget(receipt, route) &&
                    Id(receipt, "completionId", out var completion) && Revision(receipt, "inputRevision", out var input) && ReviewV2Syntax.Timestamp(Text(receipt, "recordedAt")) &&
                    (expectedCommand is null || expectedCommand is ReviewV2CompletionCommand command && completion == command.CompletionId && input == command.Binding.InputRevision);
            if (kind == "Decision" && route.Kind is ReviewV2RouteKind.Decide or ReviewV2RouteKind.CaseReceipt)
                return Closed(receipt, "eventId", "operationId", "sellerId", "caseId", "revision", "decidedAt") && CaseTarget(receipt, route) &&
                    Revision(receipt, "revision", out var revision, positive: true) && ReviewV2Syntax.Timestamp(Text(receipt, "decidedAt")) &&
                    (expectedCommand is null || expectedCommand is ReviewV2DecisionCommand command && revision == command.Binding.SellerRevision + 1);
            if (kind == "Lifecycle" && route.Kind is ReviewV2RouteKind.Transition or ReviewV2RouteKind.LifecycleReceipt)
                return Closed(receipt, "eventId", "operationId", "enrollmentId", "generation", "revision", "recordedAt") &&
                    Id(receipt, "enrollmentId", out var enrollment) && enrollment == route.EnrollmentId && Revision(receipt, "generation", out var generation, positive: true) &&
                    Revision(receipt, "revision", out var revision, positive: true) && ReviewV2Syntax.Timestamp(Text(receipt, "recordedAt")) &&
                    (expectedCommand is null || expectedCommand is ReviewV2LifecycleCommand command && generation == command.Generation && revision == command.ExpectedRevision + 1);
            return false;
        }
    }
    public static bool ConfirmationAlias(string? value)=>value is {Length:>=1 and <=80}&&value==value.Trim()&&value.All(c=>c>=' '&&c<='~');
    public static bool ValidateError(int status, ReadOnlyMemory<byte> body)
    {
        if (!Document(body, 2048, out var document)) return false;
        using (document)
        {
            var root = document!.RootElement;
            if (!Closed(root, "error")) return false;
            return (status, Text(root, "error")) switch
            {
                (400, "invalid_request") or (401, "invalid_authentication") or (403, "access_denied") or (404, "resource_unavailable") or
                (409, "binding_conflict" or "operation_conflict") or (413, "request_too_large") or (415, "unsupported_media") or
                (429, "rate_limited") or (503, "operation_unavailable") => true, _ => false
            };
        }
    }
    private static bool SameRoute(ReviewV2Route first, ReviewV2Route second) => first.Kind == second.Kind && first.SellerId == second.SellerId &&
        first.CaseId == second.CaseId && first.EnrollmentId == second.EnrollmentId && first.ReferenceId == second.ReferenceId;
    private static bool CaseTarget(JsonElement value, ReviewV2Route route) => Id(value, "sellerId", out var seller) && seller == route.SellerId &&
        Id(value, "caseId", out var reviewCase) && reviewCase == route.CaseId;
    private static bool Criteria(JsonElement array)
    {
        if (array.ValueKind != JsonValueKind.Array || array.GetArrayLength() is < 1 or > 32) return false;
        var codes = new HashSet<string>(StringComparer.Ordinal); var references = new HashSet<Guid>();
        foreach (var item in array.EnumerateArray())
        {
            var code = Text(item, "criterionCode");
            if (!Closed(item, "criterionCode", "evidenceRef", "allowedOutcomes") || !ReviewV2Syntax.Code(code) || !codes.Add(code!) || !Id(item, "evidenceRef", out var reference) ||
                !references.Add(reference)) return false;
            var outcomes = item.GetProperty("allowedOutcomes");
            if (outcomes.ValueKind != JsonValueKind.Array || outcomes.GetArrayLength() != 1 || outcomes[0].ValueKind != JsonValueKind.String || outcomes[0].GetString() != "Satisfied") return false;
        }
        return true;
    }
    private static bool Options(JsonElement array, bool allowApprove)
    {
        if (array.ValueKind != JsonValueKind.Array || array.GetArrayLength() > 32) return false;
        var commands = new HashSet<VerificationCommand>(); var reasons = 0;
        foreach (var item in array.EnumerateArray())
            if (!Closed(item, "command", "reasonCodes") || !Named<VerificationCommand>(Text(item, "command"), out var command) || !commands.Add(command) ||
                !allowApprove && command == VerificationCommand.Approve || !Reasons(item.GetProperty("reasonCodes"), ref reasons)) return false;
        return true;
    }
    private static bool Reasons(JsonElement array, ref int total)
    {
        if (array.ValueKind != JsonValueKind.Array || array.GetArrayLength() is < 1 or > 128) return false;
        total += array.GetArrayLength(); if (total > 128) return false;
        var codes = new HashSet<string>(StringComparer.Ordinal);
        return array.EnumerateArray().All(x => x.ValueKind == JsonValueKind.String && ReviewV2Syntax.Code(x.GetString()) && codes.Add(x.GetString()!));
    }
}
