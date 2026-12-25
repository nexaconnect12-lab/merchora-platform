using System.Collections.Frozen;
using Merchora.Domain;

namespace Merchora.Application;

[Flags]
public enum VerificationPermission { None = 0, Read = 1, Decide = 2, Suspend = 4, Reopen = 8 }

public enum VerificationDecisionError
{
    InvalidInput, InvalidAuthentication, InvalidAssurance, AccessDenied, ConflictDeclarationRequired,
    SelfDecisionDenied, CaseUnavailable, RevisionConflict, UnsupportedReason, InvalidTransition, ReviewIncomplete
}

// Internal trusted-input contracts, NOT HTTP DTOs or proof of signature/MFA validation.
// A future adapter must validate tokens and load current facts under transaction locks.
public sealed record VerificationAuthentication(IdentityKey Actor, string Audience, string AuthorizedParty,
    string Assurance, DateTimeOffset? AuthenticatedAt, DateTimeOffset? IssuedAt, DateTimeOffset? ExpiresAt,
    bool HumanBrowserAuthentication, bool UnambiguousClaims, VerificationPermission ClientPermissions)
{
    public override string ToString() => nameof(VerificationAuthentication);
}

public sealed record VerificationGrant(IdentityKey Actor, bool Active, long Revision, VerificationPermission Permissions)
{
    public override string ToString() => nameof(VerificationGrant);
}

public sealed class VerificationConflictDeclaration
{
    public IdentityKey Actor { get; }
    public IdentityKey ReviewedBy { get; }
    public bool Active { get; }
    public bool CoverageReviewed { get; }
    public long Revision { get; }
    public FrozenSet<Guid> PublicProfileIds { get; }
    public FrozenSet<Guid> RelatedSellerIds { get; }

    public VerificationConflictDeclaration(IdentityKey actor, IdentityKey reviewedBy, bool active, bool coverageReviewed,
        long revision, IEnumerable<Guid> publicProfileIds, IEnumerable<Guid> relatedSellerIds)
    {
        Actor = actor; ReviewedBy = reviewedBy; Active = active; CoverageReviewed = coverageReviewed; Revision = revision;
        PublicProfileIds = publicProfileIds.ToFrozenSet(); RelatedSellerIds = relatedSellerIds.ToFrozenSet();
    }
    public override string ToString() => nameof(VerificationConflictDeclaration);
}

public sealed record VerificationCase(Guid SellerId, Guid CaseId, Guid TenantId, Guid OwnerProfileId,
    Guid SubmitterProfileId, SellerVerificationStatus Status, long Revision, bool Eligible, bool ReviewCompleted)
{
    public override string ToString() => nameof(VerificationCase);
}

public sealed record VerificationDecisionRequest(Guid OperationId, Guid SellerId, Guid CaseId, long ExpectedRevision,
    VerificationCommand Command, string ReasonCode)
{
    public override string ToString() => nameof(VerificationDecisionRequest);
}

public sealed record VerificationDecisionProposal(Guid OperationId, IdentityKey Actor, Guid SellerId, Guid CaseId,
    Guid TenantId, SellerVerificationStatus PreviousStatus, SellerVerificationStatus NextStatus, long ExpectedRevision,
    long NextRevision, VerificationCommand Command, string ReasonCode, DateTimeOffset DecidedAt,
    DateTimeOffset AuthenticatedAt, long GrantRevision, long ConflictDeclarationRevision)
{
    public override string ToString() => nameof(VerificationDecisionProposal);
}

public sealed record VerificationDecisionEvaluation(VerificationDecisionError? Error, VerificationDecisionProposal? Proposal)
{
    public bool Allowed => Error is null && Proposal is not null;
}

public sealed record VerificationReasonRule(string Code, VerificationCommand Command);

// No production reasons are invented here. Empty configuration denies every command.
public sealed class VerificationReasonCatalog
{
    private readonly FrozenDictionary<string, VerificationCommand> rules;
    public static VerificationReasonCatalog Empty { get; } = new([]);

    public VerificationReasonCatalog(IEnumerable<VerificationReasonRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var entries = new Dictionary<string, VerificationCommand>(StringComparer.Ordinal);
        foreach (var rule in rules)
        {
            if (rule is null || !ValidCode(rule.Code) || !Enum.IsDefined(rule.Command) || !entries.TryAdd(rule.Code, rule.Command))
                throw new ArgumentException("A unique bounded reason code and known command are required.", nameof(rules));
        }
        this.rules = entries.ToFrozenDictionary(StringComparer.Ordinal);
    }

    public bool Supports(string? code, VerificationCommand command)
        => ValidCode(code) && rules.TryGetValue(code!, out var expected) && expected == command;

    public IReadOnlyList<string> CodesFor(VerificationCommand command)
        => rules.Where(x => x.Value == command).Select(x => x.Key).Order(StringComparer.Ordinal).ToArray();

    private static bool ValidCode(string? code) => code is { Length: > 0 and <= 64 } && char.IsAsciiLetterLower(code[0]) &&
        code.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '_');
}

// Offline evaluator only: no service registration, principal parsing, database or I/O.
public sealed class VerificationDecisionPolicy
{
    public const string RequiredAssurance = "urn:merchora:admin:mfa";
    public static readonly TimeSpan AuthenticationLifetime = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan TokenLifetime = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan ClockTolerance = TimeSpan.FromSeconds(30);
    private const VerificationPermission AllPermissions = VerificationPermission.Read | VerificationPermission.Decide |
        VerificationPermission.Suspend | VerificationPermission.Reopen;
    private readonly string issuer, audience, client;
    private readonly VerificationReasonCatalog reasons;

    public VerificationDecisionPolicy(string administratorIssuer, string publicIssuer, string audience, string client,
        VerificationReasonCatalog reasons)
    {
        if (!ValidIssuer(administratorIssuer) || !ValidIssuer(publicIssuer) || new Uri(administratorIssuer).Equals(new Uri(publicIssuer)) ||
            !BoundedName(audience) || !BoundedName(client))
            throw new ArgumentException("Distinct exact HTTPS issuers and bounded client/audience names are required.");
        ArgumentNullException.ThrowIfNull(reasons);
        issuer = administratorIssuer; this.audience = audience; this.client = client; this.reasons = reasons;
    }

    public VerificationDecisionEvaluation Evaluate(VerificationDecisionRequest? request, VerificationCase? target,
        VerificationAuthentication? authentication, VerificationGrant? grant, VerificationConflictDeclaration? conflicts,
        DateTimeOffset now)
    {
        static VerificationDecisionEvaluation Deny(VerificationDecisionError error) => new(error, null);
        var access = AuthorizeRead(authentication, grant, conflicts, target, now);
        if (access is not null) return Deny(access.Value);
        if (request is null || request.OperationId == Guid.Empty || request.SellerId == Guid.Empty || request.CaseId == Guid.Empty ||
            request.ExpectedRevision < 0 || request.ExpectedRevision == long.MaxValue || !Enum.IsDefined(request.Command))
            return Deny(VerificationDecisionError.InvalidInput);

        var required = VerificationPermission.Read | (request.Command switch
        {
            VerificationCommand.Approve or VerificationCommand.Reject => VerificationPermission.Decide,
            VerificationCommand.Suspend => VerificationPermission.Suspend,
            VerificationCommand.Reopen => VerificationPermission.Reopen,
            _ => VerificationPermission.None
        });
        if (grant is null || !grant.Active || grant.Revision < 0 || grant.Actor != authentication!.Actor ||
            !KnownPermissions(grant.Permissions) || !KnownPermissions(authentication!.ClientPermissions) ||
            (grant.Permissions & required) != required || (authentication.ClientPermissions & required) != required)
            return Deny(VerificationDecisionError.AccessDenied);
        // AuthorizeRead has validated these trusted snapshots and target relationships.
        if (target!.SellerId != request.SellerId || target.CaseId != request.CaseId || target.Revision == long.MaxValue)
            return Deny(VerificationDecisionError.CaseUnavailable);
        if (target.Revision != request.ExpectedRevision) return Deny(VerificationDecisionError.RevisionConflict);
        if (!reasons.Supports(request.ReasonCode, request.Command)) return Deny(VerificationDecisionError.UnsupportedReason);
        var next = SellerVerificationTransitions.Target(target.Status, request.Command);
        if (next is null) return Deny(VerificationDecisionError.InvalidTransition);
        if (request.Command == VerificationCommand.Approve && !target.ReviewCompleted)
            return Deny(VerificationDecisionError.ReviewIncomplete);

        return new(null, new(request.OperationId, authentication!.Actor, target.SellerId, target.CaseId, target.TenantId,
            target.Status, next.Value, target.Revision, target.Revision + 1, request.Command, request.ReasonCode,
            now.ToUniversalTime(), authentication.AuthenticatedAt!.Value.ToUniversalTime(), grant!.Revision, conflicts!.Revision));
    }

    // Receipt readback needs current read permission and conflict-free target, not a new decision grant.
    public VerificationDecisionError? AuthorizeRead(VerificationAuthentication? authentication, VerificationGrant? grant,
        VerificationConflictDeclaration? conflicts, VerificationCase? target, DateTimeOffset now)
    {
        var reviewer = AuthorizeReviewer(authentication, grant, conflicts, now);
        if (reviewer is not null) return reviewer;
        if (target is null || target.SellerId == Guid.Empty || target.CaseId == Guid.Empty || target.TenantId == Guid.Empty ||
            target.OwnerProfileId == Guid.Empty || target.SubmitterProfileId == Guid.Empty || !target.Eligible ||
            !Enum.IsDefined(target.Status) || target.Revision < 0)
            return VerificationDecisionError.CaseUnavailable;
        if (conflicts!.PublicProfileIds.Contains(target.OwnerProfileId) || conflicts.PublicProfileIds.Contains(target.SubmitterProfileId) ||
            conflicts.RelatedSellerIds.Contains(target.SellerId))
            return VerificationDecisionError.SelfDecisionDenied;
        return null;
    }

    public VerificationDecisionError? AuthorizeReviewer(VerificationAuthentication? authentication, VerificationGrant? grant,
        VerificationConflictDeclaration? conflicts, DateTimeOffset now)
    {
        if (authentication is null || !ValidIdentity(authentication.Actor) || authentication.Actor.Issuer != issuer ||
            authentication.Audience != audience || authentication.AuthorizedParty != client ||
            !authentication.HumanBrowserAuthentication || !authentication.UnambiguousClaims)
            return VerificationDecisionError.InvalidAuthentication;
        if (authentication.Assurance != RequiredAssurance || authentication.AuthenticatedAt is not { } authenticated ||
            authentication.IssuedAt is not { } issued || authentication.ExpiresAt is not { } expires ||
            issued - now > ClockTolerance || expires <= issued || expires - issued > TokenLifetime ||
            now - expires > ClockTolerance || authenticated - now > ClockTolerance ||
            authenticated - issued > ClockTolerance || now - authenticated > AuthenticationLifetime + ClockTolerance)
            return VerificationDecisionError.InvalidAssurance;
        if (grant is null || !grant.Active || grant.Revision < 0 || grant.Actor != authentication.Actor ||
            !KnownPermissions(grant.Permissions) || !KnownPermissions(authentication.ClientPermissions) ||
            (grant.Permissions & VerificationPermission.Read) == 0 || (authentication.ClientPermissions & VerificationPermission.Read) == 0)
            return VerificationDecisionError.AccessDenied;
        if (conflicts is null || !conflicts.Active || !conflicts.CoverageReviewed || conflicts.Revision < 0 ||
            conflicts.Actor != authentication.Actor || !ValidIdentity(conflicts.ReviewedBy) ||
            conflicts.ReviewedBy.Issuer != issuer || conflicts.ReviewedBy == authentication.Actor ||
            conflicts.PublicProfileIds.Contains(Guid.Empty) || conflicts.RelatedSellerIds.Contains(Guid.Empty))
            return VerificationDecisionError.ConflictDeclarationRequired;
        return null;
    }

    private static bool KnownPermissions(VerificationPermission value) => (value & ~AllPermissions) == 0;
    private static bool ValidIdentity(IdentityKey? value) => value is not null && UserProfile.IsValidIdentity(value.Issuer, value.Subject);
    private static bool BoundedName(string? value) => value is { Length: > 0 and <= 200 } && value == value.Trim() && !value.Any(char.IsControl);
    private static bool ValidIssuer(string? value) => value is { Length: <= UserProfile.MaxIssuerLength } && value == value.Trim() &&
        !value.Any(char.IsControl) && !value.Contains('%') && Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https" &&
        uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0 && uri.AbsolutePath.StartsWith("/realms/", StringComparison.Ordinal) &&
        uri.AbsolutePath.Length > "/realms/".Length &&
        uri.AbsolutePath["/realms/".Length..].All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-');
}
