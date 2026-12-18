using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Merchora.Domain;

namespace Merchora.Application.ReviewV2;

// Pure byte/path validation only. No HTTP host, stream reader, principal parsing or registration.
public static partial class ReviewV2Wire
{
    private static readonly UTF8Encoding Utf8 = new(false, true);
    public static bool TryRoute(string? method, string? path, out ReviewV2Route? route)
    {
        route = null;
        if (path is not { Length: > 0 and <= 2048 } || !path.StartsWith("/api/admin/v2/", StringComparison.Ordinal) || path.EndsWith('/') ||
            path.Contains("//", StringComparison.Ordinal) || path.Any(c => c is '%' or '\\' or '?' or '#' || char.IsWhiteSpace(c) || char.IsControl(c))) return false;
        var p = path.Split('/')[1..];
        if (p.Length >= 8 && p[3] == "seller-verifications" && p[5] == "cases" && ReviewV2Syntax.Id(p[4], out var seller) && ReviewV2Syntax.Id(p[6], out var reviewCase))
        {
            if (method == "GET" && p.Length == 8 && p[7] == "review-context") route = new(ReviewV2RouteKind.ReviewContext, seller, reviewCase);
            else if (method == "POST" && p.Length == 8 && p[7] == "completions") route = new(ReviewV2RouteKind.Complete, seller, reviewCase);
            else if (method == "POST" && p.Length == 8 && p[7] == "decisions") route = new(ReviewV2RouteKind.Decide, seller, reviewCase);
            else if (method == "GET" && p.Length == 10 && p[7] == "completions" && p[9] == "context" && ReviewV2Syntax.Id(p[8], out var completion)) route = new(ReviewV2RouteKind.CompletionContext, seller, reviewCase, reference: completion);
            else if (method == "GET" && p.Length == 9 && p[7] == "operations" && ReviewV2Syntax.Id(p[8], out var operation)) route = new(ReviewV2RouteKind.CaseReceipt, seller, reviewCase, reference: operation);
        }
        else if (p.Length >= 6 && p[3] == "reviewer-enrollments" && ReviewV2Syntax.Id(p[4], out var enrollment))
        {
            if (method == "GET" && p.Length == 6 && p[5] == "transition-context") route = new(ReviewV2RouteKind.LifecycleContext, enrollment: enrollment);
            else if (method == "GET" && p.Length == 6 && p[5] == "confirmation-context") route = new(ReviewV2RouteKind.SecurityConfirmation, enrollment: enrollment);
            else if (method == "POST" && p.Length == 6 && p[5] == "transitions") route = new(ReviewV2RouteKind.Transition, enrollment: enrollment);
            else if (method == "GET" && p.Length == 7 && p[5] == "operations" && ReviewV2Syntax.Id(p[6], out var operation)) route = new(ReviewV2RouteKind.LifecycleReceipt, enrollment: enrollment, reference: operation);
        }
        return route is not null;
    }
    public static ReviewV2WireError? ParseRequest(ReviewV2Route route, string? contentType, ReadOnlyMemory<byte> body, out ReviewV2Command? command)
    {
        ArgumentNullException.ThrowIfNull(route); command = null;
        if (!route.IsPost) return body.IsEmpty ? null : ReviewV2WireError.InvalidRequest;
        var limit = route.Kind == ReviewV2RouteKind.Transition ? 4096 : 8192;
        if (body.Length > limit) return ReviewV2WireError.RequestTooLarge;
        if (!MediaTypeHeaderValue.TryParse(contentType, out var media) || !string.Equals(media.MediaType, "application/json", StringComparison.OrdinalIgnoreCase) ||
            media.Parameters.Count > 1 || media.Parameters.Any(p => !string.Equals(p.Name, "charset", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(p.Value?.Trim('"'), "utf-8", StringComparison.OrdinalIgnoreCase))) return ReviewV2WireError.UnsupportedMedia;
        if (!Document(body, limit, out var document)) return ReviewV2WireError.InvalidRequest;
        using (document)
        {
            var root = document!.RootElement;
            if (Text(root, "contractVersion") != "2" || !Id(root, "operationId", out var operation)) return ReviewV2WireError.InvalidRequest;
            if (route.Kind == ReviewV2RouteKind.Complete && Closed(root, "contractVersion", "operationId", "completionId", "binding", "findings") &&
                Id(root, "completionId", out var completion) && Binding(root.GetProperty("binding"), out var binding))
            {
                var array = root.GetProperty("findings"); var findings = new List<ReviewV2Finding>();
                if (array.ValueKind != JsonValueKind.Array || array.GetArrayLength() is < 1 or > 32) return ReviewV2WireError.InvalidRequest;
                foreach (var value in array.EnumerateArray())
                {
                    var code = Text(value, "criterionCode");
                    if (!Closed(value, "criterionCode", "outcome", "evidenceRef") || !ReviewV2Syntax.Code(code) || Text(value, "outcome") != "Satisfied" ||
                        !Id(value, "evidenceRef", out var reference)) return ReviewV2WireError.InvalidRequest;
                    findings.Add(new(code!, reference));
                }
                if (findings.Select(x => x.CriterionCode).Distinct(StringComparer.Ordinal).Count() != findings.Count ||
                    findings.Select(x => x.EvidenceReference).Distinct().Count() != findings.Count) return ReviewV2WireError.InvalidRequest;
                command = new ReviewV2CompletionCommand(route, operation, completion, binding!, findings);
            }
            else if (route.Kind == ReviewV2RouteKind.Decide && Closed(root, "contractVersion", "operationId", "binding", "command", "reasonCode", "completionId") &&
                Binding(root.GetProperty("binding"), out binding) && binding!.SellerRevision < long.MaxValue &&
                Named<VerificationCommand>(Text(root, "command"), out var action) && ReviewV2Syntax.Code(Text(root, "reasonCode")))
            {
                Guid? reference = null;
                if (action == VerificationCommand.Approve) { if (!Id(root, "completionId", out completion)) return ReviewV2WireError.InvalidRequest; reference = completion; }
                else if (root.GetProperty("completionId").ValueKind != JsonValueKind.Null) return ReviewV2WireError.InvalidRequest;
                command = new ReviewV2DecisionCommand(route, operation, binding, action, Text(root, "reasonCode")!, reference);
            }
            else if (route.Kind == ReviewV2RouteKind.Transition && Closed(root, "contractVersion", "operationId", "expectedRevision", "generation", "authorityBindingDigest", "action", "reasonCode", "identityAttestationRef", "mfaAttestationRef") &&
                Revision(root, "expectedRevision", out var revision, incremented: true) && Revision(root, "generation", out var generation, positive: true) &&
                ReviewV2Syntax.Digest(Text(root, "authorityBindingDigest")) && Named<ReviewerLifecycleAction>(Text(root, "action"), out var transition) && ReviewV2Syntax.Code(Text(root, "reasonCode")))
            {
                var needsIdentity = transition == ReviewerLifecycleAction.BindIdentity;
                var needsMfa = transition is ReviewerLifecycleAction.ValidateMfa or ReviewerLifecycleAction.Review or ReviewerLifecycleAction.Activate;
                if (!Proof(root.GetProperty("identityAttestationRef"), needsIdentity, out var identity) || !Proof(root.GetProperty("mfaAttestationRef"), needsMfa, out var mfa)) return ReviewV2WireError.InvalidRequest;
                command = new ReviewV2LifecycleCommand(route, operation, revision, generation, Text(root, "authorityBindingDigest")!, transition, Text(root, "reasonCode")!, identity, mfa);
            }
            return command is null ? ReviewV2WireError.InvalidRequest : null;
        }
    }
    private static bool Proof(JsonElement value, bool required, out ReviewV2AttestationReference? reference)
    {
        reference = null;
        if (!required) return value.ValueKind == JsonValueKind.Null;
        if (value.ValueKind != JsonValueKind.String || !ReviewV2AttestationReference.TryParse(value.GetString(), out var parsed)) return false;
        reference = parsed; return true;
    }
    private static bool Document(ReadOnlyMemory<byte> body, int limit, out JsonDocument? document)
    {
        document = null; if (body.IsEmpty || body.Length > limit) return false;
        try
        {
            var snapshot = body.ToArray(); // One bounded owned copy: both passes see identical bytes even if the caller reuses its buffer.
            _ = Utf8.GetCharCount(snapshot);
            var reader = new Utf8JsonReader(snapshot, new JsonReaderOptions { MaxDepth = 8 }); var names = new Stack<HashSet<string>>();
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.StartObject) names.Push(new(StringComparer.Ordinal));
                else if (reader.TokenType == JsonTokenType.EndObject) names.Pop();
                else if (reader.TokenType == JsonTokenType.PropertyName && (reader.ValueIsEscaped || !names.Peek().Add(reader.GetString()!))) return false;
            }
            document = JsonDocument.Parse(snapshot, new JsonDocumentOptions { MaxDepth = 8 }); return document.RootElement.ValueKind == JsonValueKind.Object || DisposeInvalid(document);
        }
        catch (Exception error) when (error is JsonException or DecoderFallbackException) { return false; }
    }
    private static bool DisposeInvalid(JsonDocument document) { document.Dispose(); return false; }
    private static bool Closed(JsonElement value, params string[] names) => value.ValueKind == JsonValueKind.Object && value.EnumerateObject().Count() == names.Length &&
        value.EnumerateObject().All(p => names.Contains(p.Name, StringComparer.Ordinal));
    private static string? Text(JsonElement value, string name) => value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var item) && item.ValueKind == JsonValueKind.String ? item.GetString() : null;
    private static bool Id(JsonElement value, string name, out Guid id) => ReviewV2Syntax.Id(Text(value, name), out id);
    private static bool Revision(JsonElement value, string name, out long revision, bool positive = false, bool incremented = false)
        => ReviewV2Syntax.Revision(Text(value, name), out revision, positive, incremented);
    private static bool Named<T>(string? value, out T result) where T : struct, Enum => Enum.TryParse(value, false, out result) && Enum.IsDefined(result) && result.ToString() == value;
    private static bool Binding(JsonElement value, out ReviewV2Binding? binding)
    {
        binding = null;
        if (!Closed(value, "sellerRevision", "inputRevision", "policyId", "policyVersion", "selectionRevision", "policyDigest", "bundleDigest") ||
            !Revision(value, "sellerRevision", out var seller) || !Revision(value, "inputRevision", out var input) || !Id(value, "policyId", out var policy) ||
            !Revision(value, "policyVersion", out var version, positive: true) || !Revision(value, "selectionRevision", out var selection) ||
            !ReviewV2Syntax.Digest(Text(value, "policyDigest")) || !ReviewV2Syntax.Digest(Text(value, "bundleDigest"))) return false;
        binding = new(seller, input, policy, version, selection, Text(value, "policyDigest")!, Text(value, "bundleDigest")!); return true;
    }
}
