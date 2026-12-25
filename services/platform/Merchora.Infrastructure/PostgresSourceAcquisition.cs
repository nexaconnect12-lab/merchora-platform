using System.Security.Cryptography;
using Merchora.Application.Sources;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed partial class PostgresSourceStore
{
    public static string AcquisitionPermitKey(Guid id) => "acquire-permit/" + id.ToString("D");
    private static string PendingBinding(Guid id) => "acquire-request/" + id.ToString("D");
    private static string EvidenceBinding(Guid id) => "acquire-evidence/" + id.ToString("D");

    private async Task AcquisitionLock(PlatformDbContext db, Guid id, CancellationToken ct) =>
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"source-acquisition/" + schema + "/" + id.ToString("D")},0))", ct);

    private async Task<(SourceEnrollment Identity, SourceEnrollment Consent, SourceConsentPolicy Policy)?> AcquisitionAuthority(
        PlatformDbContext db, SourceStoreCaller caller, SourceAcquisitionPermit p, CancellationToken ct)
    {
        var now = Now();
        if (!Caller(caller) || p.Caller != caller || !SourceAdmissionRules.Target(p.Request.Target) || !scopes.Contains(p.Request.Target.ScopeId) ||
            p.ValidFrom > now || now >= p.ValidUntil || p.Request.OperationId == Guid.Empty || p.Request.AdmissionId == Guid.Empty ||
            p.Request.Target.Human == caller.Human || p.Request.Target.Human.NamespaceId != caller.Human.NamespaceId ||
            p.IdentitySourceId == p.ConsentSourceId) return null;
        var si = await Trust<SourceEnrollment>(db, SourceStorageCodec.EnrollmentKey(p.IdentitySourceId, p.IdentityGeneration), 0, ct);
        var sc = await Trust<SourceEnrollment>(db, SourceStorageCodec.EnrollmentKey(p.ConsentSourceId, p.ConsentGeneration), 0, ct);
        var policy = await Trust<SourceConsentPolicy>(db, SourceStorageCodec.PolicyKey(p.PolicyId, p.PolicyVersion), 1, ct);
        if (si is null || sc is null || policy is null || policy.Id != p.PolicyId || policy.Version != p.PolicyVersion ||
            policy.ValidFrom > now || now >= policy.ValidUntil || p.Request.Use != policy.Use || p.Request.Actions.IsDefaultOrEmpty ||
            p.Request.Actions.Distinct().Count() != p.Request.Actions.Length || !p.Request.Actions.All(policy.Actions.Contains)) return null;
        var keys = new[] { si, sc }.SelectMany(s => new[] { new SourceDependencyKey(SourceDependencyKind.Source, s.Id, s.Generation), new(SourceDependencyKind.CredentialPolicy, s.Id, s.Generation) });
        var roots = (await Roots(db, keys, true, null, ct)).Select(Fact).ToArray();
        now = Now(); // Recheck every authority/deadline after actual guard lock waits.
        if (p.ValidFrom > now || now >= p.ValidUntil || policy.ValidFrom > now || now >= policy.ValidUntil) return null;
        foreach (var source in new[] { si, sc })
        {
            if (!SourceAdmissionRules.Current(source, now) || !source.Scopes.Contains(p.Request.Target.ScopeId) || !source.TargetIssuers.Contains(p.Request.Target.Actor.Issuer)) return null;
            foreach (var kind in new[] { SourceDependencyKind.Source, SourceDependencyKind.CredentialPolicy })
            {
                var expected = new SourceDependencyPin(new(kind, source.Id, source.Generation), kind == SourceDependencyKind.Source ? source.Revision : source.Approval.PolicyVersion,
                    kind == SourceDependencyKind.Source ? source.WithdrawalEpoch : source.CredentialEpoch,
                    (kind == SourceDependencyKind.Source ? SourceAdmissionRules.EnrollmentDigest(source) : SourceAdmissionRules.CredentialDigest(source))!);
                if (!roots.Any(r => r.Pin == expected && !r.Withdrawn && r.ValidFrom == source.ValidFrom && r.ValidUntil == source.ValidUntil)) return null;
            }
        }
        return (si, sc, policy);
    }

    private SourceAcquisitionPending Pending(SourceAcquisitionRequestRow row)
    {
        var p = SourceStorageCodec.Open<SourceAcquisitionPending>(codec, PendingBinding(row.Id), row.Ciphertext);
        if (p.Challenge.Acquisition.Id != row.Id || !SourceAdmissionRules.Digest(p.Challenge.Nonce) ||
            SourceStorageCodec.Hash(p.Challenge.Nonce) != p.Challenge.Acquisition.NonceDigest ||
            p.Challenge.Recipient != SourceAcquisitionWire.Recipient || p.Challenge.Acquisition.RecipientDigest != SourceStorageCodec.Hash(SourceAcquisitionWire.Recipient)) throw new InvalidOperationException();
        return p;
    }
    private async Task<(SourceAcquisitionPending Pending, SourceEnrollment Identity, SourceEnrollment Consent, SourceConsentPolicy Policy)?> LoadAcquisition(
        PlatformDbContext db, SourceStoreCaller caller, Guid id, CancellationToken ct)
    {
        var row = await db.Set<SourceAcquisitionRequestRow>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (row is null || row.ActorHash != SourceStorageCodec.ActorHash(caller.Actor)) return null;
        var pending = Pending(row);
        var permit = await Trust<SourceAcquisitionPermit>(db, AcquisitionPermitKey(pending.PermitId), 3, ct);
        if (permit is null || permit.IdentitySourceId != row.IdentitySourceId || permit.IdentityGeneration != row.IdentityGeneration ||
            permit.ConsentSourceId != row.ConsentSourceId || permit.ConsentGeneration != row.ConsentGeneration ||
            !SourceAcquisitionWire.Encode(permit.Request).AsSpan().SequenceEqual(SourceAcquisitionWire.Encode(pending.Challenge.Request))) return null;
        var authority = await AcquisitionAuthority(db, caller, permit, ct);
        if (authority is null) return null;
        if(!await ServiceAuthorize(db,caller,"admit",pending.PermitId,[permit.Request.Target.ScopeId],null,ct))return null;
        var q = pending.Challenge.Acquisition; var a = authority.Value;
        if (q.Target != permit.Request.Target || q.RequesterHuman != caller.Human || q.OperatorSessionDigest != caller.SessionDigest ||
            q.ConsumedByOperation is not null || q.CreatedAt > Now() || Now() >= q.ValidUntil || q.ValidUntil - q.CreatedAt > TimeSpan.FromSeconds(120) ||
            pending.IdentityEnrollmentDigest != SourceAdmissionRules.EnrollmentDigest(a.Identity) ||
            pending.ConsentEnrollmentDigest != SourceAdmissionRules.EnrollmentDigest(a.Consent)) return null;
        return (pending, a.Identity, a.Consent, a.Policy);
    }

    // Deliberate private command; no sign-in, GET, target lookup, browser or shared host is registered.
    public async Task<SourceOutcome<SourceAcquisitionHandle>> PrepareAcquisitionAsync(SourceStoreCaller caller, Guid permitId, Guid requestId, CancellationToken ct = default)
    {
        if (role != SourceStorageRole.Acquisition || !Caller(caller) || permitId == Guid.Empty || requestId == Guid.Empty) return new(SourceError.Denied, null);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(10)); ct = timeout.Token;
        try
        {
            await using var db = Db(); await Begin(db, null, ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"source-acquisition-budget/" + schema},0))", ct);
            await AcquisitionLock(db, requestId, ct);
            var existing = await db.Set<SourceAcquisitionRequestRow>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == requestId, ct);
            if (existing is not null)
            {
                var loaded = await LoadAcquisition(db, caller, requestId, ct);
                return loaded is null || loaded.Value.Pending.PermitId != permitId ? new(SourceError.Denied, null) :
                    new(null, new(requestId, loaded.Value.Pending.Challenge.Acquisition.ValidUntil), true);
            }
            var permit = await Trust<SourceAcquisitionPermit>(db, AcquisitionPermitKey(permitId), 3, ct);
            if (permit is null) return new(SourceError.Denied, null);
            var authority = await AcquisitionAuthority(db, caller, permit, ct);
            if (authority is null) return new(SourceError.Denied, null);
            if(!await ServiceAuthorize(db,caller,"admit",permitId,[permit.Request.Target.ScopeId],null,ct))return new(SourceError.Denied,null);
            var a = authority.Value;
            var all = await db.Set<SourceAcquisitionRequestRow>().AsNoTracking().ToArrayAsync(ct);
            if (all.Length >= 100 || new[] { (a.Identity.Id, a.Identity.Generation), (a.Consent.Id, a.Consent.Generation) }.Any(s =>
                all.Count(r => r.IdentitySourceId == s.Id && r.IdentityGeneration == s.Generation || r.ConsentSourceId == s.Id && r.ConsentGeneration == s.Generation) >= 20)) return new(SourceError.Denied, null);
            var now = Now();
            var until = new[] { now.AddSeconds(120), permit.ValidUntil, a.Identity.ValidUntil, a.Consent.ValidUntil, a.Policy.ValidUntil }.Min();
            if (until <= now) return new(SourceError.Expired, null);
            var nonce = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
            var q = new SourceAcquisition(requestId, SourceStorageCodec.Hash(nonce), SourceStorageCodec.Hash(SourceAcquisitionWire.Recipient),
                permit.Request.Target, caller.Human, caller.SessionDigest, now, until);
            var pending = new SourceAcquisitionPending(permitId, new(q, permit.Request, nonce, SourceAcquisitionWire.Recipient),
                SourceAdmissionRules.EnrollmentDigest(a.Identity)!, SourceAdmissionRules.EnrollmentDigest(a.Consent)!);
            db.Add(new SourceAcquisitionRequestRow { Id = requestId, ActorHash = SourceStorageCodec.ActorHash(caller.Actor),
                IdentitySourceId = a.Identity.Id, IdentityGeneration = a.Identity.Generation, ConsentSourceId = a.Consent.Id, ConsentGeneration = a.Consent.Generation,
                Ciphertext = SourceStorageCodec.Seal(codec, PendingBinding(requestId), pending) });
            await db.SaveChangesAsync(ct); await db.Database.CurrentTransaction!.CommitAsync(ct);
            return new(null, new(requestId, until));
        }
        catch (Exception e) { return new(Error(e), null); }
    }

    public async Task<SourceOutcome<SourceAcquisitionHandle>> AcquireAsync(SourceStoreCaller caller, Guid requestId, GeneratedSourceNetwork network, CancellationToken ct = default)
    {
        if (role != SourceStorageRole.Acquisition || !Caller(caller) || requestId == Guid.Empty) return new(SourceError.Denied, null);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(15)); ct = timeout.Token;
        try
        {
            SourceAcquisitionPending pending; SourceEnrollment si, sc;
            await using (var db = Db())
            {
                await Begin(db, null, ct); await AcquisitionLock(db, requestId, ct);
                var loaded = await LoadAcquisition(db, caller, requestId, ct);
                if (loaded is null) return new(SourceError.Denied, null);
                (pending, si, sc, _) = loaded.Value;
                var prior = await db.Set<SourceAcquisitionEvidenceRow>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == requestId, ct);
                if (prior is not null)
                {
                    var saved = SourceStorageCodec.Open<SourceAcquisitionEvidence>(codec, EvidenceBinding(requestId), prior.Ciphertext);
                    var current = OfflineSourceAdmission.Admit(pending.Challenge.Request, pending.Challenge.Acquisition, saved.Identity, saved.Consent,
                        si, sc, loaded.Value.Policy, Now());
                    return current.Allowed ? new(null, new(requestId, pending.Challenge.Acquisition.ValidUntil), true) : new(current.Error, null);
                }
            } // No database transaction or root lock spans source HTTP.
            var identity = await network.FetchAsync<SourceIdentityAssertion>(si, SourceClaim.Identity, pending.Challenge, clock, ct);
            var consentChallenge = pending.Challenge with { IdentityDigest = SourceAdmissionRules.IdentityDigest(identity.Fact) ?? throw new InvalidOperationException() };
            var consent = await network.FetchAsync<SourceConsentAssertion>(sc, SourceClaim.Consent, consentChallenge, clock, ct);
            var evidence = new SourceAcquisitionEvidence(identity.Fact, consent.Fact, identity.Provenance, consent.Provenance);
            await using (var db = Db())
            {
                await Begin(db, null, ct); await AcquisitionLock(db, requestId, ct);
                var loaded = await LoadAcquisition(db, caller, requestId, ct);
                if (loaded is null) return new(SourceError.Denied, null);
                var p = loaded.Value;
                var plan = OfflineSourceAdmission.Admit(p.Pending.Challenge.Request, p.Pending.Challenge.Acquisition, evidence.Identity, evidence.Consent,
                    p.Identity, p.Consent, p.Policy, Now());
                if (!plan.Allowed) return new(plan.Error, null);
                var prior = await db.Set<SourceAcquisitionEvidenceRow>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == requestId, ct);
                if (prior is not null)
                {
                    var old = SourceStorageCodec.Open<SourceAcquisitionEvidence>(codec, EvidenceBinding(requestId), prior.Ciphertext);
                    return SameAssertions(old, evidence) ? new(null, new(requestId, pending.Challenge.Acquisition.ValidUntil), true) : new(SourceError.Conflict, null);
                }
                db.Add(new SourceAcquisitionRow { Id = requestId, ActorHash = SourceStorageCodec.ActorHash(caller.Actor),
                    Ciphertext = SourceStorageCodec.Seal(codec, "acquisition/" + requestId.ToString("D"), pending.Challenge.Acquisition) });
                db.Add(new SourceAcquisitionEvidenceRow { Id = requestId, Ciphertext = SourceStorageCodec.Seal(codec, EvidenceBinding(requestId), evidence) });
                await db.SaveChangesAsync(ct); await db.Database.CurrentTransaction!.CommitAsync(ct);
                return new(null, new(requestId, pending.Challenge.Acquisition.ValidUntil));
            }
        }
        catch (Exception e) { return new(e is System.Text.Json.JsonException or CryptographicException ? SourceError.Denied : Error(e), null); }
    }

    private static bool SameAssertions(SourceAcquisitionEvidence a, SourceAcquisitionEvidence b) =>
        SourceAdmissionRules.IdentityDigest(a.Identity) is { } i && i == SourceAdmissionRules.IdentityDigest(b.Identity) &&
        SourceAdmissionRules.ConsentDigest(a.Consent) is { } c && c == SourceAdmissionRules.ConsentDigest(b.Consent);

    public async Task<SourceStoreResult> AdmitAcquiredAsync(SourceStoreCaller caller, Guid requestId, CancellationToken ct = default)
    {
        if (role != SourceStorageRole.Admission || !Caller(caller)) return new(SourceError.Denied);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(10)); ct = timeout.Token;
        try
        {
            SourceAcquisitionPending pending; SourceAcquisitionEvidence evidence;
            await using (var db = Db())
            {
                await Begin(db, null, ct);
                var row = await db.Set<SourceAcquisitionRequestRow>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == requestId, ct);
                if (row is null || row.ActorHash != SourceStorageCodec.ActorHash(caller.Actor)) return new(SourceError.Denied);
                pending = Pending(row);
                var saved = await db.Set<SourceAcquisitionEvidenceRow>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == requestId, ct);
                if (saved is null) return new(SourceError.Denied);
                evidence = SourceStorageCodec.Open<SourceAcquisitionEvidence>(codec, EvidenceBinding(requestId), saved.Ciphertext);
            }
            // The admission transaction reloads/comparisons evidence and all current guards under its own locks.
            return await AdmitAsync(caller, pending.Challenge.Request, requestId, evidence.Identity, evidence.Consent, ct);
        }
        catch (Exception e) { return new(Error(e)); }
    }

    private async Task<bool> AcquiredBinding(PlatformDbContext db, SourceStoreCaller caller, SourceAdmissionRequest request,
        SourceAcquisition q, SourceIdentityAssertion identity, SourceConsentAssertion consent, CancellationToken ct)
    {
        var row = await db.Set<SourceAcquisitionRequestRow>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == q.Id, ct);
        if (row is null) return true; // Existing S2 trusted-owner fixtures remain separate, never accepted by AdmitAcquiredAsync.
        var p = Pending(row);
        var saved = await db.Set<SourceAcquisitionEvidenceRow>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == q.Id, ct);
        if (saved is null || row.ActorHash != SourceStorageCodec.ActorHash(caller.Actor) ||
            !SourceAcquisitionWire.Encode(p.Challenge.Request).AsSpan().SequenceEqual(SourceAcquisitionWire.Encode(request)) ||
            !SourceAcquisitionWire.Encode(p.Challenge.Acquisition).AsSpan().SequenceEqual(SourceAcquisitionWire.Encode(q with { ConsumedByOperation = null }))) return false;
        var evidence = SourceStorageCodec.Open<SourceAcquisitionEvidence>(codec, EvidenceBinding(q.Id), saved.Ciphertext);
        return SourceAdmissionRules.IdentityDigest(identity) is { } i && i == SourceAdmissionRules.IdentityDigest(evidence.Identity) &&
            SourceAdmissionRules.ConsentDigest(consent) is { } c && c == SourceAdmissionRules.ConsentDigest(evidence.Consent) &&
            evidence.IdentityProvenance.SourceId == identity.Stamp.SourceId && evidence.IdentityProvenance.Generation == identity.Stamp.SourceGeneration &&
            evidence.IdentityProvenance.KeyDigest == identity.Stamp.KeyDigest && evidence.ConsentProvenance.SourceId == consent.Stamp.SourceId &&
            evidence.ConsentProvenance.Generation == consent.Stamp.SourceGeneration && evidence.ConsentProvenance.KeyDigest == consent.Stamp.KeyDigest;
    }
}
