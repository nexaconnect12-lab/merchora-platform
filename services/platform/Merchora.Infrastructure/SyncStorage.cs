using Microsoft.EntityFrameworkCore;
using Merchora.Domain;

namespace Merchora.Infrastructure;

public sealed class StudioBlock
{
    public Guid TenantId { get; init; }
    public Guid StoreId { get; init; }
    public Guid ProfileId { get; init; }
    public Guid DraftId { get; init; }
    public int Offset { get; init; }
    public required string Manifest { get; init; }
    public required byte[] Bytes { get; init; }
    public long Expires { get; init; }
}

public sealed class StudioReceipt
{
    public Guid TenantId { get; init; }
    public Guid StoreId { get; init; }
    public Guid DraftId { get; init; }
    public Guid ProfileId { get; init; }
    public int Revision { get; init; }
    public required string Manifest { get; init; }
}

public sealed class StudioAngle
{
    public Guid TenantId { get; init; }
    public Guid StoreId { get; init; }
    public Guid DraftId { get; init; }
    public int Slot { get; init; }
    public Guid ObjectId { get; init; } = Guid.NewGuid();
    public required string Type { get; init; }
    public int Length { get; init; }
    public required string Digest { get; init; }
    // Durable delivery queue. Cleared only after a verified create-only object write.
    public byte[]? Pending { get; set; }
}

internal static class SyncStorage
{
    public static void Configure(ModelBuilder model)
    {
        var block = model.Entity<StudioBlock>();
        block.HasKey(x => new { x.TenantId, x.StoreId, x.ProfileId, x.DraftId, x.Offset });
        block.HasOne<Store>().WithMany().HasForeignKey(x => new { x.TenantId, x.StoreId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        block.HasIndex(x => new { x.TenantId, x.StoreId, x.ProfileId, x.Expires });
        block.ToTable("StudioBlocks", t => t.HasCheckConstraint("CK_Block_Size",
            """ "Offset" >= 0 AND "Offset" + length("Bytes") <= 33554432 AND length("Bytes") BETWEEN 1 AND 1048576 """));
        var receipt = model.Entity<StudioReceipt>();
        receipt.HasKey(x => new { x.TenantId, x.StoreId, x.DraftId, x.Revision });
        receipt.HasOne<StudioDraft>().WithMany().HasForeignKey(x => new { x.TenantId, x.StoreId, x.DraftId })
            .OnDelete(DeleteBehavior.Restrict);
        receipt.ToTable("StudioReceipts");
        var angle = model.Entity<StudioAngle>();
        angle.HasKey(x => new { x.TenantId, x.StoreId, x.DraftId, x.Slot });
        angle.HasOne<StudioDraft>().WithMany().HasForeignKey(x => new { x.TenantId, x.StoreId, x.DraftId })
            .OnDelete(DeleteBehavior.Restrict);
        angle.HasIndex(x => x.ObjectId).IsUnique();
        angle.HasIndex(x => new { x.TenantId, x.StoreId, x.DraftId, x.Digest }).IsUnique();
        angle.ToTable("StudioAngles", t => t.HasCheckConstraint("CK_Angle",
            """ "Slot" BETWEEN 0 AND 5 AND length("Digest") = 64 AND "Length" BETWEEN 12 AND 10000000 AND ("Pending" IS NULL OR length("Pending") = "Length") """));
    }
}
