using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

internal static class LegacyReviewFence
{
    // Shared unmigrated databases remain compatible. Failure to read an installed fence fails closed.
    internal static async Task<bool> Installed(PlatformDbContext db, CancellationToken ct)
    {
        if (!db.Database.IsNpgsql()) return true;
        return await db.Database.SqlQueryRaw<bool>("SELECT to_regclass(format('%I.\"ReviewV2ManagedCases\"',current_schema())) IS NOT NULL AS \"Value\"").SingleAsync(ct);
    }
    internal static async Task<bool> Managed(PlatformDbContext db, Guid seller, CancellationToken ct) =>
        await Installed(db, ct) && await db.Set<ReviewV2ManagedCase>().AnyAsync(x => x.SellerId == seller, ct);
}
