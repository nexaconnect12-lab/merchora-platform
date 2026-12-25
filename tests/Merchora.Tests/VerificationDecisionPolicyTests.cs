using Merchora.Application;
using Merchora.Domain;
using Xunit;

namespace Merchora.Tests;

public sealed class VerificationDecisionPolicyTests
{
    private const string AdminIssuer = "https://identity.test/realms/admin", PublicIssuer = "https://identity.test/realms/public";
    private const VerificationPermission All = VerificationPermission.Read | VerificationPermission.Decide |
        VerificationPermission.Suspend | VerificationPermission.Reopen;
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 0, 0, 0, TimeSpan.Zero);
    private static readonly IdentityKey Actor = new(AdminIssuer, "reviewer"), Peer = new(AdminIssuer, "peer");
    private static readonly Guid Seller = Guid.Parse("00000000-0000-0000-0000-000000000001"),
        Case = Guid.Parse("00000000-0000-0000-0000-000000000002"), Tenant = Guid.Parse("00000000-0000-0000-0000-000000000003"),
        Owner = Guid.Parse("00000000-0000-0000-0000-000000000004"), Submitter = Guid.Parse("00000000-0000-0000-0000-000000000005"),
        Operation = Guid.Parse("00000000-0000-0000-0000-000000000006");
    private static readonly VerificationReasonCatalog Reasons = new(Enum.GetValues<VerificationCommand>()
        .Select(command => new VerificationReasonRule(Reason(command), command)));
    private static string Reason(VerificationCommand command) => "fixture_" + command.ToString().ToLowerInvariant();
    private static VerificationDecisionPolicy Policy(VerificationReasonCatalog? reasons = null)
        => new(AdminIssuer, PublicIssuer, "admin-api", "admin-web", reasons ?? Reasons);
    private static VerificationAuthentication Authentication() => new(Actor, "admin-api", "admin-web",
        VerificationDecisionPolicy.RequiredAssurance, Now.AddMinutes(-1), Now.AddMinutes(-1), Now.AddMinutes(4), true, true, All);
    private static VerificationGrant Grant() => new(Actor, true, 3, All);
    private static VerificationConflictDeclaration Declaration(IdentityKey? actor = null, IdentityKey? peer = null,
        bool active = true, bool reviewed = true, long revision = 2, IEnumerable<Guid>? profiles = null, IEnumerable<Guid>? sellers = null)
        => new(actor ?? Actor, peer ?? Peer, active, reviewed, revision, profiles ?? [], sellers ?? []);
    private static VerificationCase Target(SellerVerificationStatus status = SellerVerificationStatus.PendingVerification)
        => new(Seller, Case, Tenant, Owner, Submitter, status, 7, true, true);
    private static VerificationDecisionRequest Request(VerificationCommand command = VerificationCommand.Approve)
        => new(Operation, Seller, Case, 7, command, Reason(command));
    private static VerificationDecisionEvaluation Evaluate(VerificationDecisionRequest? request = null, VerificationCase? target = null,
        VerificationAuthentication? auth = null, VerificationGrant? grant = null, VerificationConflictDeclaration? declaration = null,
        DateTimeOffset? now = null) => Policy().Evaluate(request ?? Request(), target ?? Target(), auth ?? Authentication(),
            grant ?? Grant(), declaration ?? Declaration(), now ?? Now);
    private static void Denied(VerificationDecisionEvaluation result, VerificationDecisionError error)
    {
        Assert.False(result.Allowed); Assert.Equal(error, result.Error); Assert.Null(result.Proposal);
    }

    public static IEnumerable<object[]> Transitions()
    {
        var expected = new Dictionary<(SellerVerificationStatus, VerificationCommand), SellerVerificationStatus>
        {
            [(SellerVerificationStatus.PendingVerification, VerificationCommand.Approve)] = SellerVerificationStatus.Verified,
            [(SellerVerificationStatus.PendingVerification, VerificationCommand.Reject)] = SellerVerificationStatus.Rejected,
            [(SellerVerificationStatus.Verified, VerificationCommand.Suspend)] = SellerVerificationStatus.Suspended,
            [(SellerVerificationStatus.Rejected, VerificationCommand.Reopen)] = SellerVerificationStatus.PendingVerification,
            [(SellerVerificationStatus.Suspended, VerificationCommand.Reopen)] = SellerVerificationStatus.PendingVerification
        };
        foreach (var state in Enum.GetValues<SellerVerificationStatus>())
        foreach (var command in Enum.GetValues<VerificationCommand>())
            yield return [state, command, expected.TryGetValue((state, command), out var target) ? (int)target : -1];
    }

    [Theory, MemberData(nameof(Transitions))]
    public void CompleteTransitionMatrixReturnsOnlyFiveProposals(SellerVerificationStatus state, VerificationCommand command, int next)
    {
        var target = Target(state);
        var result = Evaluate(Request(command), target);
        if (next < 0) { Denied(result, VerificationDecisionError.InvalidTransition); return; }
        Assert.True(result.Allowed); Assert.Null(result.Error);
        var proposal = Assert.IsType<VerificationDecisionProposal>(result.Proposal);
        Assert.Equal((SellerVerificationStatus)next, proposal.NextStatus);
        Assert.Equal(state, proposal.PreviousStatus); Assert.Equal(state, target.Status); Assert.Equal(7, target.Revision);
        Assert.Equal(7, proposal.ExpectedRevision); Assert.Equal(8, proposal.NextRevision);
        Assert.Equal(Operation, proposal.OperationId); Assert.Equal(Actor, proposal.Actor);
        Assert.Equal(Seller, proposal.SellerId); Assert.Equal(Case, proposal.CaseId); Assert.Equal(Tenant, proposal.TenantId);
        Assert.Equal(3, proposal.GrantRevision); Assert.Equal(2, proposal.ConflictDeclarationRevision);
        Assert.Equal(Now, proposal.DecidedAt); Assert.Equal(Now.AddMinutes(-1), proposal.AuthenticatedAt);
    }

    [Fact]
    public void PersistedStatusesAndExistingEntitiesAreUnchanged()
    {
        Assert.Equal(new[] { 0, 1, 2, 3 }, Enum.GetValues<SellerVerificationStatus>().Select(value => (int)value));
        var seller = new SellerProfile(Owner, Now);
        var store = new Store(Tenant, "Fixture", "fixture-store", Now);
        Assert.True(Evaluate().Allowed);
        Assert.Equal(SellerVerificationStatus.PendingVerification, seller.VerificationStatus);
        Assert.Equal(StorePublicationStatus.Unpublished, store.PublicationStatus);
    }

    [Fact]
    public void UnconfiguredAndUnknownOrWrongCommandReasonsFailClosed()
    {
        Denied(Policy(VerificationReasonCatalog.Empty).Evaluate(Request(), Target(), Authentication(), Grant(), Declaration(), Now),
            VerificationDecisionError.UnsupportedReason);
        foreach (var code in new[] { "", "fixture_reject", "FIXTURE_APPROVE", " fixture_approve", "fixture_approve\n", "private text", new string('a', 65), "unknown" })
            Denied(Evaluate(Request() with { ReasonCode = code }), VerificationDecisionError.UnsupportedReason);
        Assert.Throws<ArgumentException>(() => new VerificationReasonCatalog([new("same", VerificationCommand.Approve), new("same", VerificationCommand.Reject)]));
        Assert.Throws<ArgumentException>(() => new VerificationReasonCatalog([new("bad code", VerificationCommand.Approve)]));
        Assert.Throws<ArgumentException>(() => new VerificationReasonCatalog([new("known", (VerificationCommand)99)]));
        Assert.Throws<ArgumentException>(() => new VerificationReasonCatalog([new("1code", VerificationCommand.Approve)]));
        var boundaryCode = new string('a', 64);
        Assert.True(Evaluate(Request() with { ReasonCode = boundaryCode }) is { Error: VerificationDecisionError.UnsupportedReason });
        Assert.True(Policy(new([new(boundaryCode, VerificationCommand.Approve)])).Evaluate(Request() with { ReasonCode = boundaryCode },
            Target(), Authentication(), Grant(), Declaration(), Now).Allowed);
    }

    [Fact]
    public void PublicWrongOrAmbiguousAuthenticationCannotSupplyTrustedAdminFacts()
    {
        var current = Authentication();
        foreach (var bad in new[] { current with { Actor = new(PublicIssuer, Actor.Subject) },
            current with { Actor = new(AdminIssuer.ToUpperInvariant(), Actor.Subject) },
            current with { Actor = new(AdminIssuer, " reviewer") }, current with { Audience = "merchora-api" },
            current with { AuthorizedParty = "seller-web" }, current with { HumanBrowserAuthentication = false },
            current with { UnambiguousClaims = false } })
            Denied(Evaluate(auth: bad), VerificationDecisionError.InvalidAuthentication);
        Denied(Policy().Evaluate(Request(), Target(), null, Grant(), Declaration(), Now), VerificationDecisionError.InvalidAuthentication);
        Assert.Throws<ArgumentException>(() => new VerificationDecisionPolicy(PublicIssuer, PublicIssuer, "a", "c", Reasons));
        Assert.Throws<ArgumentException>(() => new VerificationDecisionPolicy("https://IDENTITY.test:443/realms/public", PublicIssuer, "a", "c", Reasons));
        Assert.Throws<ArgumentException>(() => new VerificationDecisionPolicy("http://identity.test/realms/admin", PublicIssuer, "a", "c", Reasons));
        foreach (var bad in new[] { AdminIssuer + "/nested", AdminIssuer + "?x=1", AdminIssuer + "#fragment",
            "https://user@identity.test/realms/admin", "https://identity.test/realms/%61dmin" })
            Assert.Throws<ArgumentException>(() => new VerificationDecisionPolicy(bad, PublicIssuer, "a", "c", Reasons));
    }

    [Theory]
    [InlineData("freshness", 0, true)]
    [InlineData("freshness", 1, false)]
    [InlineData("future", 0, true)]
    [InlineData("future", 1, false)]
    [InlineData("expiry", 0, true)]
    [InlineData("expiry", 1, false)]
    [InlineData("lifetime", 0, true)]
    [InlineData("lifetime", 1, false)]
    [InlineData("issued-future", 0, true)]
    [InlineData("issued-future", 1, false)]
    public void AssuranceTimeBoundariesAreExact(string boundary, int ticks, bool allowed)
    {
        var skew = VerificationDecisionPolicy.ClockTolerance;
        var age = VerificationDecisionPolicy.AuthenticationLifetime;
        var delta = TimeSpan.FromTicks(ticks);
        var auth = boundary switch
        {
            "freshness" => Authentication() with { AuthenticatedAt = Now - age - skew - delta },
            "future" => Authentication() with { IssuedAt = Now, AuthenticatedAt = Now + skew + delta },
            "expiry" => Authentication() with { IssuedAt = Now.AddMinutes(-5), ExpiresAt = Now - skew - delta, AuthenticatedAt = Now.AddMinutes(-5) },
            "lifetime" => Authentication() with { ExpiresAt = Now.AddMinutes(4) + delta },
            "issued-future" => Authentication() with { IssuedAt = Now + skew + delta, ExpiresAt = Now.AddMinutes(5) + skew + delta, AuthenticatedAt = Now },
            _ => throw new InvalidOperationException()
        };
        var result = Evaluate(auth: auth);
        if (allowed) Assert.True(result.Allowed); else Denied(result, VerificationDecisionError.InvalidAssurance);
    }

    [Fact]
    public void MissingOrDowngradedAssuranceAndInvalidTemporalOrderingDeny()
    {
        var current = Authentication();
        foreach (var bad in new[] { current with { Assurance = "1" }, current with { Assurance = "" },
            current with { AuthenticatedAt = null }, current with { IssuedAt = null }, current with { ExpiresAt = null },
            current with { ExpiresAt = current.IssuedAt }, current with { AuthenticatedAt = Now, IssuedAt = Now.AddMinutes(-2), ExpiresAt = Now.AddMinutes(3) } })
            Denied(Evaluate(auth: bad), VerificationDecisionError.InvalidAssurance);
        var clock = new FixedClock(Now);
        Assert.True(Evaluate(now: clock.GetUtcNow()).Allowed);
        clock.Advance(TimeSpan.FromMinutes(6));
        Denied(Evaluate(now: clock.GetUtcNow()), VerificationDecisionError.InvalidAssurance);
        Assert.Equal(TimeSpan.Zero, Evaluate(now: Now.ToOffset(TimeSpan.FromHours(8))).Proposal!.DecidedAt.Offset);
    }

    [Fact]
    public void GrantsRequireActorReadAndSpecificCommandOnBothSidesAndRemainRevocable()
    {
        foreach (var command in Enum.GetValues<VerificationCommand>())
        {
            var target = command switch { VerificationCommand.Suspend => Target(SellerVerificationStatus.Verified),
                VerificationCommand.Reopen => Target(SellerVerificationStatus.Suspended), _ => Target() };
            foreach (var permission in new[] { VerificationPermission.None, VerificationPermission.Read, All & ~VerificationPermission.Read, (VerificationPermission)128 })
            {
                Denied(Evaluate(Request(command), target, grant: Grant() with { Permissions = permission }), VerificationDecisionError.AccessDenied);
                Denied(Evaluate(Request(command), target, auth: Authentication() with { ClientPermissions = permission }), VerificationDecisionError.AccessDenied);
            }
        }
        foreach (var bad in new[] { Grant() with { Active = false }, Grant() with { Revision = -1 },
            Grant() with { Actor = new(PublicIssuer, Actor.Subject) }, Grant() with { Actor = new(AdminIssuer, "Reviewer") } })
            Denied(Evaluate(grant: bad), VerificationDecisionError.AccessDenied);
        Denied(Policy().Evaluate(Request(), Target(), Authentication(), null, Declaration(), Now), VerificationDecisionError.AccessDenied);
        Assert.True(Evaluate().Allowed); Denied(Evaluate(grant: Grant() with { Active = false }), VerificationDecisionError.AccessDenied);
        var decisionOnly = VerificationPermission.Read | VerificationPermission.Decide;
        Denied(Evaluate(Request(VerificationCommand.Suspend), Target(SellerVerificationStatus.Verified),
            grant: Grant() with { Permissions = decisionOnly }), VerificationDecisionError.AccessDenied);
        Denied(Evaluate(Request(VerificationCommand.Reopen), Target(SellerVerificationStatus.Rejected),
            auth: Authentication() with { ClientPermissions = decisionOnly }), VerificationDecisionError.AccessDenied);
    }

    [Fact]
    public void ConflictCoverageRequiresIndependentReviewAndExactActor()
    {
        foreach (var bad in new[] { Declaration(active: false), Declaration(reviewed: false), Declaration(revision: -1),
            Declaration(actor: new(PublicIssuer, Actor.Subject)), Declaration(peer: Actor), Declaration(peer: new(PublicIssuer, Peer.Subject)),
            Declaration(profiles: [Guid.Empty]), Declaration(sellers: [Guid.Empty]) })
            Denied(Evaluate(declaration: bad), VerificationDecisionError.ConflictDeclarationRequired);
        Denied(Policy().Evaluate(Request(), Target(), Authentication(), Grant(), null, Now), VerificationDecisionError.ConflictDeclarationRequired);
        // No email field or subject-only public/admin comparison can manufacture a link.
        Assert.True(Evaluate(declaration: Declaration(profiles: [Operation])).Allowed);
    }

    [Fact]
    public void KnownOwnerSubmitterAndRelatedBusinessConflictsCannotDecide()
    {
        foreach (var declaration in new[] { Declaration(profiles: [Owner]), Declaration(profiles: [Submitter]), Declaration(sellers: [Seller]) })
            Denied(Evaluate(declaration: declaration), VerificationDecisionError.SelfDecisionDenied);
        var profiles = new HashSet<Guid>(); var sellers = new HashSet<Guid>();
        var snapshot = Declaration(profiles: profiles, sellers: sellers);
        profiles.Add(Owner); sellers.Add(Seller);
        Assert.Empty(snapshot.PublicProfileIds); Assert.Empty(snapshot.RelatedSellerIds);
        Assert.True(Evaluate(declaration: snapshot).Allowed);
    }

    [Fact]
    public void MalformedTargetsCommandsAndRevisionsNeverProduceAProposal()
    {
        foreach (var bad in new[] { Request() with { OperationId = Guid.Empty }, Request() with { SellerId = Guid.Empty },
            Request() with { CaseId = Guid.Empty }, Request() with { ExpectedRevision = -1 },
            Request() with { ExpectedRevision = long.MaxValue }, Request() with { Command = (VerificationCommand)99 } })
            Denied(Evaluate(bad), VerificationDecisionError.InvalidInput);
        foreach (var bad in new[] { Target() with { SellerId = Operation }, Target() with { CaseId = Operation },
            Target() with { TenantId = Guid.Empty }, Target() with { OwnerProfileId = Guid.Empty },
            Target() with { SubmitterProfileId = Guid.Empty }, Target() with { Eligible = false },
            Target() with { Status = (SellerVerificationStatus)99 }, Target() with { Revision = -1 }, Target() with { Revision = long.MaxValue } })
            Denied(Evaluate(target: bad), VerificationDecisionError.CaseUnavailable);
        Denied(Evaluate(Request() with { ExpectedRevision = 6 }), VerificationDecisionError.RevisionConflict);
        Denied(Evaluate(target: Target() with { ReviewCompleted = false }), VerificationDecisionError.ReviewIncomplete);
        Assert.True(Evaluate(Request() with { ExpectedRevision = long.MaxValue - 1 }, Target() with { Revision = long.MaxValue - 1 }).Allowed);
        Assert.True(Evaluate(Request() with { ExpectedRevision = 0 }, Target() with { Revision = 0 }).Allowed);
        Denied(Policy().Evaluate(null, Target(), Authentication(), Grant(), Declaration(), Now), VerificationDecisionError.InvalidInput);
        Denied(Policy().Evaluate(Request(), null, Authentication(), Grant(), Declaration(), Now), VerificationDecisionError.CaseUnavailable);
    }

    [Fact]
    public void ProposalIsRepeatableButDoesNotPretendToPersistOrReplayAnAuditEvent()
    {
        Assert.Equal(Evaluate().Proposal, Evaluate().Proposal);
        Assert.Equal(nameof(VerificationAuthentication), Authentication().ToString());
        Assert.Equal(nameof(VerificationGrant), Grant().ToString());
        Assert.Equal(nameof(VerificationConflictDeclaration), Declaration().ToString());
        Assert.Equal(nameof(VerificationCase), Target().ToString());
        Assert.Equal(nameof(VerificationDecisionRequest), Request().ToString());
        Assert.Equal(nameof(VerificationDecisionProposal), Evaluate().Proposal!.ToString());
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset current = now;
        public override DateTimeOffset GetUtcNow() => current;
        public void Advance(TimeSpan duration) => current += duration;
    }
}
