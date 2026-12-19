using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Merchora.Domain;

namespace Merchora.Application.Sources;

public static class SourceAdmissionRules
{
    public const string AssertionFormat="merchora-review-source/assertion/1", AdmissionFormat="merchora-review-source/admission/1",
        DependencyFormat="merchora-review-source/dependencies/1",WithdrawalFormat="merchora-review-source/withdrawal/1";
    internal static string N(long v)=>v.ToString(CultureInfo.InvariantCulture);
    internal static string I(Guid v)=>v.ToString("D");
    internal static string T(DateTimeOffset v)=>N(v.UtcTicks);
    internal static object A(IdentityKey v)=>new{issuer=v.Issuer,subject=v.Subject};
    internal static object H(SourceHuman v)=>new{space=I(v.NamespaceId),human=I(v.Reference)};
    internal static object TargetValue(SourceTarget v)=>new{actor=A(v.Actor),human=H(v.Human),enrollment=I(v.EnrollmentId),generation=N(v.Generation),scope=I(v.ScopeId)};
    internal static string Hash<TValue>(string format,TValue value)=>Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{format,value})));
    public static bool Digest(string? v)=>v is {Length:64}&&v.All(c=>c is >= 'a' and <= 'f' or >= '0' and <= '9');
    internal static bool Identity(IdentityKey? v)=>v is not null&&UserProfile.IsValidIdentity(v.Issuer,v.Subject)&&Issuer(v.Issuer);
    internal static bool Issuer(string? v)=>v is {Length:>=1 and <=512}&&v==v.Trim()&&Uri.TryCreate(v,UriKind.Absolute,out var u)&&u.Scheme=="https"&&string.IsNullOrEmpty(u.UserInfo)&&string.IsNullOrEmpty(u.Query)&&string.IsNullOrEmpty(u.Fragment)&&!v.Any(char.IsControl);
    internal static bool Human(SourceHuman? v)=>v is not null&&v.NamespaceId!=Guid.Empty&&v.Reference!=Guid.Empty;
    public static bool Target(SourceTarget? v)=>v is not null&&Identity(v.Actor)&&Human(v.Human)&&v.EnrollmentId!=Guid.Empty&&v.Generation>0&&v.ScopeId!=Guid.Empty;
    internal static bool Time(DateTimeOffset v)=>v.UtcTicks%10==0;
    internal static bool Window(DateTimeOffset from,DateTimeOffset until,DateTimeOffset now)=>Time(from)&&Time(until)&&Time(now)&&from<until&&from<=now&&now<until;
    internal static bool Claims(SourceClaim v)=>v!=SourceClaim.None&&(v&~(SourceClaim.Identity|SourceClaim.Consent))==0;
    internal static bool Scopes(ImmutableArray<Guid> v)=>!v.IsDefault&&v.Length is >=1 and <=32&&v.All(x=>x!=Guid.Empty)&&v.Distinct().Count()==v.Length;
    internal static bool Issuers(ImmutableArray<string> v)=>!v.IsDefault&&v.Length is >=1 and <=32&&v.All(Issuer)&&v.Distinct(StringComparer.Ordinal).Count()==v.Length;
    internal static bool Actions(ImmutableArray<ReviewerLifecycleAction> v)=>!v.IsDefault&&v.Length is >=1 and <=6&&v.All(Enum.IsDefined)&&v.Distinct().Count()==v.Length;
    internal static IEnumerable<string> OrderedScopes(ImmutableArray<Guid> v)=>v.Select(I).Order(StringComparer.Ordinal);
    internal static IEnumerable<string> OrderedActions(ImmutableArray<ReviewerLifecycleAction> v)=>v.Order().Select(x=>x.ToString());
    internal static bool Approval(SourceBootstrap? p)=>p is not null&&p.ApprovalId!=Guid.Empty&&p.SourceId!=Guid.Empty&&p.Generation>0&&
        Identity(p.Service)&&Identity(p.SourceOperator)&&Identity(p.Approver)&&Human(p.OperatorHuman)&&Human(p.ApproverHuman)&&
        p.OperatorHuman.NamespaceId==p.ApproverHuman.NamespaceId&&p.SourceOperator!=p.Approver&&p.Service!=p.Approver&&p.Service!=p.SourceOperator&&p.OperatorHuman!=p.ApproverHuman&&
        Digest(p.KeyDigest)&&Digest(p.PolicyDigest)&&p.PolicyVersion>0&&Claims(p.Claims)&&Scopes(p.Scopes)&&Issuers(p.TargetIssuers)&&Time(p.ValidFrom)&&Time(p.ValidUntil)&&p.ValidFrom<p.ValidUntil;
    public static bool EnrollmentShape(SourceEnrollment? s)=>s is not null&&Approval(s.Approval)&&s.Id==s.Approval.SourceId&&s.Generation==s.Approval.Generation&&s.Revision>0&&s.CredentialEpoch>0&&s.WithdrawalEpoch>=0&&
        Claims(s.Claims)&&(s.Claims&~s.Approval.Claims)==0&&Scopes(s.Scopes)&&s.Scopes.All(s.Approval.Scopes.Contains)&&Issuers(s.TargetIssuers)&&s.TargetIssuers.All(s.Approval.TargetIssuers.Contains)&&
        Time(s.ValidFrom)&&Time(s.ValidUntil)&&s.ValidFrom<s.ValidUntil&&s.ValidFrom>=s.Approval.ValidFrom&&s.ValidUntil<=s.Approval.ValidUntil;
    public static bool Current(SourceEnrollment? s,DateTimeOffset now)=>EnrollmentShape(s)&&!s!.Withdrawn&&Window(s.ValidFrom,s.ValidUntil,now);
    public static string? CredentialDigest(SourceEnrollment? s)=>!EnrollmentShape(s)?null:Hash("merchora-review-source/credential/1",new{source=I(s!.Id),generation=N(s.Generation),service=A(s.Approval.Service),s.Approval.KeyDigest,policy=N(s.Approval.PolicyVersion),s.Approval.PolicyDigest,epoch=N(s.CredentialEpoch)});
    public static SourceOutcome<SourceEnrollment> Enroll(SourceEnrollment? requested,DateTimeOffset now)
    {
        if(!EnrollmentShape(requested)||requested!.Revision!=1||requested.CredentialEpoch!=1||requested.WithdrawalEpoch!=0||requested.Withdrawn)return new(SourceError.Invalid,null);
        return Current(requested,now)?new(null,requested):new(SourceError.Expired,null);
    }
    public static string? EnrollmentDigest(SourceEnrollment? s)=>!EnrollmentShape(s)?null:Hash("merchora-review-source/enrollment/1",new{
        id=I(s!.Id),generation=N(s.Generation),revision=N(s.Revision),credential=N(s.CredentialEpoch),epoch=N(s.WithdrawalEpoch),s.Withdrawn,
        approval=I(s.Approval.ApprovalId),service=A(s.Approval.Service),sourceOperator=A(s.Approval.SourceOperator),sourceHuman=H(s.Approval.OperatorHuman),approver=A(s.Approval.Approver),approverHuman=H(s.Approval.ApproverHuman),
        s.Approval.KeyDigest,policy=N(s.Approval.PolicyVersion),s.Approval.PolicyDigest,approvedClaims=N((long)s.Approval.Claims),approvedScopes=OrderedScopes(s.Approval.Scopes),approvedIssuers=s.Approval.TargetIssuers.Order(StringComparer.Ordinal),approvedFrom=T(s.Approval.ValidFrom),approvedUntil=T(s.Approval.ValidUntil),
        claims=N((long)s.Claims),scopes=OrderedScopes(s.Scopes),issuers=s.TargetIssuers.Order(StringComparer.Ordinal),from=T(s.ValidFrom),until=T(s.ValidUntil)});
    internal static bool StampShape(SourceAssertionStamp? s)=>s is not null&&s.Format==AssertionFormat&&s.SourceId!=Guid.Empty&&s.SourceGeneration>0&&s.SourceRevision>0&&s.CredentialEpoch>0&&s.WithdrawalEpoch>=0&&
        s.EventId!=Guid.Empty&&s.EventVersion>0&&Identity(s.Service)&&Digest(s.KeyDigest)&&s.RequestId!=Guid.Empty&&Digest(s.NonceDigest)&&Digest(s.RecipientDigest)&&Time(s.IssuedAt)&&Time(s.ValidUntil)&&s.IssuedAt<s.ValidUntil&&s.ValidUntil-s.IssuedAt<=TimeSpan.FromMinutes(5);
    internal static object StampValue(SourceAssertionStamp s)=>new{s.Format,source=I(s.SourceId),generation=N(s.SourceGeneration),revision=N(s.SourceRevision),credential=N(s.CredentialEpoch),epoch=N(s.WithdrawalEpoch),
        eventId=I(s.EventId),version=N(s.EventVersion),service=A(s.Service),s.KeyDigest,request=I(s.RequestId),s.NonceDigest,s.RecipientDigest,issued=T(s.IssuedAt),until=T(s.ValidUntil)};
    public static string? IdentityDigest(SourceIdentityAssertion? v)=>v is null||!StampShape(v.Stamp)||!Target(v.Target)||v.ProvenanceId==Guid.Empty||!Digest(v.ProvenanceDigest)||v.AssurancePolicyVersion<1||!Time(v.ObservedAt)||v.ObservedAt>v.Stamp.IssuedAt||v.Stamp.ValidUntil-v.ObservedAt>TimeSpan.FromMinutes(5)?null:
        Hash("merchora-review-source/identity/1",new{stamp=StampValue(v.Stamp),target=TargetValue(v.Target),provenance=I(v.ProvenanceId),v.ProvenanceDigest,assurance=N(v.AssurancePolicyVersion),observed=T(v.ObservedAt)});
    public static string? ConsentDigest(SourceConsentAssertion? v)=>v is null||!StampShape(v.Stamp)||!Target(v.Target)||v.ConsentId==Guid.Empty||v.ConsentVersion<1||v.WithdrawalEpoch<0||!Digest(v.IdentityDigest)||v.PolicyId==Guid.Empty||v.PolicyVersion<1||v.TextId==Guid.Empty||v.TextVersion<1||!Digest(v.TextDigest)||!Enum.IsDefined(v.Use)||!Actions(v.Actions)||v.CeremonyId==Guid.Empty||!Digest(v.CandidateSessionDigest)||!v.Deliberate||
        !Time(v.AuthenticatedAt)||!Time(v.RecordedAt)||v.AuthenticatedAt>v.RecordedAt||v.RecordedAt>v.Stamp.IssuedAt||v.Stamp.ValidUntil-v.AuthenticatedAt>TimeSpan.FromMinutes(5)?null:
        Hash("merchora-review-source/consent/1",new{stamp=StampValue(v.Stamp),consent=I(v.ConsentId),version=N(v.ConsentVersion),epoch=N(v.WithdrawalEpoch),target=TargetValue(v.Target),v.IdentityDigest,
            policy=I(v.PolicyId),policyVersion=N(v.PolicyVersion),text=I(v.TextId),textVersion=N(v.TextVersion),v.TextDigest,use=v.Use.ToString(),actions=OrderedActions(v.Actions),ceremony=I(v.CeremonyId),v.CandidateSessionDigest,authenticated=T(v.AuthenticatedAt),recorded=T(v.RecordedAt)});
    internal static bool Key(SourceDependencyKey? k)=>k is not null&&Enum.IsDefined(k.Kind)&&k.Id!=Guid.Empty&&k.Generation>0;
    internal static bool Pin(SourceDependencyPin? p)=>p is not null&&Key(p.Key)&&p.Revision>0&&p.Epoch>=0&&Digest(p.Digest);
    internal static string Order(SourceDependencyKey k)=>((int)k.Kind).ToString("D2",CultureInfo.InvariantCulture)+"/"+I(k.Id)+"/"+N(k.Generation);
    internal static object PinValue(SourceDependencyPin p)=>new{kind=p.Key.Kind.ToString(),id=I(p.Key.Id),generation=N(p.Key.Generation),revision=N(p.Revision),epoch=N(p.Epoch),p.Digest};
}
