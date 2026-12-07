using Merchora.Application;
using Merchora.Domain;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed class Stores(PlatformDbContext db, IUserProfiles profiles, ISellerOnboarding onboarding, TimeProvider clock) : IStores
{
    public async Task<StoreCreationResult> CreateAsync(IdentityKey identity, Guid tenantId, string name, string slug, CancellationToken ct)
    {
        if (!Tenant.TryNormalizeName(name, out var normalizedName) || !Store.TryNormalizeSlug(slug, out var normalizedSlug))
            throw new ArgumentException("Invalid store name or slug.");
        var profile = await profiles.FindAsync(identity, ct);
        if (profile == null) return new(null, StoreCreationError.AccessDenied);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Lock ownership during creation so revocation cannot race the grant. SQLite tests use their transaction lock.
        if (db.Database.IsNpgsql())
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"TenantMembers\" WHERE \"TenantId\" = {tenantId} AND \"UserProfileId\" = {profile.Id} FOR UPDATE", ct);
        if (await onboarding.FindOwnedTenantAsync(identity, tenantId, ct) == null) return new(null, StoreCreationError.AccessDenied);
        var candidate = new Store(tenantId, normalizedName, normalizedSlug, clock.GetUtcNow());
        var inserted = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "Stores" ("Id", "TenantId", "Name", "Slug", "PublicationStatus", "CreatedAt")
            VALUES ({candidate.Id}, {candidate.TenantId}, {candidate.Name}, {candidate.Slug}, {(int)candidate.PublicationStatus}, {candidate.CreatedAt})
            ON CONFLICT ("Slug") DO NOTHING
            """, ct);
        if (inserted == 1)
        {
            db.Add(new StoreMember { TenantId = tenantId, StoreId = candidate.Id, UserProfileId = profile.Id,
                CanEditProducts = true, CanApproveProducts = true });
            await db.SaveChangesAsync(ct);
        }
        var persisted = await db.Stores.AsNoTracking().SingleAsync(store => store.Slug == normalizedSlug, ct);
        // Global slug collisions have the same response regardless of which business owns the slug.
        if (persisted.TenantId != tenantId || persisted.Name != normalizedName) return new(null, StoreCreationError.Conflict);
        if (!await db.StoreMembers.AnyAsync(member => member.TenantId == tenantId && member.StoreId == persisted.Id && member.UserProfileId == profile.Id, ct))
            return new(null, StoreCreationError.AccessDenied); // Never recreate a revoked membership.
        await transaction.CommitAsync(ct);
        return new(View(persisted), null);
    }

    public async Task<StoreView?> FindAsync(IdentityKey identity, Guid tenantId, Guid storeId, CancellationToken ct)
    {
        var query = StoreAuthorization.ScopedMembers(db, identity, tenantId, storeId);
        var store = await db.Stores.AsNoTracking().SingleOrDefaultAsync(x => x.Id == storeId && x.TenantId == tenantId && query.Any(), ct);
        return store == null ? null : View(store);
    }
    private static StoreView View(Store store) => new(store.Id, store.TenantId, store.Name, store.Slug, store.PublicationStatus.ToString(), store.CreatedAt);
}
