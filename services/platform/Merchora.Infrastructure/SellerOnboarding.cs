using Merchora.Application;
using Merchora.Domain;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed class SellerOnboarding(PlatformDbContext db, IUserProfiles profiles, TimeProvider clock) : ISellerOnboarding
{
    public async Task<SellerOnboardingView?> FindAsync(IdentityKey identity, CancellationToken ct)
    {
        var profile = await profiles.FindAsync(identity, ct);
        return profile == null ? null : await FindForOwner(profile.Id, ct);
    }

    public async Task<OnboardingResult> OnboardAsync(IdentityKey identity, string businessName, CancellationToken ct)
    {
        if (!Tenant.TryNormalizeName(businessName, out var name)) throw new ArgumentException("Invalid business name.", nameof(businessName));
        var profile = await profiles.FindAsync(identity, ct);
        if (profile == null) return new(null, OnboardingError.ProfileRequired);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var now = clock.GetUtcNow();
        var candidate = new SellerProfile(profile.Id, now);
        var inserted = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "SellerProfiles" ("Id", "UserProfileId", "VerificationStatus", "VerificationRevision", "CreatedAt")
            VALUES ({candidate.Id}, {candidate.UserProfileId}, {(int)candidate.VerificationStatus}, {0L}, {candidate.CreatedAt})
            ON CONFLICT ("UserProfileId") DO NOTHING
            """, ct);
        if (inserted == 1)
        {
            var tenant = new Tenant(candidate.Id, name, now);
            db.Add(tenant);
            db.Add(new TenantMember(tenant.Id, profile.Id, now));
            await db.SaveChangesAsync(ct);
        }
        // Existing graphs are read-only: a retry never recreates a revoked/missing owner membership.
        var result = await FindForOwner(profile.Id, ct);
        if (result == null) return new(null, OnboardingError.AccessDenied); // Disposal rolls back any uncommitted writes.
        if (!string.Equals(result.BusinessName, name, StringComparison.Ordinal)) return new(null, OnboardingError.BusinessNameConflict);
        await transaction.CommitAsync(ct);
        return new(result, null);
    }

    public async Task<TenantView?> FindOwnedTenantAsync(IdentityKey identity, Guid tenantId, CancellationToken ct)
    {
        var profile = await profiles.FindAsync(identity, ct);
        if (profile == null || tenantId == Guid.Empty) return null;
        return await (from tenant in db.Tenants.AsNoTracking()
                      join seller in db.SellerProfiles on tenant.SellerProfileId equals seller.Id
                      join member in db.TenantMembers on tenant.Id equals member.TenantId
                      where tenant.Id == tenantId && seller.UserProfileId == profile.Id &&
                            member.UserProfileId == profile.Id && member.Role == TenantRole.Owner
                      select new TenantView(tenant.Id, tenant.BusinessName, tenant.CreatedAt)).SingleOrDefaultAsync(ct);
    }

    private async Task<SellerOnboardingView?> FindForOwner(Guid profileId, CancellationToken ct)
    {
        var row = await (from seller in db.SellerProfiles.AsNoTracking()
                         join tenant in db.Tenants on seller.Id equals tenant.SellerProfileId
                         join member in db.TenantMembers on tenant.Id equals member.TenantId
                         where seller.UserProfileId == profileId && member.UserProfileId == profileId && member.Role == TenantRole.Owner
                         select new { seller.Id, TenantId = tenant.Id, tenant.BusinessName, seller.VerificationStatus, seller.CreatedAt }).SingleOrDefaultAsync(ct);
        return row == null ? null : new(row.Id, row.TenantId, row.BusinessName, row.VerificationStatus.ToString(), row.CreatedAt);
    }
}
