using System.Collections.Immutable;
using Merchora.Application;
using Merchora.Application.Sources;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public enum SourceServicePurpose { Operator, Candidate, Source, Incident }
public sealed record SourceServiceCredential(Guid SessionId, IdentityKey Actor, SourceServicePurpose Purpose,
    string TokenIdDigest, string CertificateSha256, DateTimeOffset AuthenticatedAt, DateTimeOffset IssuedAt, DateTimeOffset ExpiresAt) : SourceFact;
public sealed record SourceServiceWithdrawalAccess(Guid PermitId, SourceDependencyKey Root) : SourceFact;
public sealed record SourceServiceSession(Guid Id, SourceStoreCaller Caller, SourceServicePurpose Purpose, string TokenIdDigest,
    string CertificateSha256, DateTimeOffset AuthenticatedAt, DateTimeOffset ValidFrom, DateTimeOffset ValidUntil,
    ImmutableArray<Guid> Scopes, ImmutableArray<Guid> AcquisitionPermits, ImmutableArray<SourceServiceWithdrawalAccess> Withdrawals,
    ImmutableArray<SourceDependencySet> Dependencies) : SourceFact;
public sealed record SourceWithdrawalSelection(SourceDependencyKey Root, long Revision, long Epoch, SourceCohortManifest Manifest) : SourceFact;
public sealed class SourceServiceSessionRow
{
    public Guid Id { get; set; }
    public long Revision { get; set; } = 1;
    public bool Revoked { get; set; }
    public bool LockMarker { get; set; }
    public string Ciphertext { get; set; } = "";
}

public sealed partial class PostgresSourceStore
{
    public static SourceServiceSessionRow ServiceSession(ReviewV2PrivateCodec codec, SourceServiceSession session) =>
        new() { Id = session.Id, Ciphertext = SourceStorageCodec.Seal(codec, "service-session/" + session.Id.ToString("D"), session) };

    private async Task<SourceServiceSession?> ServiceSessionAsync(PlatformDbContext db, bool locked, CancellationToken ct)
    {
        if (serviceCredential is not { } credential) return null;
        var row = locked ? await db.Set<SourceServiceSessionRow>().FromSqlInterpolated($"SELECT * FROM \"SourceServiceSessions\" WHERE \"Id\"={credential.SessionId} FOR SHARE").AsNoTracking().SingleOrDefaultAsync(ct) :
            await db.Set<SourceServiceSessionRow>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == credential.SessionId, ct);
        if (row is null || row.Revoked || row.Revision != 1) return null;
        var s = SourceStorageCodec.Open<SourceServiceSession>(codec, "service-session/" + row.Id.ToString("D"), row.Ciphertext);
        var now = Now();
        if (s.Id != row.Id || s.Caller.Actor != credential.Actor || s.Purpose != credential.Purpose || !Enum.IsDefined(s.Purpose) || !Caller(s.Caller) ||
            !SourceAdmissionRules.Digest(s.TokenIdDigest) || s.TokenIdDigest != credential.TokenIdDigest || s.CertificateSha256 != credential.CertificateSha256 ||
            !SourceAdmissionRules.Digest(s.CertificateSha256) || s.AuthenticatedAt != credential.AuthenticatedAt || s.ValidFrom > now || now >= s.ValidUntil ||
            s.ValidUntil - s.ValidFrom > TimeSpan.FromMinutes(5) || credential.IssuedAt > now || now >= credential.ExpiresAt ||
            credential.ExpiresAt <= credential.IssuedAt || credential.ExpiresAt - credential.IssuedAt > TimeSpan.FromSeconds(120) ||
            credential.AuthenticatedAt > credential.IssuedAt || now - credential.AuthenticatedAt > TimeSpan.FromMinutes(5) ||
            credential.AuthenticatedAt < s.ValidFrom || s.Scopes.IsDefaultOrEmpty || s.Scopes.Length > 32 || s.Scopes.Any(x => !scopes.Contains(x)) ||
            s.Scopes.Distinct().Count() != s.Scopes.Length || s.AcquisitionPermits.IsDefault || s.AcquisitionPermits.Length > 32 ||
            s.Withdrawals.IsDefault || s.Withdrawals.Length > 32 || s.Dependencies.IsDefault || s.Dependencies.Length > 32) return null;
        if (s.Purpose == SourceServicePurpose.Operator ? s.Withdrawals.Length != 0 || s.AcquisitionPermits.Length == 0 : s.AcquisitionPermits.Length != 0 || s.Withdrawals.Length == 0) return null;
        if (s.Purpose is SourceServicePurpose.Operator or SourceServicePurpose.Incident)
        {
            if (s.Dependencies.Length == 0 || s.Dependencies.Any(d => d.Target.Actor != s.Caller.Actor || d.Target.Human != s.Caller.Human || !s.Scopes.Contains(d.Target.ScopeId)) ||
                s.Scopes.Any(scope => !s.Dependencies.Any(d => d.Target.ScopeId == scope))) return null;
        }
        else if (s.Dependencies.Length != 0) return null; // Candidate denial does not depend on still-eligible consent.
        return s;
    }

    // Immutable dependency membership is resolved before locking. All roots are acquired once in canonical order.
    private async Task<IEnumerable<SourceDependencyKey>> ServiceKeys(PlatformDbContext db, IEnumerable<SourceDependencyKey> keys, CancellationToken ct)
    {
        if (!requireServiceAuth) return keys;
        var session = await ServiceSessionAsync(db, false, ct) ?? throw new UnauthorizedAccessException();
        return keys.Concat(session.Dependencies.SelectMany(d => d.Pins.Select(p => p.Key))).ToArray();
    }
    private async Task<bool> ServiceAuthorize(PlatformDbContext db, SourceStoreCaller caller, string action, Guid permitId,
        IEnumerable<Guid> covered, SourceDependencyKey? root, CancellationToken ct)
    {
        if (!requireServiceAuth) return true;
        var s = await ServiceSessionAsync(db, true, ct);
        if (s is null || s.Caller != caller || covered.Any(scope => !s.Scopes.Contains(scope))) return false;
        if (action == "admit")
        {
            if (s.Purpose != SourceServicePurpose.Operator || !s.AcquisitionPermits.Contains(permitId)) return false;
        }
        else if (action == "withdraw")
        {
            if (root is null || !s.Withdrawals.Any(w => w.PermitId == permitId && w.Root == root)) return false;
            var permit = await Permit(db, permitId, caller, ct);
            var expected = s.Purpose switch { SourceServicePurpose.Candidate => SourceWithdrawalPurpose.CandidateConsent,
                SourceServicePurpose.Source => SourceWithdrawalPurpose.SourceSelf, SourceServicePurpose.Incident => SourceWithdrawalPurpose.IndependentIncident, _ => (SourceWithdrawalPurpose)(-1) };
            if (permit?.Purpose != expected) return false;
        }
        else return false;
        if (s.Dependencies.Length > 0)
        {
            var roots = await Roots(db, s.Dependencies.SelectMany(d => d.Pins.Select(p => p.Key)), false, null, ct);
            if (!SourceDependencyGuard.Evaluate(s.Dependencies, roots.Select(Fact), SourceLookupState.Found, Now()).Allowed || !await HeadsCurrent(db, s.Dependencies, ct)) return false;
        }
        return true;
    }
    public async Task<SourceOutcome<SourceServiceSession>> AuthenticateServiceAsync(CancellationToken ct = default)
    {
        if (role != SourceStorageRole.Authentication || !requireServiceAuth) return new(SourceError.Denied, null);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            await using var db = Db(); await Begin(db, null, timeout.Token);
            await db.Database.ExecuteSqlRawAsync("SET TRANSACTION ISOLATION LEVEL REPEATABLE READ, READ ONLY", timeout.Token);
            var s = await ServiceSessionAsync(db, false, timeout.Token);
            if (s is null) return new(SourceError.Denied, null);
            if (s.Dependencies.Length > 0)
            {
                var roots = await Roots(db, s.Dependencies.SelectMany(d => d.Pins.Select(p => p.Key)), false, null, timeout.Token);
                if (!SourceDependencyGuard.Evaluate(s.Dependencies, roots.Select(Fact), SourceLookupState.Found, Now()).Allowed || !await HeadsCurrent(db, s.Dependencies, timeout.Token)) return new(SourceError.Denied, null);
            }
            return new(null, s);
        }
        catch { return new(SourceError.Unavailable, null); }
    }
    private async Task<SourceDependencySet[]> ServiceWithdrawalDependencies(PlatformDbContext db, IEnumerable<SourceDependencySet>? supplied, CancellationToken ct)
        => requireServiceAuth ? (await ServiceSessionAsync(db, false, ct) ?? throw new UnauthorizedAccessException()).Dependencies.ToArray() : supplied?.Take(33).ToArray() ?? [];
}
