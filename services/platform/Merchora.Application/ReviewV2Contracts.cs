using System.Collections.Immutable;
using System.Globalization;
using Merchora.Domain;

namespace Merchora.Application.ReviewV2;

public enum ReviewV2Purpose { BusinessReview, SecurityManagement, CandidateAttestation }
[Flags]
public enum ReviewV2CaseDecisionPermission { None = 0, Suspend = 1, Reopen = 2 }
public enum ReviewV2RouteKind { ReviewContext, CompletionContext, Complete, Decide, CaseReceipt, LifecycleContext, Transition, LifecycleReceipt, SecurityConfirmation }
public enum ReviewV2WireError { InvalidRequest, RequestTooLarge, UnsupportedMedia }

public sealed class ReviewV2Route
{
    public ReviewV2RouteKind Kind { get; }
    public Guid SellerId { get; }
    public Guid CaseId { get; }
    public Guid EnrollmentId { get; }
    public Guid ReferenceId { get; }
    public ReviewV2Purpose Purpose => Kind is ReviewV2RouteKind.LifecycleContext or ReviewV2RouteKind.Transition or ReviewV2RouteKind.LifecycleReceipt or ReviewV2RouteKind.SecurityConfirmation
        ? ReviewV2Purpose.SecurityManagement : ReviewV2Purpose.BusinessReview;
    public bool IsPost => Kind is ReviewV2RouteKind.Complete or ReviewV2RouteKind.Decide or ReviewV2RouteKind.Transition;
    internal ReviewV2Route(ReviewV2RouteKind kind, Guid seller = default, Guid reviewCase = default, Guid enrollment = default, Guid reference = default)
        => (Kind, SellerId, CaseId, EnrollmentId, ReferenceId) = (kind, seller, reviewCase, enrollment, reference);
    public override string ToString() => nameof(ReviewV2Route);
}
public sealed class ReviewV2Binding
{
    public long SellerRevision { get; }
    public long InputRevision { get; }
    public Guid PolicyId { get; }
    public long PolicyVersion { get; }
    public long SelectionRevision { get; }
    public string PolicyDigest { get; }
    public string BundleDigest { get; }
    internal ReviewV2Binding(long seller, long input, Guid policy, long version, long selection, string digest, string bundle)
        => (SellerRevision, InputRevision, PolicyId, PolicyVersion, SelectionRevision, PolicyDigest, BundleDigest) = (seller, input, policy, version, selection, digest, bundle);
    public override string ToString() => nameof(ReviewV2Binding);
}
public sealed record ReviewV2Finding(string CriterionCode, Guid EvidenceReference)
{
    public override string ToString() => nameof(ReviewV2Finding);
}
public abstract class ReviewV2Command
{
    public ReviewV2Route Route { get; }
    public Guid OperationId { get; }
    internal ReviewV2Command(ReviewV2Route route, Guid operation) => (Route, OperationId) = (route, operation);
    public sealed override string ToString() => nameof(ReviewV2Command);
}
// Constructed only by the closed parser. These are validated internal values, not automatic JSON serializers.
public sealed class ReviewV2CompletionCommand : ReviewV2Command
{
    public Guid CompletionId { get; }
    public ReviewV2Binding Binding { get; }
    public ImmutableArray<ReviewV2Finding> Findings { get; }
    internal ReviewV2CompletionCommand(ReviewV2Route route, Guid operation, Guid completion, ReviewV2Binding binding, IEnumerable<ReviewV2Finding> findings)
        : base(route, operation) => (CompletionId, Binding, Findings) = (completion, binding, findings.OrderBy(x => x.CriterionCode, StringComparer.Ordinal).ToImmutableArray());
}
public sealed class ReviewV2DecisionCommand : ReviewV2Command
{
    public ReviewV2Binding Binding { get; }
    public VerificationCommand Command { get; }
    public string ReasonCode { get; }
    public Guid? CompletionId { get; }
    internal ReviewV2DecisionCommand(ReviewV2Route route, Guid operation, ReviewV2Binding binding, VerificationCommand command, string reason, Guid? completion)
        : base(route, operation) => (Binding, Command, ReasonCode, CompletionId) = (binding, command, reason, completion);
}
public sealed class ReviewV2LifecycleCommand : ReviewV2Command
{
    public long ExpectedRevision { get; }
    public long Generation { get; }
    public string AuthorityBindingDigest { get; }
    public ReviewerLifecycleAction Action { get; }
    public string ReasonCode { get; }
    public ReviewV2AttestationReference? IdentityAttestation { get; }
    public ReviewV2AttestationReference? MfaAttestation { get; }
    internal ReviewV2LifecycleCommand(ReviewV2Route route, Guid operation, long revision, long generation, string digest,
        ReviewerLifecycleAction action, string reason, ReviewV2AttestationReference? identity, ReviewV2AttestationReference? mfa)
        : base(route, operation) => (ExpectedRevision, Generation, AuthorityBindingDigest, Action, ReasonCode, IdentityAttestation, MfaAttestation)
            = (revision, generation, digest, action, reason, identity, mfa);
}
public readonly struct ReviewV2AttestationReference
{
    private readonly string? value;
    public string Value => value ?? throw new InvalidOperationException("Uninitialized reference.");
    public bool IsInitialized => value is not null;
    private ReviewV2AttestationReference(string value) => this.value = value;
    public static bool TryParse(string? text, out ReviewV2AttestationReference reference)
    {
        reference = default;
        if (text is not { Length: 43 } || text.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_'))) return false;
        try
        {
            var bytes = Convert.FromBase64String(text.Replace('-', '+').Replace('_', '/') + "=");
            if (bytes.Length != 32 || Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_') != text) return false;
            reference = new(text); return true;
        }
        catch (FormatException) { return false; }
    }
    public override string ToString() => nameof(ReviewV2AttestationReference);
}
public static class ReviewV2Syntax
{
    public static bool Revision(string? value, out long revision, bool positive = false, bool incremented = false)
    {
        revision = 0;
        return value is { Length: > 0 and <= 19 } && (value.Length == 1 || value[0] != '0') && value.All(char.IsAsciiDigit) &&
            long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out revision) && (!positive || revision > 0) && (!incremented || revision < long.MaxValue);
    }
    public static bool Id(string? value, out Guid id)
    {
        id = default;
        return value is { Length: 36 } && Guid.TryParseExact(value, "D", out id) && id != Guid.Empty && value == id.ToString("D");
    }
    public static bool Digest(string? value) => value is { Length: 64 } && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
    public static bool Code(string? value) => value is { Length: > 0 and <= 64 } && char.IsAsciiLetterLower(value[0]) &&
        value.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '_');
    public static bool Timestamp(string? value)
    {
        if (value is not { Length: >= 20 and <= 27 }) return false;
        var fraction = value.Length - 21;
        var format = value.Length == 20 ? "yyyy-MM-dd'T'HH:mm:ss'Z'" : fraction is >= 1 and <= 6 ? "yyyy-MM-dd'T'HH:mm:ss." + new string('f', fraction) + "'Z'" : "";
        return format.Length > 0 && DateTimeOffset.TryParseExact(value, format, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out _);
    }
}
