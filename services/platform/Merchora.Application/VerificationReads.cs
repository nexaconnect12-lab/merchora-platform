namespace Merchora.Application;

public sealed record VerificationCaseSummary(Guid SellerId, Guid CaseId, string BusinessName, string Status, long Revision,
    DateTimeOffset CreatedAt);
public sealed record VerificationReadPage(IReadOnlyList<VerificationCaseSummary> Items, Guid? LastSellerId);
public sealed record VerificationReadResult<T>(T? Value, long GrantRevision, long DeclarationRevision, bool Denied);

public interface IVerificationReads
{
    Task<VerificationReadResult<VerificationReadPage>> ListAsync(VerificationAuthentication authentication, int size, Guid? after,
        long? grantRevision, long? declarationRevision, CancellationToken ct);
    Task<VerificationReadResult<VerificationCaseSummary>> FindAsync(VerificationAuthentication authentication, Guid sellerId, CancellationToken ct);
}
