using System.Collections.Immutable;
using Merchora.Domain;

namespace Merchora.Application.Sources;

// Trusted offline facts only. No signatures, transport, source approval or current
// database authority is established by constructing a snapshot or receiving a proposal.
public abstract record SourceFact
{
    public sealed override string ToString() => GetType().Name;
}
[Flags] public enum SourceClaim { None=0, Identity=1, Consent=2 }
public enum SourceUse { ReviewerAuthority }
public enum SourceError { Invalid, Denied, Conflict, Expired, Unavailable }
public enum SourceDependencyKind { Source, CredentialPolicy, Consent, Admission }
public enum SourceLookupState { Found, Missing, Unavailable }
public enum SourceWithdrawalPurpose { SourceSelf, CandidateConsent, IndependentIncident }
public enum SourceEventDisposition { New, ExactReplay, NewVersion }
[Flags] public enum SourceWithdrawalObligation { None=0, Tombstone=1, Reservation=2, Audit=4, Receipt=8, RecoveryFence=16, Manifest=32, Outbox=64 }

public sealed record SourceHuman(Guid NamespaceId,Guid Reference) : SourceFact;
public sealed record SourceTarget(IdentityKey Actor,SourceHuman Human,Guid EnrollmentId,long Generation,Guid ScopeId) : SourceFact;
public sealed record SourceBootstrap(Guid ApprovalId,Guid SourceId,long Generation,IdentityKey Service,IdentityKey SourceOperator,
    SourceHuman OperatorHuman,IdentityKey Approver,SourceHuman ApproverHuman,string KeyDigest,SourceClaim Claims,
    ImmutableArray<Guid> Scopes,ImmutableArray<string> TargetIssuers,long PolicyVersion,string PolicyDigest,
    DateTimeOffset ValidFrom,DateTimeOffset ValidUntil) : SourceFact;
public sealed record SourceEnrollment(Guid Id,long Generation,long Revision,long CredentialEpoch,long WithdrawalEpoch,
    SourceBootstrap Approval,SourceClaim Claims,ImmutableArray<Guid> Scopes,ImmutableArray<string> TargetIssuers,
    DateTimeOffset ValidFrom,DateTimeOffset ValidUntil,bool Withdrawn) : SourceFact;
public sealed record SourceAcquisition(Guid Id,string NonceDigest,string RecipientDigest,SourceTarget Target,SourceHuman RequesterHuman,
    string OperatorSessionDigest,DateTimeOffset CreatedAt,DateTimeOffset ValidUntil,Guid? ConsumedByOperation=null) : SourceFact;
public sealed record SourceAssertionStamp(string Format,Guid SourceId,long SourceGeneration,long SourceRevision,long CredentialEpoch,long WithdrawalEpoch,
    Guid EventId,long EventVersion,IdentityKey Service,string KeyDigest,Guid RequestId,string NonceDigest,string RecipientDigest,
    DateTimeOffset IssuedAt,DateTimeOffset ValidUntil) : SourceFact;
public sealed record SourceIdentityAssertion(SourceAssertionStamp Stamp,SourceTarget Target,Guid ProvenanceId,string ProvenanceDigest,
    long AssurancePolicyVersion,DateTimeOffset ObservedAt) : SourceFact;
public sealed record SourceConsentPolicy(Guid Id,long Version,Guid TextId,long TextVersion,string TextDigest,SourceUse Use,
    ImmutableArray<ReviewerLifecycleAction> Actions,bool AllowCombinedSource,Guid ApprovalId,DateTimeOffset ValidFrom,DateTimeOffset ValidUntil) : SourceFact;
public sealed record SourceConsentAssertion(SourceAssertionStamp Stamp,Guid ConsentId,long ConsentVersion,long WithdrawalEpoch,SourceTarget Target,
    string IdentityDigest,Guid PolicyId,long PolicyVersion,Guid TextId,long TextVersion,string TextDigest,SourceUse Use,
    ImmutableArray<ReviewerLifecycleAction> Actions,Guid CeremonyId,string CandidateSessionDigest,DateTimeOffset AuthenticatedAt,
    DateTimeOffset RecordedAt,bool Deliberate) : SourceFact;
public sealed record SourceAdmissionRequest(Guid OperationId,Guid AdmissionId,SourceTarget Target,SourceUse Use,
    ImmutableArray<ReviewerLifecycleAction> Actions) : SourceFact;
public sealed record SourceDependencyKey(SourceDependencyKind Kind,Guid Id,long Generation) : SourceFact;
public sealed record SourceDependencyPin(SourceDependencyKey Key,long Revision,long Epoch,string Digest) : SourceFact;
public sealed record SourceDependencySnapshot(SourceDependencyPin Pin,DateTimeOffset ValidFrom,DateTimeOffset ValidUntil,
    bool Withdrawn,ImmutableArray<SourceDependencyKey> Parents,SourceTarget? Target=null,SourceUse? Use=null) : SourceFact;
public sealed record SourceDependencySet(string Format,SourceTarget Target,SourceUse Use,string AdmissionDigest,
    DateTimeOffset ValidFrom,DateTimeOffset ValidUntil,ImmutableArray<SourceDependencyPin> Pins) : SourceFact;
public sealed record SourceAdmissionBundle(string Format,Guid Id,long Revision,Guid OperationId,SourceTarget Target,SourceUse Use,
    ImmutableArray<ReviewerLifecycleAction> Actions,string IdentityDigest,string ConsentDigest,string Digest,
    DateTimeOffset ValidFrom,DateTimeOffset ValidUntil,SourceDependencySet Dependencies) : SourceFact;
public sealed record SourceAdmissionProposal(SourceAdmissionBundle Bundle,ImmutableArray<SourceDependencySnapshot> InitialGuards,
    string OperationDigest,Guid IdentityEventId,long IdentityEventVersion,Guid ConsentEventId,long ConsentEventVersion,
    bool RequiresAudit=true,bool RequiresOneShotAcquisition=true) : SourceFact
{ public bool RequiresSourceEventReservations=>true; }
public sealed record SourceEventHead(Guid SourceId,long SourceGeneration,SourceClaim Kind,Guid EventId,long Version,SourceTarget Target,string AssertionDigest) : SourceFact;
public sealed record SourceEventAcceptance(SourceEventDisposition Disposition,SourceEventHead Next) : SourceFact;
public sealed record SourceGuardDecision(ImmutableArray<SourceDependencyKey> CheckedRoots) : SourceFact;
public sealed record SourceOutcome<T>(SourceError? Error,T? Proposal,bool Replayed=false) : SourceFact where T:class
{ public bool Allowed=>Error is null&&Proposal is not null; }

// A future authenticated port establishes this separately enrolled deny-only permit.
// It is not a token, role mapper or a way to manufacture current incident authority.
public sealed record SourceWithdrawalPermit(SourceWithdrawalPurpose Purpose,IdentityKey Actor,SourceHuman Human,
    Guid ApprovalId,ImmutableArray<Guid> Scopes,DateTimeOffset ValidFrom,DateTimeOffset ValidUntil,
    SourceEnrollment? ServiceEnrollment=null,SourceTarget? Candidate=null) : SourceFact;
public sealed record SourceCohortManifest(Guid Id,long IndexRevision,string IndexDigest,ImmutableArray<Guid> Scopes) : SourceFact;
public sealed record SourceWithdrawalRequest(string Format,Guid OperationId,Guid EventId,SourceDependencyKey Root,long ExpectedRevision,long ExpectedEpoch,
    string ReasonCode,DateTimeOffset EffectiveAt,SourceCohortManifest Manifest) : SourceFact;
public sealed record SourceWithdrawalReceipt(string Format,Guid OperationId,Guid EventId,IdentityKey Actor,SourceWithdrawalPurpose Purpose,
    SourceDependencyKey Root,string CommandDigest,long Revision,long Epoch,DateTimeOffset EffectiveAt,string ManifestDigest) : SourceFact;
public sealed record SourceWithdrawalProposal(SourceDependencySnapshot Tombstone,SourceWithdrawalReceipt Receipt,
    SourceCohortManifest Manifest,SourceWithdrawalObligation Required, bool ExternalSuccess=false) : SourceFact;
