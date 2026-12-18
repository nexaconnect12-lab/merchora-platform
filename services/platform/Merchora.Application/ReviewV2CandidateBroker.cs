namespace Merchora.Application.ReviewV2;

// Verified only by the candidate OIDC adapter; never accepted as browser/private API JSON.
public sealed record ReviewV2CandidateAuthentication(IdentityKey Actor, string ProviderSessionDigest, string Client, string Audience,
    string Assurance, DateTimeOffset AuthenticatedAt, DateTimeOffset IssuedAt, DateTimeOffset ExpiresAt)
{ public override string ToString() => nameof(ReviewV2CandidateAuthentication); }

public static class ReviewV2CandidateChecks
{
    public static bool Authentication(ReviewV2CandidateAuthentication? fact, DateTimeOffset now)
    {
        var profile = ReviewV2Profile.For(ReviewV2Purpose.CandidateAttestation);
        return fact is not null && ReviewV2LifecycleFacts.Identity(fact.Actor) && ReviewV2Syntax.Digest(fact.ProviderSessionDigest) &&
            fact.Client == profile.Client && fact.Audience == profile.Audience && fact.Assurance == VerificationDecisionPolicy.RequiredAssurance &&
            fact.AuthenticatedAt <= fact.IssuedAt && fact.IssuedAt <= now && fact.ExpiresAt > now && fact.ExpiresAt > fact.IssuedAt &&
            fact.ExpiresAt-fact.IssuedAt <= VerificationDecisionPolicy.TokenLifetime && fact.AuthenticatedAt <= now &&
            now-fact.AuthenticatedAt < VerificationDecisionPolicy.AuthenticationLifetime;
    }
}
