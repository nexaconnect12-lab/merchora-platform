using Merchora.Application;
using Merchora.Domain;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed class StoreMembership
{
    public Guid Id { get; set; }
    public string Issuer { get; set; } = "";
    public string Subject { get; set; } = "";
    public Guid TenantId { get; set; }
    public Guid StoreId { get; set; }
    public bool CanEditProducts { get; set; }
    public bool CanApproveProducts { get; set; }
}

public sealed class PlatformDbContext(DbContextOptions<PlatformDbContext> options) : DbContext(options)
{
    public DbSet<StoreMembership> StoreMemberships => Set<StoreMembership>();
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();
    public DbSet<SellerProfile> SellerProfiles => Set<SellerProfile>();
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<TenantMember> TenantMembers => Set<TenantMember>();
    protected override void OnModelCreating(ModelBuilder model)
    {
        var membership = model.Entity<StoreMembership>();
        membership.HasKey(x => x.Id);
        membership.Property(x => x.Issuer).HasMaxLength(500);
        membership.Property(x => x.Subject).HasMaxLength(200);
        membership.HasIndex(x => new { x.Issuer, x.Subject, x.TenantId, x.StoreId }).IsUnique();
        var profile = model.Entity<UserProfile>();
        profile.HasKey(x => x.Id);
        var issuer = profile.Property(x => x.Issuer).HasMaxLength(UserProfile.MaxIssuerLength);
        var subject = profile.Property(x => x.Subject).HasMaxLength(UserProfile.MaxSubjectLength);
        // Identity references are exact and case-sensitive; never normalize or merge them by email.
        if (Database.IsNpgsql()) { issuer.UseCollation("C"); subject.UseCollation("C"); }
        profile.HasIndex(x => new { x.Issuer, x.Subject }).IsUnique();
        var seller = model.Entity<SellerProfile>();
        seller.HasKey(x => x.Id);
        seller.HasIndex(x => x.UserProfileId).IsUnique();
        seller.HasOne<UserProfile>().WithMany().HasForeignKey(x => x.UserProfileId).OnDelete(DeleteBehavior.Restrict);
        seller.ToTable(table => table.HasCheckConstraint("CK_SellerProfiles_VerificationStatus", "\"VerificationStatus\" IN (0, 1, 2, 3)"));
        var tenant = model.Entity<Tenant>();
        tenant.HasKey(x => x.Id);
        tenant.Property(x => x.BusinessName).HasMaxLength(Tenant.MaxBusinessNameLength);
        tenant.HasIndex(x => x.SellerProfileId).IsUnique(); // One initial onboarding tenant per seller.
        tenant.HasOne<SellerProfile>().WithMany().HasForeignKey(x => x.SellerProfileId).OnDelete(DeleteBehavior.Restrict);
        var member = model.Entity<TenantMember>();
        member.HasKey(x => new { x.TenantId, x.UserProfileId });
        member.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        member.HasOne<UserProfile>().WithMany().HasForeignKey(x => x.UserProfileId).OnDelete(DeleteBehavior.Restrict);
        member.HasIndex(x => x.TenantId).IsUnique().HasFilter("\"Role\" = 0").HasDatabaseName("IX_TenantMembers_OneOwner");
        member.ToTable(table => table.HasCheckConstraint("CK_TenantMembers_Role", "\"Role\" = 0"));
    }
}

// Every lookup binds both identity and the requested tenant/store. There is no default grant.
public sealed class StoreAuthorization(PlatformDbContext db) : IStoreAuthorization
{
    public Task<bool> AllowsAsync(IdentityKey identity, Guid tenantId, Guid storeId, StorePermission permission, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(identity.Issuer) || string.IsNullOrWhiteSpace(identity.Subject) ||
            tenantId == Guid.Empty || storeId == Guid.Empty || !Enum.IsDefined(permission)) return Task.FromResult(false);
        return db.StoreMemberships.AsNoTracking().AnyAsync(x => x.Issuer == identity.Issuer && x.Subject == identity.Subject &&
            x.TenantId == tenantId && x.StoreId == storeId &&
            (permission == StorePermission.EditProducts ? x.CanEditProducts : x.CanApproveProducts), ct);
    }
}
