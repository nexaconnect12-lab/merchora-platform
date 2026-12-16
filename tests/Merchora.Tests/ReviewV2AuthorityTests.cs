using System.Globalization;
using System.Text.Json.Nodes;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Domain;
using Xunit;
using static Merchora.Tests.ReviewV2WireTests;

namespace Merchora.Tests;

public sealed class ReviewV2AuthorityTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 0, 0, 0, TimeSpan.Zero);
    private static readonly IdentityKey Actor = OfflineReviewEligibilityTests.Identity("fixture-reviewer"), Target = OfflineReviewEligibilityTests.Identity("fixture-candidate");
    [Theory]
    [InlineData("review.read", ReviewV2Purpose.BusinessReview, ReviewCapability.Read, ReviewV2CaseDecisionPermission.None)]
    [InlineData("review.complete", ReviewV2Purpose.BusinessReview, ReviewCapability.Complete, ReviewV2CaseDecisionPermission.None)]
    [InlineData("review.decide", ReviewV2Purpose.BusinessReview, ReviewCapability.Decide, ReviewV2CaseDecisionPermission.None)]
    [InlineData("review.decision.suspend", ReviewV2Purpose.BusinessReview, ReviewCapability.None, ReviewV2CaseDecisionPermission.Suspend)]
    [InlineData("review.decision.reopen", ReviewV2Purpose.BusinessReview, ReviewCapability.None, ReviewV2CaseDecisionPermission.Reopen)]
    [InlineData("review.enrollment.manage", ReviewV2Purpose.SecurityManagement, ReviewCapability.ManageEnrollment, ReviewV2CaseDecisionPermission.None)]
    [InlineData("review.enrollment.approve", ReviewV2Purpose.SecurityManagement, ReviewCapability.ApproveEnrollment, ReviewV2CaseDecisionPermission.None)]
    [InlineData("review.authority.deny", ReviewV2Purpose.SecurityManagement, ReviewCapability.SuspendAuthority, ReviewV2CaseDecisionPermission.None)]
    public void ExactRoleMappingNeverCastsLegacyOrCrossPurposeBits(string role, ReviewV2Purpose purpose, ReviewCapability expected, ReviewV2CaseDecisionPermission decisions)
    {
        Assert.True(ReviewV2RoleMapping.TryMap(purpose, [role], out var mapped)); Assert.Equal(expected, mapped!.Capabilities); Assert.Equal(decisions, mapped.DecisionPermissions);
        Assert.False(ReviewV2RoleMapping.TryMap(purpose == ReviewV2Purpose.BusinessReview ? ReviewV2Purpose.SecurityManagement : ReviewV2Purpose.BusinessReview, [role], out _));
        Assert.False(ReviewV2RoleMapping.TryMap(ReviewV2Purpose.CandidateAttestation, [role], out _));
    }
    [Theory]
    [InlineData("verification.read")] [InlineData("verification.decide")] [InlineData("verification.suspend")] [InlineData("4")]
    [InlineData("Review.Read")] [InlineData("review.read\n")] [InlineData(" review.read")] [InlineData("realm-admin")] [InlineData("")] [InlineData(null)]
    public void UnknownAliasRealmAndNumericRolesDeny(string? role) => Assert.False(ReviewV2RoleMapping.TryMap(ReviewV2Purpose.BusinessReview, [role!], out _));

    [Fact]
    public void MappingCopiesSourceAndRequiresUniqueNonemptyBoundedRoleArrays()
    {
        string[] roles = ["review.read", "review.complete"]; Assert.True(ReviewV2RoleMapping.TryMap(ReviewV2Purpose.BusinessReview, roles, out var mapped));
        roles[0] = "review.enrollment.manage"; Assert.Equal(ReviewCapability.Read | ReviewCapability.Complete, mapped!.Capabilities);
        Assert.False(ReviewV2RoleMapping.TryMap(ReviewV2Purpose.BusinessReview, [], out _)); Assert.False(ReviewV2RoleMapping.TryMap(ReviewV2Purpose.BusinessReview, null, out _));
        Assert.False(ReviewV2RoleMapping.TryMap(ReviewV2Purpose.BusinessReview, ["review.read", "review.read"], out _));
        Assert.False(ReviewV2RoleMapping.TryMap(ReviewV2Purpose.BusinessReview, Enumerable.Repeat("review.read", 33), out _));
        Assert.False(ReviewV2RoleMapping.TryMap((ReviewV2Purpose)99, ["review.read"], out _));
        Assert.True(ReviewV2RoleMapping.TryMap(ReviewV2Purpose.SecurityManagement, ["review.enrollment.manage"], out var security));
        Assert.False(security!.Capabilities.HasFlag(ReviewCapability.Read));
        Assert.Equal(3, Enum.GetValues<ReviewV2Purpose>().Select(ReviewV2Profile.For).Select(p => p.Client).Distinct().Count());
        Assert.Equal(3, Enum.GetValues<ReviewV2Purpose>().Select(ReviewV2Profile.For).Select(p => p.Audience).Distinct().Count());
    }

    private static string Hash(ReviewV2Command command, IdentityKey? actor = null)
    { Assert.True(ReviewV2Canonical.TryCommand(command, actor ?? Actor, out var hash)); return hash!; }
    [Fact]
    public void CommandFormatOneHasAStableIndependentGoldenVector()
    {
        Assert.Equal("9c2c8dc06290f98858e6ba066f9a0ec66ee08c4070e57064e0aec5b8c7119c73", Hash(Parse(Completion())));
    }
    [Fact]
    public void CanonicalCommandsIgnoreJsonOrderWhitespaceAndFindingOrderButBindEveryImmutableFact()
    {
        var body = Completion(); var second = new JsonObject { ["criterionCode"] = "fixture_second", ["outcome"] = "Satisfied", ["evidenceRef"] = G(10).ToString() };
        ((JsonArray)body["findings"]!).Add(second); var first = Hash(Parse(body));
        var reordered = new JsonObject(); foreach (var item in body.Reverse()) reordered[item.Key] = item.Value?.DeepClone();
        var list = (JsonArray)reordered["findings"]!; var item0 = list[0]!.DeepClone(); list[0] = list[1]!.DeepClone(); list[1] = item0;
        Assert.Equal(first, Hash(Parse(reordered)));
        var changed = (JsonObject)body.DeepClone(); changed["binding"]!["inputRevision"] = "8"; Assert.NotEqual(first, Hash(Parse(changed)));
        changed = (JsonObject)body.DeepClone(); changed["operationId"] = G(99).ToString(); Assert.NotEqual(first, Hash(Parse(changed)));
        changed = (JsonObject)body.DeepClone(); changed["findings"]![0]!["evidenceRef"] = G(98).ToString(); Assert.NotEqual(first, Hash(Parse(changed)));
        Assert.NotEqual(first, Hash(Parse(body), Actor with { Subject = "another-subject" }));
        var differentRoute = CasePath.Replace(G(2).ToString(), G(99).ToString()) + "/completions";
        Assert.True(ReviewV2Wire.TryRoute("POST", differentRoute, out var route)); Assert.NotEqual(first, Hash(Parse(body, route)));
        Assert.False(ReviewV2Canonical.TryCommand(null, Actor, out _)); Assert.False(ReviewV2Canonical.TryCommand(Parse(body), new("", ""), out _));
    }

    [Fact]
    public void FreshProofReferencesMayChangeWithoutChangingTheOriginalLifecycleCommand()
    {
        var route = Route("/transitions", security: true); var body = Lifecycle(); var first = Hash(Parse(body, route));
        body["mfaAttestationRef"] = Reference(4); Assert.Equal(first, Hash(Parse(body, route)));
        body["generation"] = "2"; Assert.NotEqual(first, Hash(Parse(body, route)));
        body = Lifecycle(); body["authorityBindingDigest"] = new string('d', 64); Assert.NotEqual(first, Hash(Parse(body, route)));
        Assert.NotEqual(first, Hash(Parse(Decision("Reject"), Route("/decisions"))));
    }

    private static (ReviewerEnrollment Enrollment, ReviewAuthority Authority) Root()
    {
        var a = OfflineReviewEligibilityTests.Authority();
        return (new(a.EnrollmentId, a.Generation, a.Actor, a.HumanReference, a.ScopeId, a.State, a.LifecycleRevision,
            OfflineReviewEligibilityTests.Identity("fixture-proposer"), G(61), Now.AddMinutes(-1), null, null), a);
    }
    [Fact]
    public void SemanticAuthorityPinsSeparateProspectiveGrantFromMutableLifecycleAndStorage()
    {
        var (enrollment, authority) = Root(); Assert.True(ReviewV2Canonical.TryAuthority(enrollment, authority, ReviewV2CaseDecisionPermission.Suspend, out var first));
        var changedEnrollment = enrollment with { Revision = 5, State = ReviewerEnrollmentState.Suspended, MfaValidatedAt = null, ReauthenticateAfter = Now };
        Assert.True(ReviewV2Canonical.TryAuthority(changedEnrollment, authority with { LifecycleRevision = 5, State = ReviewerEnrollmentState.Suspended, Active = false }, ReviewV2CaseDecisionPermission.Suspend, out var changed));
        Assert.NotEqual(first!.ContextDigest, changed!.ContextDigest); Assert.Equal(first.ProspectiveGrantDigest, changed.ProspectiveGrantDigest);
        Assert.True(ReviewV2Canonical.TryAuthority(enrollment, authority with { GrantRevision = 4 }, ReviewV2CaseDecisionPermission.Suspend, out changed));
        Assert.NotEqual(first.ProspectiveGrantDigest, changed!.ProspectiveGrantDigest);
        Assert.True(ReviewV2Canonical.TryAuthority(enrollment, authority, ReviewV2CaseDecisionPermission.Reopen, out changed)); Assert.NotEqual(first.ContextDigest, changed!.ContextDigest);
        Assert.False(ReviewV2Canonical.TryAuthority(enrollment with { Generation = 2 }, authority, ReviewV2CaseDecisionPermission.None, out _));
        Assert.False(ReviewV2Canonical.TryAuthority(enrollment, authority, (ReviewV2CaseDecisionPermission)4, out _));
    }

    [Fact]
    public void SemanticPinsNormalizeUtcAndSetOrderAndDoNotDependOnCurrentCulture()
    {
        var (enrollment, authority) = Root(); var actor = authority.Actor;
        var c = OfflineReviewEligibilityTests.Conflicts(actor, profiles: [G(80), G(81)], sellers: [G(82), G(83)]);
        var first = authority with { Conflicts = c };
        var second = first with { ValidFrom = first.ValidFrom.ToOffset(TimeSpan.FromHours(8)), ValidUntil = first.ValidUntil.ToOffset(TimeSpan.FromHours(8)),
            CoverageValidUntil = first.CoverageValidUntil.ToOffset(TimeSpan.FromHours(8)), Conflicts = OfflineReviewEligibilityTests.Conflicts(actor, profiles: [G(81), G(80)], sellers: [G(83), G(82)]) };
        Assert.True(ReviewV2Canonical.TryAuthority(enrollment, first, ReviewV2CaseDecisionPermission.None, out var baseline));
        var culture = CultureInfo.CurrentCulture;
        try { CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR"); Assert.True(ReviewV2Canonical.TryAuthority(enrollment, second, ReviewV2CaseDecisionPermission.None, out var result)); Assert.Equal(baseline, result); }
        finally { CultureInfo.CurrentCulture = culture; }
    }

    private static ReviewV2CallerFacts Caller(ReviewV2Purpose purpose = ReviewV2Purpose.BusinessReview)
    {
        Assert.True(ReviewV2RoleMapping.TryMap(purpose, purpose == ReviewV2Purpose.BusinessReview ? ["review.read"] : ["review.enrollment.manage"], out var roles));
        var profile = ReviewV2Profile.For(purpose);
        return new(Actor, purpose, profile.Client, profile.Audience, new('a', 64), VerificationDecisionPolicy.RequiredAssurance, Now.AddMinutes(-1), Now.AddMinutes(-1), Now.AddMinutes(4), roles!);
    }
    [Fact]
    public void AuthorityPortQueriesRequireExactPurposeMetadataButDoNotAuthenticateAnyone()
    {
        var command = Parse(Completion()); var caller = Caller(); var query = new ReviewV2AuthorityQuery(command.Route, caller, Now, Hash(command));
        Assert.True(ReviewV2PortChecks.AuthorityQuery(query));
        foreach (var bad in new[] { caller with { Client = "fixture-admin-web" }, caller with { Audience = "merchora-admin-api" }, caller with { Assurance = "password" },
            caller with { SessionDigest = "raw-session" }, caller with { AuthenticatedAt = Now.AddSeconds(-331) }, caller with { ExpiresAt = Now.AddHours(1) },
            caller with { Purpose = ReviewV2Purpose.CandidateAttestation } }) Assert.False(ReviewV2PortChecks.AuthorityQuery(query with { Caller = bad }));
        Assert.False(ReviewV2PortChecks.AuthorityQuery(query with { OperationBindingDigest = null }));
        Assert.True(ReviewV2PortChecks.AuthorityQuery(new(Route("/transition-context", "GET", true), Caller(ReviewV2Purpose.SecurityManagement), Now, null)));
        Assert.False(ReviewV2PortChecks.AuthorityQuery(query with { Caller = Caller(ReviewV2Purpose.SecurityManagement) }));
        Assert.True(ReviewV2PortChecks.AuthorityQuery(query with { Caller = caller with { AuthenticatedAt = Now.AddSeconds(-330) } }));
    }

    private static ReviewV2AttestationQuery Proof(ReviewerLifecycleAction action = ReviewerLifecycleAction.Review)
    {
        Assert.True(ReviewV2AttestationReference.TryParse(Reference(3), out var reference));
        return new(reference, new(Actor, new('a', 64), Target, G(60), G(61), G(3), 1, 2, new('b', 64), G(5), action, new('c', 64)), Now, null);
    }
    private static ReviewV2TargetMfaAttestation Mfa(ReviewV2AttestationQuery query)
    {
        var profile = ReviewV2Profile.For(ReviewV2Purpose.CandidateAttestation);
        return new(query.Binding, G(70), profile.Client, profile.Audience, VerificationDecisionPolicy.RequiredAssurance, Now.AddMinutes(-1), Now.AddMinutes(4), Now, Now.AddMinutes(2), false);
    }
    [Fact]
    public void CandidateMfaAttestationsCannotBeRewrittenOrReplayedAcrossBindings()
    {
        var query = Proof(); var mfa = Mfa(query); Assert.True(ReviewV2PortChecks.TargetMfa(query, mfa));
        foreach (var bad in new[] { mfa with { SourceClient = "fixture-review-security-web-v2" }, mfa with { SourceAudience = "merchora-review-security-api-v2" },
            mfa with { Withdrawn = true }, mfa with { AuthenticatedAt = Now.AddMinutes(-6) }, mfa with { ValidUntil = Now },
            mfa with { ValidUntil = Now.AddMinutes(2).AddTicks(1) }, mfa with { SourceExpiresAt = Now.AddSeconds(30) },
            mfa with { Binding = query.Binding with { Generation = 2 } }, mfa with { Binding = query.Binding with { OperatorSessionDigest = new('d', 64) } } })
            Assert.False(ReviewV2PortChecks.TargetMfa(query, bad));
        Assert.False(ReviewV2PortChecks.TargetMfa(query with { ReauthenticateAfter = mfa.AuthenticatedAt }, mfa));
        Assert.True(ReviewV2PortChecks.TargetMfa(query with { ReauthenticateAfter = mfa.AuthenticatedAt.AddTicks(-1) }, mfa));
        Assert.False(ReviewV2PortChecks.TargetMfa(query with { Reference = default }, mfa)); Assert.False(ReviewV2PortChecks.TargetMfa(query with { Binding = null! }, mfa));
        Assert.False(typeof(VerificationAuthentication).IsAssignableFrom(typeof(ReviewV2TargetMfaAttestation)));
    }
    [Fact]
    public void IdentityAndMfaProofFactsAreDistinctAndExpiryNeverBecomesSuccessfulResolution()
    {
        var query = Proof(ReviewerLifecycleAction.BindIdentity); var fact = new ReviewV2IdentityAttestation(query.Binding, G(70), G(71), Now.AddMinutes(-1), Now.AddMinutes(1), false);
        Assert.True(ReviewV2PortChecks.IdentityAttestation(query, fact));
        Assert.False(ReviewV2PortChecks.IdentityAttestation(query, fact with { SourceEnrollmentId = Guid.Empty }));
        Assert.False(ReviewV2PortChecks.IdentityAttestation(query, fact with { ValidUntil = Now }));
        Assert.False(ReviewV2PortChecks.IdentityAttestation(query, fact with { Binding = query.Binding with { Target = Actor } }));
        Assert.False(ReviewV2PortChecks.IdentityAttestation(Proof(), fact)); Assert.False(ReviewV2PortChecks.TargetMfa(query, Mfa(query)));
        foreach (var status in Enum.GetValues<ReviewV2PortStatus>().Where(x => x != ReviewV2PortStatus.Available))
        { var failure = ReviewV2PortResult<ReviewV2IdentityAttestation>.Failure(status); Assert.Equal(status, failure.Status); Assert.Null(failure.Facts); }
        Assert.Throws<ArgumentException>(() => ReviewV2PortResult<ReviewV2IdentityAttestation>.Failure(ReviewV2PortStatus.Available));
        Assert.Throws<ArgumentNullException>(() => ReviewV2PortResult<ReviewV2IdentityAttestation>.Available(null!));
        Assert.Same(fact, ReviewV2PortResult<ReviewV2IdentityAttestation>.Available(fact).Facts); // An envelope is not proof of authenticity.
    }
    [Fact]
    public void SupplierContractsCopyBoundedReferencesAndRequireExplicitSourceRevisions()
    {
        var source = new ReviewV2SupplierQuery(Actor, G(10), 1, G(11), G(12), 1, G(1), G(2), G(13), 0, 9007199254740993);
        Assert.True(ReviewV2PortChecks.SupplierQuery(source)); Assert.False(ReviewV2PortChecks.SupplierQuery(source with { ServiceEnrollmentId = Guid.Empty }));
        Assert.False(ReviewV2PortChecks.SupplierQuery(source with { SourceVersion = 0 })); Assert.False(ReviewV2PortChecks.SupplierQuery(source with { ExpectedInputRevision = long.MaxValue }));
        ReviewV2SuppliedEvidence[] array = [new(G(7), OfflineReviewEligibilityTests.Evidence())]; var projection = new ReviewV2SupplierProjection(source, array, Now.AddMinutes(1));
        array[0] = new(G(99), array[0].Evidence with { Withdrawn = true }); Assert.Equal(G(7), projection.Evidence[0].PublicReference); Assert.False(projection.Evidence[0].Evidence.Withdrawn);
        Assert.Throws<ArgumentException>(() => new ReviewV2SupplierProjection(source, Enumerable.Repeat(array[0], 33), Now));
        Assert.Throws<ArgumentException>(() => new ReviewV2SupplierProjection(source, [array[0], array[0]], Now));
        Assert.Empty(new ReviewV2SupplierProjection(source, [], Now).Evidence); // Explicit withdrawal may project an empty bundle.
        foreach (var contract in new[] { typeof(IReviewAuthorityLoader), typeof(IReviewAttestationResolver), typeof(IReviewInputSupplier) })
        {
            Assert.True(contract.IsInterface); Assert.DoesNotContain(contract.Assembly.GetTypes(), t => !t.IsInterface && contract.IsAssignableFrom(t));
        }
        foreach (var value in new object[] { source, projection, array[0], Proof(), Mfa(Proof()), Caller(), ReviewV2PortResult<ReviewV2SupplierProjection>.Available(projection) })
        { Assert.DoesNotContain(Actor.Issuer, value.ToString()!); Assert.DoesNotContain(Reference(3), value.ToString()!); Assert.DoesNotContain("fixture-candidate", value.ToString()!); }
    }
}
