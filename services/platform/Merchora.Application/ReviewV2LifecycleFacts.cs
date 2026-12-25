using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Merchora.Domain;

namespace Merchora.Application.ReviewV2;

// Trusted offline snapshots only. No signatures, sessions, source enrollment or storage are established here.
public sealed record ReviewV2SessionPin(string Format, IdentityKey Actor, ReviewV2Purpose Purpose, string Client,
    string ProviderSessionDigest, string LocalSessionDigest, long Epoch, DateTimeOffset ValidFrom, DateTimeOffset ValidUntil, bool Revoked)
{
    public const string Version = "merchora-review-v2/session/2";
    public override string ToString() => nameof(ReviewV2SessionPin);
}
public sealed record ReviewV2SourcePin(string Format, Guid SourceEnrollmentId, long Generation, Guid ScopeId,
    IdentityKey Target, Guid HumanReference, Guid ProvenanceId, long Version, long WithdrawalEpoch,
    DateTimeOffset ValidFrom, DateTimeOffset ValidUntil, bool Withdrawn)
{
    public const string FormatVersion = "merchora-review-v2/source/2";
    public override string ToString() => nameof(ReviewV2SourcePin);
}
public sealed record ReviewV2ContainmentPin(Guid Id, long Version, IdentityKey Target, Guid EnrollmentId, long Generation,
    string PlanDigest, bool RecoveryBlocked)
{
    public override string ToString() => nameof(ReviewV2ContainmentPin);
}
public sealed record ReviewV2LifecyclePins(string Format, string ContextDigest, string ProspectiveGrantDigest)
{
    public const string Version = "merchora-review-v2/lifecycle-authority/2";
    public override string ToString() => nameof(ReviewV2LifecyclePins);
}
public sealed record ReviewV2MfaRoot(Guid Id, IdentityKey Target, Guid HumanReference, Guid ScopeId, Guid EnrollmentId,
    long Generation, string CandidateSessionDigest, string SourceDigest, string ConsentDigest,
    ImmutableArray<ReviewerLifecycleAction> AllowedActions, string Client, string Audience, string Assurance,
    DateTimeOffset AuthenticatedAt, DateTimeOffset SourceIssuedAt, DateTimeOffset SourceExpiresAt, DateTimeOffset RecordedAt, DateTimeOffset ValidUntil, bool Withdrawn)
{
    public override string ToString() => nameof(ReviewV2MfaRoot);
}
public sealed record ReviewV2MfaStep(ReviewV2TargetMfaAttestation Fact, Guid RootId, string RootDigest,
    string SessionDigest, string SourceDigest, string ReferenceDigest)
{
    public override string ToString() => nameof(ReviewV2MfaStep);
}
public sealed record ReviewV2IdentityStep(ReviewV2IdentityAttestation Fact, string SessionDigest, string SourceDigest, string ReferenceDigest)
{
    public override string ToString() => nameof(ReviewV2IdentityStep);
}

public static class ReviewV2LifecycleFacts
{
    internal static bool Identity(IdentityKey? value) => value is not null && UserProfile.IsValidIdentity(value.Issuer, value.Subject);
    private static string N(long value) => value.ToString(CultureInfo.InvariantCulture);
    private static string I(Guid value) => value.ToString("D");
    private static object A(IdentityKey value) => new { issuer = value.Issuer, subject = value.Subject };
    internal static string Hash<T>(string format, T value) => Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { format, value })));
    public static string? ReferenceDigest(ReviewV2AttestationReference reference) => !reference.IsInitialized ? null :
        Hash("merchora-review-v2/proof-reference/2", reference.Value);
    public static bool SessionShape(ReviewV2SessionPin? pin) => pin is not null && pin.Format == ReviewV2SessionPin.Version && Identity(pin.Actor) &&
        Enum.IsDefined(pin.Purpose) && pin.Client == ReviewV2Profile.For(pin.Purpose).Client && ReviewV2Syntax.Digest(pin.ProviderSessionDigest) &&
        ReviewV2Syntax.Digest(pin.LocalSessionDigest) && pin.Epoch > 0 && pin.ValidFrom < pin.ValidUntil &&
        pin.ValidUntil - pin.ValidFrom <= VerificationDecisionPolicy.TokenLifetime;
    public static bool LiveSession(ReviewV2SessionPin? pin, DateTimeOffset now) => SessionShape(pin) && !pin!.Revoked && ReviewValues.Window(pin.ValidFrom, pin.ValidUntil, now);
    public static string? SessionDigest(ReviewV2SessionPin? pin) => !SessionShape(pin) ? null : Hash(ReviewV2SessionPin.Version,
        new { actor = A(pin!.Actor), purpose = pin.Purpose.ToString(), pin.Client, pin.ProviderSessionDigest, pin.LocalSessionDigest,
            epoch = N(pin.Epoch), from = N(pin.ValidFrom.UtcTicks), until = N(pin.ValidUntil.UtcTicks), pin.Revoked });
    public static bool SourceShape(ReviewV2SourcePin? pin) => pin is not null && pin.Format == ReviewV2SourcePin.FormatVersion &&
        pin.SourceEnrollmentId != Guid.Empty && pin.Generation > 0 && pin.ScopeId != Guid.Empty && Identity(pin.Target) && pin.HumanReference != Guid.Empty &&
        pin.ProvenanceId != Guid.Empty && pin.Version > 0 && pin.WithdrawalEpoch >= 0 && pin.ValidFrom < pin.ValidUntil;
    public static bool CurrentSource(ReviewV2SourcePin? pin, DateTimeOffset now) => SourceShape(pin) && !pin!.Withdrawn && ReviewValues.Window(pin.ValidFrom, pin.ValidUntil, now);
    public static string? SourceDigest(ReviewV2SourcePin? pin) => !SourceShape(pin) ? null : Hash(ReviewV2SourcePin.FormatVersion,
        new { source = I(pin!.SourceEnrollmentId), generation = N(pin.Generation), scope = I(pin.ScopeId), target = A(pin.Target), human = I(pin.HumanReference),
            provenance = I(pin.ProvenanceId), version = N(pin.Version), epoch = N(pin.WithdrawalEpoch), from = N(pin.ValidFrom.UtcTicks), until = N(pin.ValidUntil.UtcTicks), pin.Withdrawn });
    public static bool TryAuthority(ReviewerEnrollment? enrollment, ReviewAuthority? authority, ReviewV2SourcePin? source,
        ReviewV2ContainmentPin? containment, out ReviewV2LifecyclePins? pins, ReviewV2CaseDecisionPermission decisions = ReviewV2CaseDecisionPermission.None)
    {
        pins = null;
        if (!ReviewV2Canonical.TryAuthority(enrollment, authority, decisions, out var old) || !SourceShape(source) ||
            source!.Target != enrollment!.Actor || source.HumanReference != enrollment.HumanReference || source.ScopeId != enrollment.ScopeId ||
            containment is null || containment.Id == Guid.Empty || containment.Version < 1 || containment.Target != enrollment.Actor ||
            containment.EnrollmentId != enrollment.Id || containment.Generation != enrollment.Generation || !ReviewV2Syntax.Digest(containment.PlanDigest)) return false;
        var grant = Hash("merchora-review-v2/prospective-grant/2", new { prior = old!.ProspectiveGrantDigest, source = SourceDigest(source),
            containment = new { id = I(containment.Id), version = N(containment.Version), containment.PlanDigest } });
        pins = new(ReviewV2LifecyclePins.Version, Hash(ReviewV2LifecyclePins.Version, new { prior = old.ContextDigest, grant, containment.RecoveryBlocked }), grant);
        return true;
    }
    public static bool Binding(ReviewV2ProofBinding? binding, ReviewV2SessionPin? session, DateTimeOffset now) => binding is not null &&
        LiveSession(session, now) && session!.Purpose == ReviewV2Purpose.SecurityManagement && binding.Operator == session.Actor &&
        binding.OperatorSessionDigest == session.ProviderSessionDigest && Identity(binding.Target) && binding.Target.Issuer == binding.Operator.Issuer &&
        binding.HumanReference != Guid.Empty && binding.ScopeId != Guid.Empty && binding.EnrollmentId != Guid.Empty && binding.Generation > 0 &&
        binding.ExpectedRevision is >= 0 and < long.MaxValue && binding.OperationId != Guid.Empty && Enum.IsDefined(binding.Action) &&
        ReviewV2Syntax.Digest(binding.AuthorityBindingDigest) && ReviewV2Syntax.Digest(binding.CommandDigest);
    public static bool Root(ReviewV2MfaRoot? root, ReviewV2SourcePin? source, DateTimeOffset now)
    {
        if (root is null || root.Id == Guid.Empty || !CurrentSource(source, now) || root.Withdrawn || root.Target != source!.Target ||
            root.HumanReference != source.HumanReference || root.ScopeId != source.ScopeId || root.EnrollmentId == Guid.Empty || root.Generation < 1 ||
            !ReviewV2Syntax.Digest(root.CandidateSessionDigest) || root.SourceDigest != SourceDigest(source) || !ReviewV2Syntax.Digest(root.ConsentDigest) ||
            root.AllowedActions.IsDefaultOrEmpty || root.AllowedActions.Length > 3 || root.AllowedActions.Distinct().Count() != root.AllowedActions.Length ||
            root.AllowedActions.Any(x => x is not (ReviewerLifecycleAction.ValidateMfa or ReviewerLifecycleAction.Review or ReviewerLifecycleAction.Activate)) ||
            root.Assurance != VerificationDecisionPolicy.RequiredAssurance || root.AuthenticatedAt > root.SourceIssuedAt || root.SourceIssuedAt > root.RecordedAt || root.RecordedAt > now ||
            !ReviewValues.Window(root.RecordedAt, root.ValidUntil, now) || root.SourceExpiresAt <= root.AuthenticatedAt ||
            root.SourceExpiresAt <= root.SourceIssuedAt || root.SourceExpiresAt - root.SourceIssuedAt > VerificationDecisionPolicy.TokenLifetime || root.ValidUntil > root.SourceExpiresAt || root.ValidUntil > source.ValidUntil ||
            ReviewValues.Deadline(root.AuthenticatedAt, VerificationDecisionPolicy.AuthenticationLifetime) is not { } end || root.ValidUntil > end) return false;
        var profile = ReviewV2Profile.For(ReviewV2Purpose.CandidateAttestation);
        return root.Client == profile.Client && root.Audience == profile.Audience;
    }
    public static string? RootDigest(ReviewV2MfaRoot? root, ReviewV2SourcePin? source, DateTimeOffset now) => !Root(root, source, now) ? null :
        Hash("merchora-review-v2/candidate-root/2", new { id = I(root!.Id), target = A(root.Target), human = I(root.HumanReference), scope = I(root.ScopeId),
            enrollment = I(root.EnrollmentId), generation = N(root.Generation), root.CandidateSessionDigest, root.SourceDigest, root.ConsentDigest,
            actions = root.AllowedActions.Order().Select(x => x.ToString()), root.Client, root.Audience, root.Assurance,
            authenticated = N(root.AuthenticatedAt.UtcTicks), issued = N(root.SourceIssuedAt.UtcTicks), expires = N(root.SourceExpiresAt.UtcTicks), recorded = N(root.RecordedAt.UtcTicks), until = N(root.ValidUntil.UtcTicks) });
    public static bool TryDeriveMfa(ReviewV2MfaRoot? root, ReviewV2SourcePin? source, ReviewV2SessionPin? session,
        ReviewV2ProofBinding? binding, ReviewV2AttestationReference reference, DateTimeOffset now, DateTimeOffset validUntil, out ReviewV2MfaStep? step)
    {
        step = null;
        if (!reference.IsInitialized || !Root(root, source, now) || !Binding(binding, session, now) || !root!.AllowedActions.Contains(binding!.Action) ||
            root.Target != binding.Target || root.HumanReference != binding.HumanReference || root.ScopeId != binding.ScopeId ||
            root.EnrollmentId != binding.EnrollmentId || root.Generation != binding.Generation || validUntil <= now ||
            validUntil - now > TimeSpan.FromMinutes(2) || validUntil > root.ValidUntil || validUntil > session!.ValidUntil) return false;
        step = new(new(binding, root.Id, root.Client, root.Audience, root.Assurance, root.AuthenticatedAt, root.SourceExpiresAt, now, validUntil, false),
            root.Id, RootDigest(root, source, now)!, SessionDigest(session)!, SourceDigest(source)!, ReferenceDigest(reference)!);
        return true;
    }
    public static bool MfaStep(ReviewV2MfaStep? step, ReviewV2MfaRoot? root, ReviewV2SourcePin? source, ReviewV2SessionPin? session,
        ReviewV2AttestationQuery? query, DateTimeOffset? minimumAuthentication)
        => query is not null && Binding(query.Binding, session, query.Now) && Root(root, source, query.Now) && step is not null && step.Fact is not null &&
            step.RootId == root!.Id && step.Fact.ProvenanceId == root.Id && step.RootDigest == RootDigest(root, source, query.Now) &&
            step.SessionDigest == SessionDigest(session) && step.SourceDigest == SourceDigest(source) && step.ReferenceDigest == ReferenceDigest(query.Reference) && root.AllowedActions.Contains(query.Binding.Action) &&
            root.EnrollmentId == query.Binding.EnrollmentId && root.Generation == query.Binding.Generation && root.Target == query.Binding.Target &&
            root.HumanReference == query.Binding.HumanReference && root.ScopeId == query.Binding.ScopeId && step.Fact.AuthenticatedAt == root.AuthenticatedAt &&
            step.Fact.SourceExpiresAt == root.SourceExpiresAt && step.Fact.IssuedAt >= root.RecordedAt && step.Fact.ValidUntil <= root.ValidUntil && step.Fact.ValidUntil <= session!.ValidUntil &&
            (minimumAuthentication is null || step.Fact.AuthenticatedAt >= minimumAuthentication) && ReviewV2PortChecks.TargetMfa(query, step.Fact);
    public static bool IdentityStep(ReviewV2IdentityStep? step, ReviewV2SourcePin? source, ReviewV2SessionPin? session, ReviewV2AttestationQuery? query)
        => query is not null && Binding(query.Binding, session, query.Now) && CurrentSource(source, query.Now) && step?.Fact is { } fact &&
            step.SessionDigest == SessionDigest(session) && step.SourceDigest == SourceDigest(source) && step.ReferenceDigest == ReferenceDigest(query.Reference) && source!.Target == query.Binding.Target &&
            source.HumanReference == query.Binding.HumanReference && source.ScopeId == query.Binding.ScopeId && fact.SourceEnrollmentId == source.SourceEnrollmentId &&
            fact.ProvenanceId == source.ProvenanceId && fact.ValidFrom >= source.ValidFrom && fact.ValidUntil <= source.ValidUntil &&
            fact.ValidUntil <= session!.ValidUntil && fact.ValidUntil - fact.ValidFrom <= TimeSpan.FromMinutes(2) && ReviewV2PortChecks.IdentityAttestation(query, fact);
}
