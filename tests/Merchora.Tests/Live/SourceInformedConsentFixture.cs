using Merchora.Application.Sources;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Merchora.Tests.OfflineReviewEligibilityTests;

namespace Merchora.Tests.Live;

public sealed partial class ReviewPersistenceDatabaseTests
{
    private const string ConsentText = "Policy 1, text 2. For this generated candidate in the isolated reviewer workspace, " +
        "the identity and consent services share signed identity and consent evidence for MFA validation and independent review only. " +
        "This does not activate a reviewer. You may decline or withdraw. Withdrawal blocks future use immediately. " +
        "Audit history remains until the disposable workspace is removed.";
    private SourceConsentAssertion? browserConsent;
    private SourceAcquisition? confirmedAcquisition;

    private static void ApplyConsentPolicy(OfflineSourceAdmissionTests.Fixture f)
    {
        var hash = SourceStorageCodec.Hash(ConsentText);
        f.Policy = f.Policy with { TextDigest = hash, Actions = f.Request.Actions };
        f.Consent = f.Consent with { TextDigest = hash, Actions = f.Request.Actions };
    }

    private string ConsentBinding() => SourceStorageCodec.Hash(Convert.ToBase64String(SourceAcquisitionWire.Encode(new
    {
        sourceProviderState!.RequestId, sourceFixture.Request, sourceFixture.Policy, sourceFixture.Consent.ConsentId,
        sourceFixture.IdentitySource.Id, sourceFixture.IdentitySource.Generation,
        consentSource = sourceFixture.ConsentSource.Id, consentGeneration = sourceFixture.ConsentSource.Generation,
        session = sourceProviderCredentials[SourceServicePurpose.Candidate].SessionId
    })));

    private async Task<bool> CurrentCandidate()
    {
        var credential = sourceProviderCredentials[SourceServicePurpose.Candidate];
        var store = new PostgresSourceStore(sourceConnections[SourceStorageRole.Authentication],
            SourceStorageRole.Authentication, [G(1), G(9)], sourceCodec, clock, credential, true);
        var current = (await store.AuthenticateServiceAsync()).Proposal;
        return current is not null && current.Id == credential.SessionId && current.Caller.Actor == sourceFixture.Request.Target.Actor &&
            current.Purpose == SourceServicePurpose.Candidate && current.Withdrawals.Any(w =>
                w.PermitId == sourceProviderState!.CandidatePermit && w.Root == sourceProviderState.ConsentRoot);
    }

    private string? previewIdentity;
    private string PreviewBinding() => SourceStorageCodec.Hash(ConsentBinding() + "/" + previewIdentity);

    private async Task<SourceAcquisitionChallenge?> CurrentChallenge()
    {
        if (browserConsent is not null || !await CurrentCandidate()) return null;
        var request = sourceProviderState!.RequestId;
        await using var db = Owner();
        var row = await db.Set<SourceAcquisitionRequestRow>().SingleOrDefaultAsync(r => r.Id == request);
        if (row is null) return null;
        var pending = SourceStorageCodec.Open<SourceAcquisitionPending>(sourceCodec, "acquire-request/" + request.ToString("D"), row.Ciphertext);
        var q = pending.Challenge.Acquisition;
        var now = clock.GetUtcNow();
        if (q.Id != request || pending.PermitId != acquisitionPermit || q.Target != sourceFixture.Request.Target ||
            q.CreatedAt > now || q.ValidUntil <= now || q.ConsumedByOperation is not null ||
            !SourceAcquisitionWire.Encode(sourceFixture.Request).SequenceEqual(SourceAcquisitionWire.Encode(pending.Challenge.Request))) return null;
        return pending.Challenge;
    }

    private async Task<string> PreviewBrowserConsent()
    {
        var challenge = await CurrentChallenge() ?? throw new InvalidOperationException();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var identity = await sourceProviderState!.Network.Network.FetchAsync<SourceIdentityAssertion>(
            sourceFixture.IdentitySource, SourceClaim.Identity, challenge, clock, deadline.Token);
        previewIdentity = SourceAdmissionRules.IdentityDigest(identity.Fact) ?? throw new InvalidOperationException();
        return PreviewBinding();
    }

    // Private fixture control, reachable only over the owned runner's stdin.
    private async Task<bool> ConfirmBrowserConsent(string binding)
    {
        if (previewIdentity is null || binding != PreviewBinding()) return false;
        var challenge = await CurrentChallenge();
        if (challenge is null) return false;
        var now = clock.GetUtcNow();
        confirmedAcquisition = challenge.Acquisition;
        var session = sourceProviderCredentials[SourceServicePurpose.Candidate].SessionId;
        browserConsent = sourceFixture.Consent with
        {
            IdentityDigest = previewIdentity, CandidateSessionDigest = SourceStorageCodec.Hash(session.ToString("D")),
            CeremonyId = Guid.NewGuid(),
            AuthenticatedAt = now, RecordedAt = now, Deliberate = true
        };
        return true;
    }

    private async Task<SourceConsentAssertion?> BrowserConsentAsync(SourceAcquisitionChallenge challenge)
    {
        if (confirmedAcquisition != challenge.Acquisition || browserConsent is null || challenge.IdentityDigest != browserConsent.IdentityDigest ||
            clock.GetUtcNow() >= challenge.Acquisition.ValidUntil || !await CurrentCandidate() ||
            !SourceAcquisitionWire.Encode(challenge.Request).SequenceEqual(SourceAcquisitionWire.Encode(sourceFixture.Request))) return null;
        return browserConsent;
    }
}
