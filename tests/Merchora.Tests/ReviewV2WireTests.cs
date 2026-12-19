using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Domain;
using Xunit;

namespace Merchora.Tests;

public sealed class ReviewV2WireTests
{
    internal static Guid G(int value) => Guid.Parse("00000000-0000-0000-0000-" + value.ToString("000000000000", CultureInfo.InvariantCulture));
    internal static readonly string CasePath = $"/api/admin/v2/seller-verifications/{G(1):D}/cases/{G(2):D}";
    internal static readonly string SecurityPath = $"/api/admin/v2/reviewer-enrollments/{G(3):D}";
    internal static byte[] Bytes(string value) => Encoding.UTF8.GetBytes(value);
    internal static byte[] Bytes(JsonNode value) => Bytes(value.ToJsonString());
    internal static string Reference(byte value) => Convert.ToBase64String(Enumerable.Repeat(value, 32).ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    internal static ReviewV2Route Route(string suffix = "/completions", string method = "POST", bool security = false)
    {
        Assert.True(ReviewV2Wire.TryRoute(method, (security ? SecurityPath : CasePath) + suffix, out var route)); return route!;
    }
    internal static JsonObject Binding() => new() { ["sellerRevision"] = "9007199254740993", ["inputRevision"] = "7", ["policyId"] = G(4).ToString("D"),
        ["policyVersion"] = "1", ["selectionRevision"] = "2", ["policyDigest"] = new string('a', 64), ["bundleDigest"] = new string('b', 64) };
    internal static JsonObject Completion() => new() { ["contractVersion"] = "2", ["operationId"] = G(5).ToString("D"), ["completionId"] = G(6).ToString("D"),
        ["binding"] = Binding(), ["findings"] = new JsonArray(new JsonObject { ["criterionCode"] = "fixture_identity", ["outcome"] = "Satisfied", ["evidenceRef"] = G(7).ToString("D") }) };
    internal static JsonObject Decision(string command = "Approve") => new() { ["contractVersion"] = "2", ["operationId"] = G(5).ToString("D"), ["binding"] = Binding(),
        ["command"] = command, ["reasonCode"] = "fixture_reason", ["completionId"] = command == "Approve" ? G(6).ToString("D") : null };
    internal static JsonObject Lifecycle(string action = "Review") => new() { ["contractVersion"] = "2", ["operationId"] = G(5).ToString("D"), ["expectedRevision"] = "9007199254740993",
        ["generation"] = "1", ["authorityBindingDigest"] = new string('c', 64), ["action"] = action, ["reasonCode"] = "fixture_reason",
        ["identityAttestationRef"] = action == "BindIdentity" ? Reference(1) : null,
        ["mfaAttestationRef"] = action is "ValidateMfa" or "Review" or "Activate" ? Reference(2) : null };
    internal static ReviewV2Command Parse(JsonObject body, ReviewV2Route? route = null)
    {
        Assert.Null(ReviewV2Wire.ParseRequest(route ?? Route(), "application/json", Bytes(body), out var command)); return Assert.IsAssignableFrom<ReviewV2Command>(command);
    }

    [Theory]
    [InlineData("0", 0L)] [InlineData("9007199254740993", 9007199254740993L)] [InlineData("9223372036854775807", long.MaxValue)]
    public void RevisionsAreExactDecimalInt64Values(string text, long value)
    {
        Assert.True(ReviewV2Syntax.Revision(text, out var actual)); Assert.Equal(value, actual);
        Assert.Equal(value != long.MaxValue, ReviewV2Syntax.Revision(text, out _, incremented: true));
        Assert.Equal(value > 0, ReviewV2Syntax.Revision(text, out _, positive: true));
    }
    [Theory]
    [InlineData("")] [InlineData("01")] [InlineData("-1")] [InlineData("+1")] [InlineData(" 1")] [InlineData("1\n")] [InlineData("1.0")]
    [InlineData("1e3")] [InlineData("9223372036854775808")] [InlineData("١")] [InlineData("1\0")] [InlineData(null)]
    public void NoncanonicalOrOverflowRevisionsDeny(string? value) => Assert.False(ReviewV2Syntax.Revision(value, out _));

    [Fact]
    public void ReferenceAndIdentifierSyntaxDoesNotConferAuthority()
    {
        Assert.True(ReviewV2AttestationReference.TryParse(Reference(3), out var reference)); Assert.Equal(Reference(3), reference.Value);
        foreach (var invalid in new[] { "", Reference(3) + "=", Reference(3) + "\n", new string('A', 42) + "B", new string('/', 43), "https://provider.test/proof" })
            Assert.False(ReviewV2AttestationReference.TryParse(invalid, out _));
        Assert.False(default(ReviewV2AttestationReference).IsInitialized); Assert.Throws<InvalidOperationException>(() => default(ReviewV2AttestationReference).Value);
        Assert.False(ReviewV2Syntax.Id(Guid.Empty.ToString("D"), out _)); Assert.False(ReviewV2Syntax.Id("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa".ToUpperInvariant(), out _));
        Assert.False(ReviewV2Syntax.Id(G(1).ToString("N"), out _)); Assert.False(ReviewV2Syntax.Digest(new string('A', 64)));
        Assert.DoesNotContain(reference.Value, reference.ToString());
    }

    [Theory]
    [InlineData("GET", "/review-context")] [InlineData("POST", "/completions")] [InlineData("POST", "/decisions")]
    [InlineData("GET", "/completions/00000000-0000-0000-0000-000000000006/context")] [InlineData("GET", "/operations/00000000-0000-0000-0000-000000000005")]
    public void BusinessPathsHaveOnlyTheirSpecifiedMethods(string method, string suffix)
    {
        var route = Route(suffix, method); Assert.Equal(ReviewV2Purpose.BusinessReview, route.Purpose);
        Assert.False(ReviewV2Wire.TryRoute("DELETE", CasePath + suffix, out _));
    }
    [Theory]
    [InlineData("GET", "/transition-context")] [InlineData("POST", "/transitions")] [InlineData("GET", "/operations/00000000-0000-0000-0000-000000000005")]
    public void SecurityPathsAreAPurposeBoundary(string method, string suffix) => Assert.Equal(ReviewV2Purpose.SecurityManagement, Route(suffix, method, true).Purpose);

    [Fact]
    public void RawPathAliasesQueriesAndGetBodiesDeny()
    {
        foreach (var invalid in new[] { CasePath + "/review-context?scope=other", CasePath + "/review-context/", CasePath.Replace("/cases/", "//cases/"),
            CasePath.Replace("/cases/", "/%63ases/") + "/review-context", CasePath + "/../review-context", "https://other.test" + CasePath + "/review-context",
            CasePath + "/review-context#fragment", CasePath.Replace("/v2/", "/v1/") + "/review-context", SecurityPath + "/reset-password" })
            Assert.False(ReviewV2Wire.TryRoute("GET", invalid, out _));
        var route = Route("/review-context", "GET");
        Assert.Null(ReviewV2Wire.ParseRequest(route, null, ReadOnlyMemory<byte>.Empty, out var empty)); Assert.Null(empty);
        Assert.Equal(ReviewV2WireError.InvalidRequest, ReviewV2Wire.ParseRequest(route, null, Bytes("{}"), out _));
    }

    [Fact]
    public void CompletionParsingCopiesDataAndPreservesLargeBindings()
    {
        var body = Bytes(Completion()); Assert.Null(ReviewV2Wire.ParseRequest(Route(), "application/json; charset=\"utf-8\"", body, out var parsed));
        Array.Fill(body, (byte)'x'); var command = Assert.IsType<ReviewV2CompletionCommand>(parsed);
        Assert.Equal(9007199254740993L, command.Binding.SellerRevision); Assert.Equal(G(7), command.Findings[0].EvidenceReference);
        Assert.DoesNotContain(command.OperationId.ToString(), command.ToString());
    }

    [Fact]
    public void ClosedFieldsVersionsAndNullsRejectTrustedSnapshotInjection()
    {
        var route = Route();
        foreach (var field in new[] { "actor", "tenantId", "scopeId", "assurance", "EvidenceId", "grant", "callbackUrl" })
        {
            var body = Completion(); body[field] = "untrusted"; Deny(body, route);
        }
        foreach (var version in new JsonNode?[] { null, JsonValue.Create(2), JsonValue.Create("1"), JsonValue.Create("02") })
        { var body = Completion(); body["contractVersion"] = version; Deny(body, route); }
        var numeric = Completion(); numeric["binding"]!["sellerRevision"] = 9007199254740993L; Deny(numeric, route);
        var nested = Completion(); nested["binding"]!["policyId"] = new JsonObject { ["value"] = G(4).ToString() }; Deny(nested, route);
        var missing = Completion(); missing.Remove("operationId"); Deny(missing, route);
    }
    private static void Deny(JsonObject body, ReviewV2Route route) { Assert.NotNull(ReviewV2Wire.ParseRequest(route, "application/json", Bytes(body), out var command)); Assert.Null(command); }

    [Fact]
    public void DuplicateEscapedAliasInvalidUtf8AndExcessDepthRejectWithoutPartialCommand()
    {
        var text = Completion().ToJsonString();
        foreach (var invalid in new[] { text.Replace("\"contractVersion\":\"2\"", "\"contractVersion\":\"2\",\"contractVersion\":\"2\""),
            text.Replace("\"operationId\"", "\"oper\\u0061tionId\""), text.Replace("\"sellerRevision\":\"9007199254740993\"", "\"sellerRevision\":\"1\",\"sellerRevision\":\"1\""),
            text + "{}", "[]", "null", "{\"extra\":" + new string('[', 9) + "0" + new string(']', 9) + "}" })
            Assert.Equal(ReviewV2WireError.InvalidRequest, ReviewV2Wire.ParseRequest(Route(), "application/json", Bytes(invalid), out _));
        var malformed = Bytes(text); malformed[2] = 255;
        Assert.Equal(ReviewV2WireError.InvalidRequest, ReviewV2Wire.ParseRequest(Route(), "application/json", malformed, out _));
    }

    [Fact]
    public void BodyAndMediaBoundsAreIndependentOfAnyContentLengthClaim()
    {
        Assert.Equal(ReviewV2WireError.RequestTooLarge, ReviewV2Wire.ParseRequest(Route(), "application/json", new byte[8193], out _));
        Assert.Equal(ReviewV2WireError.RequestTooLarge, ReviewV2Wire.ParseRequest(Route("/transitions", security: true), "application/json", new byte[4097], out _));
        foreach (var media in new[] { "text/plain", "application/json; charset=latin1", "application/json; charset=utf-8; charset=utf-8", "application/json; boundary=x" })
            Assert.Equal(ReviewV2WireError.UnsupportedMedia, ReviewV2Wire.ParseRequest(Route(), media, Bytes(Completion()), out _));
        var exact = Completion().ToJsonString(); var padded = exact + new string(' ', 8192 - Bytes(exact).Length);
        Assert.Null(ReviewV2Wire.ParseRequest(Route(), "APPLICATION/JSON", Bytes(padded), out _));
    }

    [Fact]
    public void FindingsHaveBoundedDistinctPublicReferencesAndOnlyPositiveOutcomes()
    {
        foreach (var outcome in new[] { "Unsatisfied", "Unresolved", "satisfied", "0" })
        { var body = Completion(); body["findings"]![0]!["outcome"] = outcome; Deny(body, Route()); }
        foreach (var count in new[] { 0, 33 })
        {
            var body = Completion(); body["findings"] = new JsonArray(Enumerable.Range(0, count).Select(i => (JsonNode)new JsonObject { ["criterionCode"] = "fixture_" + i,
                ["outcome"] = "Satisfied", ["evidenceRef"] = G(100 + i).ToString() }).ToArray()); Deny(body, Route());
        }
        var duplicate = Completion(); ((JsonArray)duplicate["findings"]!).Add(duplicate["findings"]![0]!.DeepClone()); Deny(duplicate, Route());
        var wrong = Completion(); wrong["findings"]![0]!["objectVersion"] = G(9).ToString(); Deny(wrong, Route());
    }

    [Theory]
    [InlineData("Approve")] [InlineData("Reject")] [InlineData("Suspend")] [InlineData("Reopen")]
    public void DecisionsHaveExplicitCompletionNullabilityAndIncrementBound(string action)
    {
        var route = Route("/decisions"); var parsed = Assert.IsType<ReviewV2DecisionCommand>(Parse(Decision(action), route)); Assert.Equal(action, parsed.Command.ToString());
        var wrong = Decision(action); wrong["completionId"] = action == "Approve" ? null : G(6).ToString(); Deny(wrong, route);
        wrong = Decision(action); wrong["binding"]!["sellerRevision"] = long.MaxValue.ToString(CultureInfo.InvariantCulture); Deny(wrong, route);
        wrong = Decision(action); wrong["command"] = "0"; Deny(wrong, route);
    }
    [Theory]
    [InlineData("BindIdentity")] [InlineData("ValidateMfa")] [InlineData("Review")] [InlineData("Activate")] [InlineData("Suspend")] [InlineData("Revoke")]
    public void LifecycleProofReferencesArePreconditionsOfTheExactAction(string action)
    {
        var route = Route("/transitions", security: true); var parsed = Assert.IsType<ReviewV2LifecycleCommand>(Parse(Lifecycle(action), route)); Assert.Equal(action, parsed.Action.ToString());
        var wrong = Lifecycle(action); wrong["identityAttestationRef"] = action == "BindIdentity" ? null : Reference(1); Deny(wrong, route);
        wrong = Lifecycle(action); wrong["generation"] = "0"; Deny(wrong, route);
        wrong = Lifecycle(action); wrong["expectedRevision"] = long.MaxValue.ToString(CultureInfo.InvariantCulture); Deny(wrong, route);
        wrong = Lifecycle(action); wrong["targetMfa"] = new JsonObject { ["assurance"] = "trusted" }; Deny(wrong, route);
    }

    internal static JsonObject CompletionReceipt() => new() { ["contractVersion"] = "2", ["kind"] = "Completion", ["replayed"] = false,
        ["receipt"] = new JsonObject { ["eventId"] = G(8).ToString(), ["operationId"] = G(5).ToString(), ["sellerId"] = G(1).ToString(), ["caseId"] = G(2).ToString(),
            ["completionId"] = G(6).ToString(), ["inputRevision"] = "7", ["recordedAt"] = "2026-12-16T00:00:00.123456Z" } };
    [Fact]
    public void ReceiptValidationBindsOriginalOperationTargetKindAndExactRevision()
    {
        var route = Route(); var command = Parse(Completion()); var response = CompletionReceipt();
        Assert.True(ReviewV2Wire.ValidateSuccess(route, Bytes(response), command)); Assert.False(ReviewV2Wire.ValidateSuccess(route, Bytes(response)));
        foreach (var field in new[] { "eventId", "operationId", "sellerId", "caseId", "completionId" })
        { var bad = CompletionReceipt(); bad["receipt"]![field] = Guid.Empty.ToString(); Assert.False(ReviewV2Wire.ValidateSuccess(route, Bytes(bad), command)); }
        var changed = CompletionReceipt(); changed["receipt"]!["operationId"] = G(99).ToString(); Assert.False(ReviewV2Wire.ValidateSuccess(route, Bytes(changed), command));
        changed = CompletionReceipt(); changed["receipt"]!["inputRevision"] = "8"; Assert.False(ReviewV2Wire.ValidateSuccess(route, Bytes(changed), command));
        changed = CompletionReceipt(); changed["receipt"]!["actorSubject"] = "private"; Assert.False(ReviewV2Wire.ValidateSuccess(route, Bytes(changed), command));
        response.Remove("replayed"); Assert.True(ReviewV2Wire.ValidateSuccess(Route("/operations/" + G(5), "GET"), Bytes(response)));
        response["replayed"] = true; Assert.False(ReviewV2Wire.ValidateSuccess(Route("/operations/" + G(5), "GET"), Bytes(response)));
    }

    [Fact]
    public void DecisionAndLifecycleReceiptsCannotSubstituteARevisionGenerationOrFamily()
    {
        foreach (var security in new[] { false, true })
        {
            var route = Route(security ? "/transitions" : "/decisions", security: security);
            var command = Parse(security ? Lifecycle("Suspend") : Decision("Reject"), route);
            var receipt = new JsonObject { ["eventId"] = G(8).ToString(), ["operationId"] = G(5).ToString(), ["revision"] = "9007199254740994" };
            if (security) { receipt["enrollmentId"] = G(3).ToString(); receipt["generation"] = "1"; receipt["recordedAt"] = "2026-12-16T00:00:00Z"; }
            else { receipt["sellerId"] = G(1).ToString(); receipt["caseId"] = G(2).ToString(); receipt["decidedAt"] = "2026-12-16T00:00:00Z"; }
            var body = new JsonObject { ["contractVersion"] = "2", ["kind"] = security ? "Lifecycle" : "Decision", ["receipt"] = receipt, ["replayed"] = true };
            Assert.True(ReviewV2Wire.ValidateSuccess(route, Bytes(body), command));
            receipt["revision"] = "9007199254740993"; Assert.False(ReviewV2Wire.ValidateSuccess(route, Bytes(body), command)); receipt["revision"] = "9007199254740994";
            if (security) { receipt["generation"] = "2"; Assert.False(ReviewV2Wire.ValidateSuccess(route, Bytes(body), command)); receipt["generation"] = "1"; }
            body.Remove("replayed"); Assert.True(ReviewV2Wire.ValidateSuccess(Route("/operations/" + G(5), "GET", security), Bytes(body)));
            body["kind"] = "Completion"; Assert.False(ReviewV2Wire.ValidateSuccess(Route("/operations/" + G(5), "GET", security), Bytes(body)));
        }
    }

    [Fact]
    public void CompletionInspectionOnlyOffersApprovalForTheKnownEffectiveReference()
    {
        var route = Route("/completions/" + G(6) + "/context", "GET");
        var body = new JsonObject { ["contractVersion"] = "2", ["sellerId"] = G(1).ToString(), ["caseId"] = G(2).ToString(),
            ["completionId"] = G(6).ToString(), ["state"] = "Effective", ["binding"] = Binding(),
            ["decisionOptions"] = new JsonArray(new JsonObject { ["command"] = "Approve", ["reasonCodes"] = new JsonArray("fixture_approve") }) };
        Assert.True(ReviewV2Wire.ValidateSuccess(route, Bytes(body)));
        body["state"] = "Missing"; Assert.False(ReviewV2Wire.ValidateSuccess(route, Bytes(body)));
        body["state"] = "Effective"; body["completionId"] = G(99).ToString(); Assert.False(ReviewV2Wire.ValidateSuccess(route, Bytes(body)));
        Assert.False(ReviewV2Wire.ValidateSuccess(route, Bytes(new JsonObject { ["contractVersion"] = "2" })));
    }

    [Fact]
    public void ContextsRejectPrivateFieldsInvalidReferencesAndInconsistentProofOptions()
    {
        var context = new JsonObject { ["contractVersion"] = "2", ["sellerId"] = G(1).ToString(), ["caseId"] = G(2).ToString(), ["status"] = "PendingVerification", ["binding"] = Binding(),
            ["criteria"] = new JsonArray(new JsonObject { ["criterionCode"] = "fixture_identity", ["evidenceRef"] = G(7).ToString(), ["allowedOutcomes"] = new JsonArray("Satisfied") }),
            ["completionRequired"] = true, ["decisionOptions"] = new JsonArray() };
        var route = Route("/review-context", "GET"); Assert.True(ReviewV2Wire.ValidateSuccess(route, Bytes(context)));
        context["decisionOptions"] = new JsonArray(new JsonObject { ["command"] = "Approve", ["reasonCodes"] = new JsonArray("fixture_approve") });
        Assert.False(ReviewV2Wire.ValidateSuccess(route, Bytes(context))); context["decisionOptions"] = new JsonArray();
        context["criteria"]![0]!["provenanceId"] = G(10).ToString(); Assert.False(ReviewV2Wire.ValidateSuccess(route, Bytes(context)));
        var security = new JsonObject { ["contractVersion"] = "2", ["enrollmentId"] = G(3).ToString(), ["generation"] = "1", ["revision"] = "0", ["state"] = "Requested",
            ["authorityBindingDigest"] = new string('a', 64), ["reconciliation"] = "Pending", ["actions"] = new JsonArray(new JsonObject { ["action"] = "BindIdentity",
                ["reasonCodes"] = new JsonArray("fixture_identity"), ["identityProofRequired"] = true, ["mfaProofRequired"] = false }) };
        route = Route("/transition-context", "GET", true); Assert.True(ReviewV2Wire.ValidateSuccess(route, Bytes(security)));
        security["actions"]![0]!["mfaProofRequired"] = true; Assert.False(ReviewV2Wire.ValidateSuccess(route, Bytes(security)));
        Assert.False(ReviewV2Wire.ValidateSuccess(route, new byte[16385]));
    }

    [Theory]
    [InlineData(400, "invalid_request")] [InlineData(401, "invalid_authentication")] [InlineData(403, "access_denied")] [InlineData(404, "resource_unavailable")]
    [InlineData(409, "binding_conflict")] [InlineData(409, "operation_conflict")] [InlineData(413, "request_too_large")] [InlineData(415, "unsupported_media")]
    [InlineData(429, "rate_limited")] [InlineData(503, "operation_unavailable")]
    public void ErrorsAreFixedClosedAndStatusBound(int status, string code)
    {
        var body = new JsonObject { ["error"] = code }; Assert.True(ReviewV2Wire.ValidateError(status, Bytes(body))); Assert.False(ReviewV2Wire.ValidateError(500, Bytes(body)));
        body["detail"] = "private"; Assert.False(ReviewV2Wire.ValidateError(status, Bytes(body)));
    }

    [Theory]
    [InlineData("2026-12-16T00:00:00Z", true)] [InlineData("2026-12-16T00:00:00.1Z", true)] [InlineData("2026-12-16T00:00:00.123456Z", true)]
    [InlineData("2026-12-16T00:00:00.1234567Z", false)] [InlineData("2026-12-16T00:00:00+00:00", false)] [InlineData("2026-02-30T00:00:00Z", false)]
    public void ReceiptTimesAreExactUtcAndNeverExceedDatabasePrecision(string value, bool expected) => Assert.Equal(expected, ReviewV2Syntax.Timestamp(value));
}
