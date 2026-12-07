using Merchora.Application;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Tests;

internal static class StoreTestData
{
    public static async Task<StoreMember> Seed(PlatformDbContext db, IdentityKey identity, bool edit = true, Guid? tenantId = null, Guid? storeId = null)
    {
        var profile = await db.UserProfiles.SingleOrDefaultAsync(x => x.Issuer == identity.Issuer && x.Subject == identity.Subject);
        if (profile == null) { profile = new UserProfile(identity.Issuer, identity.Subject, DateTimeOffset.UtcNow); db.Add(profile); await db.SaveChangesAsync(); }
        var seller = await db.SellerProfiles.SingleOrDefaultAsync(x => x.UserProfileId == profile.Id);
        if (seller == null) { seller = new SellerProfile(profile.Id, DateTimeOffset.UtcNow); db.Add(seller); await db.SaveChangesAsync(); }
        var tenant = await db.Tenants.SingleOrDefaultAsync(x => x.SellerProfileId == seller.Id);
        if (tenant == null)
        {
            tenant = new Tenant(seller.Id, "Fixture business", DateTimeOffset.UtcNow);
            if (tenantId.HasValue) db.Entry(tenant).Property(x => x.Id).CurrentValue = tenantId.Value;
            db.Add(tenant); db.Add(new TenantMember(tenant.Id, profile.Id, DateTimeOffset.UtcNow)); await db.SaveChangesAsync();
        }
        var store = new Store(tenant.Id, "Fixture store", "fixture-" + Guid.NewGuid().ToString("N"), DateTimeOffset.UtcNow);
        if (storeId.HasValue) db.Entry(store).Property(x => x.Id).CurrentValue = storeId.Value;
        db.Add(store);
        var member = new StoreMember { TenantId = tenant.Id, StoreId = store.Id, UserProfileId = profile.Id, CanEditProducts = edit, CanApproveProducts = true };
        db.Add(member); await db.SaveChangesAsync(); return member;
    }
}
