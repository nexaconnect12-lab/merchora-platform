namespace Merchora.Application;

public enum VerificationPersistenceError { Denied, RevisionConflict, OperationConflict, InvalidDecision, Unavailable, DecisionConflict }

// Minimal private receipt; no actor, linked public identity, policies or authentication evidence.
public sealed record VerificationReceipt(Guid EventId, Guid OperationId, Guid SellerId, Guid CaseId,
    long Revision, DateTimeOffset DecidedAt)
{
    public override string ToString() => nameof(VerificationReceipt);
}

public sealed record VerificationPersistenceResult(VerificationReceipt? Receipt, VerificationPersistenceError? Error, bool Replayed = false);

public sealed record VerificationAction(string Command, IReadOnlyList<string> ReasonCodes);
public sealed record VerificationDecisionContext(Guid SellerId, Guid CaseId, string Status, long Revision, IReadOnlyList<VerificationAction> Actions);
public sealed record VerificationCommandRead<T>(T? Value, VerificationPersistenceError? Error);
public interface IVerificationCommands
{
    Task<VerificationPersistenceResult> DecideAsync(VerificationDecisionRequest request, VerificationAuthentication authentication, CancellationToken ct);
    Task<VerificationCommandRead<VerificationDecisionContext>> ContextAsync(Guid sellerId, VerificationAuthentication authentication, CancellationToken ct);
    Task<VerificationCommandRead<VerificationReceipt>> ReceiptAsync(Guid sellerId, Guid operationId, VerificationAuthentication authentication, CancellationToken ct);
}
