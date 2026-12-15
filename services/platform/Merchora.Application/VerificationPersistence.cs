namespace Merchora.Application;

public enum VerificationPersistenceError { Denied, RevisionConflict, OperationConflict, InvalidDecision }

// Minimal private receipt; no actor, linked public identity, policies or authentication evidence.
public sealed record VerificationReceipt(Guid EventId, Guid OperationId, Guid SellerId, Guid CaseId,
    long Revision, DateTimeOffset DecidedAt)
{
    public override string ToString() => nameof(VerificationReceipt);
}

public sealed record VerificationPersistenceResult(VerificationReceipt? Receipt, VerificationPersistenceError? Error, bool Replayed = false);
