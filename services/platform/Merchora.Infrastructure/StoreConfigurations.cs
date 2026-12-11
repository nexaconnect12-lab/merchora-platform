using Merchora.Application;
using Merchora.Domain;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed class StoreConfigurations(PlatformDbContext db, IUserProfiles profiles, TimeProvider clock) : IStoreConfigurations
{
    public Task<StoreConfigurationView?> FindAsync(IdentityKey identity, Guid tenantId, Guid storeId, CancellationToken ct)
    {
        var members = StoreAuthorization.ScopedMembers(db, identity, tenantId, storeId);
        return (from store in db.Stores.AsNoTracking()
                where store.Id == storeId && store.TenantId == tenantId && members.Any()
                join config in db.StoreConfigurations.AsNoTracking() on new { store.TenantId, StoreId = store.Id } equals new { config.TenantId, config.StoreId } into configurations
                from config in configurations.DefaultIfEmpty()
                select new StoreConfigurationView(tenantId, storeId, config == null ? "" : config.Description,
                    config == null ? "" : config.BusinessCountry, config == null ? "" : config.DefaultCurrency,
                    config == null ? "" : config.PreferredLanguage, config == null ? "" : config.DeliveryPolicy,
                    config == null ? "" : config.ReturnPolicy, config == null ? "" : config.CancellationPolicy,
                    config == null ? 0 : config.Revision, config == null ? null : config.UpdatedAt)).SingleOrDefaultAsync(ct);
    }

    public async Task<ConfigurationResult> ReplaceAsync(IdentityKey identity, Guid tenantId, Guid storeId, long expectedRevision, StoreConfigurationInput input, CancellationToken ct)
    {
        if (expectedRevision < 0 || expectedRevision == long.MaxValue ||
            !StoreConfigurationInput.TryCreate(input.Description, input.BusinessCountry, input.DefaultCurrency, input.PreferredLanguage,
                input.DeliveryPolicy, input.ReturnPolicy, input.CancellationPolicy, out var value)) throw new ArgumentException("Invalid store configuration.");
        var profile = await profiles.FindAsync(identity, ct);
        if (profile == null) return new(null, ConfigurationError.AccessDenied);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (db.Database.IsNpgsql())
        {
            // Same ownership lock order as store creation; grants cannot be revoked during an authorized write.
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"TenantMembers\" WHERE \"TenantId\" = {tenantId} AND \"UserProfileId\" = {profile.Id} FOR UPDATE", ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"StoreMembers\" WHERE \"TenantId\" = {tenantId} AND \"StoreId\" = {storeId} AND \"UserProfileId\" = {profile.Id} FOR UPDATE", ct);
        }
        if (!await StoreAuthorization.ScopedMembers(db, identity, tenantId, storeId).AnyAsync(ct)) return new(null, ConfigurationError.AccessDenied);
        var now = clock.GetUtcNow();
        int changed;
        if (expectedRevision == 0)
            changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "StoreConfigurations" ("TenantId", "StoreId", "Description", "BusinessCountry", "DefaultCurrency", "PreferredLanguage",
                    "DeliveryPolicy", "ReturnPolicy", "CancellationPolicy", "Revision", "UpdatedAt")
                VALUES ({tenantId}, {storeId}, {value.Description}, {value.BusinessCountry}, {value.DefaultCurrency}, {value.PreferredLanguage},
                    {value.DeliveryPolicy}, {value.ReturnPolicy}, {value.CancellationPolicy}, {1L}, {now})
                ON CONFLICT ("TenantId", "StoreId") DO NOTHING
                """, ct);
        else
            changed = await db.StoreConfigurations.Where(x => x.TenantId == tenantId && x.StoreId == storeId && x.Revision == expectedRevision)
                .ExecuteUpdateAsync(set => set.SetProperty(x => x.Description, value.Description).SetProperty(x => x.BusinessCountry, value.BusinessCountry)
                    .SetProperty(x => x.DefaultCurrency, value.DefaultCurrency).SetProperty(x => x.PreferredLanguage, value.PreferredLanguage)
                    .SetProperty(x => x.DeliveryPolicy, value.DeliveryPolicy).SetProperty(x => x.ReturnPolicy, value.ReturnPolicy)
                    .SetProperty(x => x.CancellationPolicy, value.CancellationPolicy).SetProperty(x => x.Revision, expectedRevision + 1)
                    .SetProperty(x => x.UpdatedAt, now), ct);
        if (changed != 1) return new(null, ConfigurationError.RevisionConflict);
        var result = await FindAsync(identity, tenantId, storeId, ct);
        await transaction.CommitAsync(ct);
        return new(result, null);
    }
}
