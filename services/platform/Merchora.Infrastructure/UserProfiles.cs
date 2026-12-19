using Merchora.Application;
using Merchora.Domain;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed class UserProfiles(PlatformDbContext db, TimeProvider clock) : IUserProfiles
{
    public async Task<UserProfileView?> FindAsync(IdentityKey identity, CancellationToken ct)
    {
        Validate(identity);
        ct.ThrowIfCancellationRequested();
        return await db.UserProfiles.AsNoTracking().Where(profile => profile.Issuer == identity.Issuer && profile.Subject == identity.Subject)
            .Select(profile => new UserProfileView(profile.Id, profile.CreatedAt)).SingleOrDefaultAsync(ct);
    }

    public async Task<UserProfileView> ProvisionAsync(IdentityKey identity, CancellationToken ct)
    {
        var existing = await FindAsync(identity, ct);
        if (existing != null) return existing;
        var candidate = new UserProfile(identity.Issuer, identity.Subject, clock.GetUtcNow());
        // PostgreSQL and SQLite both support this form. The unique identity index serializes first-write races.
        // Parameters are bound by EF; no client claim or identifier is interpolated into SQL text.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "UserProfiles" ("Id", "Issuer", "Subject", "CreatedAt")
            VALUES ({candidate.Id}, {candidate.Issuer}, {candidate.Subject}, {candidate.CreatedAt})
            ON CONFLICT ("Issuer", "Subject") DO NOTHING
            """, ct);
        return await FindAsync(identity, ct) ?? throw new InvalidOperationException("Profile provisioning did not converge.");
    }
    private static void Validate(IdentityKey identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        if (!UserProfile.IsValidIdentity(identity.Issuer, identity.Subject)) throw new ArgumentException("Invalid identity reference.", nameof(identity));
    }
}
