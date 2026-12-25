namespace Merchora.Domain;

public enum VerificationCommand { Approve, Reject, Suspend, Reopen }

// A proposed transition only. This does not mutate a seller, store or membership.
public static class SellerVerificationTransitions
{
    public static SellerVerificationStatus? Target(SellerVerificationStatus current, VerificationCommand command)
        => (current, command) switch
        {
            (SellerVerificationStatus.PendingVerification, VerificationCommand.Approve) => SellerVerificationStatus.Verified,
            (SellerVerificationStatus.PendingVerification, VerificationCommand.Reject) => SellerVerificationStatus.Rejected,
            (SellerVerificationStatus.Verified, VerificationCommand.Suspend) => SellerVerificationStatus.Suspended,
            (SellerVerificationStatus.Rejected, VerificationCommand.Reopen) => SellerVerificationStatus.PendingVerification,
            (SellerVerificationStatus.Suspended, VerificationCommand.Reopen) => SellerVerificationStatus.PendingVerification,
            _ => null
        };
}
