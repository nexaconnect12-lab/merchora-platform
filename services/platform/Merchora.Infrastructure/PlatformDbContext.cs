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
    public Task CheckCommercialSchema(CancellationToken ct)=>Set<CommercialEvent>().AsNoTracking().Take(0).ToListAsync(ct);
    public DbSet<StoreMembership> StoreMemberships => Set<StoreMembership>();
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();
    public DbSet<SellerProfile> SellerProfiles => Set<SellerProfile>();
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<TenantMember> TenantMembers => Set<TenantMember>();
    public DbSet<Store> Stores => Set<Store>();
    public DbSet<StoreMember> StoreMembers => Set<StoreMember>();
    public DbSet<StoreConfiguration> StoreConfigurations => Set<StoreConfiguration>();
    protected override void OnModelCreating(ModelBuilder model)
    {
        var events=model.Entity<CommercialEvent>();
        events.ToTable("CommercialEvents");
        events.HasKey(e=>new {e.Tenant,e.Sequence});
        events.HasIndex(e=>new {e.Tenant,e.Operation}).IsUnique();
        events.HasOne<Tenant>().WithMany().HasForeignKey(e=>e.Tenant).OnDelete(DeleteBehavior.Restrict);
        events.HasOne<UserProfile>().WithMany().HasForeignKey(e=>e.Actor).OnDelete(DeleteBehavior.Restrict);
        events.Property(e=>e.Kind).HasMaxLength(40);
        events.Property(e=>e.Payload).HasMaxLength(65536);
        VerificationPersistenceModel.Configure(model, Database.IsNpgsql());
        ReviewPersistenceModel.Configure(model, Database.IsNpgsql());
        ReviewV2PersistenceModel.Configure(model, Database.IsNpgsql());
        ReviewV2DecisionModel.Configure(model, Database.IsNpgsql());
        ReviewV2LifecycleModel.Configure(model, Database.IsNpgsql());
        ReviewV2SecurityWebModel.Configure(model, Database.IsNpgsql());
        SourcePersistenceModel.Configure(model, Database.IsNpgsql());
        SourceCutoverModel.Configure(model);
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
        seller.Property(x => x.VerificationRevision).IsConcurrencyToken();
        seller.ToTable(table => table.HasCheckConstraint("CK_SellerProfiles_VerificationRevision", "\"VerificationRevision\" >= 0"));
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
        var store = model.Entity<Store>();
        store.HasKey(x => x.Id);
        store.HasAlternateKey(x => new { x.TenantId, x.Id });
        store.Property(x => x.Name).HasMaxLength(Tenant.MaxBusinessNameLength);
        var slug = store.Property(x => x.Slug).HasMaxLength(63);
        if (Database.IsNpgsql()) slug.UseCollation("C");
        store.HasIndex(x => x.Slug).IsUnique();
        store.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        store.ToTable(table => table.HasCheckConstraint("CK_Stores_PublicationStatus", "\"PublicationStatus\" = 0"));
        store.ToTable(table => table.HasCheckConstraint("CK_Stores_Slug", Database.IsNpgsql()
            ? "\"Slug\" ~ '^[a-z0-9]+(-[a-z0-9]+)*$' AND char_length(\"Slug\") BETWEEN 3 AND 63"
            : "\"Slug\" = lower(\"Slug\") AND length(\"Slug\") BETWEEN 3 AND 63"));
        var storeMember = model.Entity<StoreMember>();
        storeMember.HasKey(x => new { x.TenantId, x.StoreId, x.UserProfileId });
        storeMember.HasOne<Store>().WithMany().HasForeignKey(x => new { x.TenantId, x.StoreId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        storeMember.HasOne<UserProfile>().WithMany().HasForeignKey(x => x.UserProfileId).OnDelete(DeleteBehavior.Restrict);
        SyncStorage.Configure(model);
        var rehearsal=model.Entity<PreviewOrder>();
        rehearsal.ToTable("PreviewOrders");
        rehearsal.HasKey(o=>new {o.TenantId,o.StoreId,o.Id});
        rehearsal.Property(o=>o.Revision).IsConcurrencyToken();
        rehearsal.HasOne<Store>().WithMany().HasForeignKey(o=>new {o.TenantId,o.StoreId})
            .HasPrincipalKey(s=>new {s.TenantId,s.Id}).OnDelete(DeleteBehavior.Restrict);
        var read=model.Entity<ActivityRead>();
        read.ToTable("OrderActivityReads");
        read.HasKey(r=>new {r.TenantId,r.StoreId,r.OrderId,r.Recipient,r.Seller});
        read.HasOne<PreviewOrder>().WithMany().HasForeignKey(r=>new {r.TenantId,r.StoreId,r.OrderId})
            .OnDelete(DeleteBehavior.Cascade);
        read.Property(r=>r.Through).IsConcurrencyToken();
        var master=model.Entity<CatalogProduct>();
        master.HasKey(p=>new {p.TenantId,p.StoreId,p.Id});
        master.HasIndex(p=>new {p.TenantId,p.StoreId,p.DraftId}).IsUnique();
        master.HasOne<StudioDraft>().WithMany().HasForeignKey(p=>new {p.TenantId,p.StoreId,p.DraftId}).OnDelete(DeleteBehavior.Restrict);
        master.Property(p=>p.Revision).IsConcurrencyToken();
        master.Property(p=>p.Snapshot).HasConversion(
            v=>System.Text.Json.JsonSerializer.Serialize(v,(System.Text.Json.JsonSerializerOptions?)null),
            v=>System.Text.Json.JsonSerializer.Deserialize<ProductSnapshot>(v,(System.Text.Json.JsonSerializerOptions?)null)!);
        master.Property(p=>p.Listings).HasConversion(
            v=>System.Text.Json.JsonSerializer.Serialize(v,(System.Text.Json.JsonSerializerOptions?)null),
            v=>System.Text.Json.JsonSerializer.Deserialize<StoreListing[]>(v,(System.Text.Json.JsonSerializerOptions?)null));
        master.ToTable("CatalogProducts");

        var variant = model.Entity<ProductVariant>();
        variant.HasKey(v => new {v.TenantId,v.StoreId,v.DraftId,v.Id});
        variant.HasOne<StudioDraft>().WithMany().HasForeignKey(v => new {v.TenantId,v.StoreId,v.DraftId}).OnDelete(DeleteBehavior.Restrict);
        variant.HasIndex(v => new {v.TenantId,v.StoreId,v.SkuKey}).IsUnique();
        variant.HasIndex(v => new {v.TenantId,v.StoreId,v.DraftId,v.SizeKey,v.ColorKey}).IsUnique();
        variant.Property(v => v.Revision).IsConcurrencyToken();
        variant.Property(v=>v.Stock).HasConversion(
            v=>System.Text.Json.JsonSerializer.Serialize(v,(System.Text.Json.JsonSerializerOptions?)null),
            v=>System.Text.Json.JsonSerializer.Deserialize<InventoryItem>(v,(System.Text.Json.JsonSerializerOptions?)null));
        variant.Property(v=>v.Price).HasConversion(
            v=>System.Text.Json.JsonSerializer.Serialize(v,(System.Text.Json.JsonSerializerOptions?)null),
            v=>System.Text.Json.JsonSerializer.Deserialize<VariantPrice>(v,(System.Text.Json.JsonSerializerOptions?)null));
        variant.Property(v=>v.Quotes).HasConversion(
            v=>System.Text.Json.JsonSerializer.Serialize(v,(System.Text.Json.JsonSerializerOptions?)null),
            v=>System.Text.Json.JsonSerializer.Deserialize<ChannelPrice[]>(v,(System.Text.Json.JsonSerializerOptions?)null));
        variant.ToTable("ProductVariants");

        var availability = model.Entity<SourcingAvailability>();
        availability.HasKey(a => new { a.TenantId,a.StoreId,a.DraftId,a.ShopId });
        availability.HasOne<SourceLink>().WithMany().HasForeignKey(a => new { a.TenantId,a.StoreId,a.DraftId })
            .OnDelete(DeleteBehavior.Restrict);
        availability.HasOne<SourceShop>().WithMany().HasForeignKey(a => new { a.TenantId,a.StoreId,a.ShopId })
            .OnDelete(DeleteBehavior.Restrict);
        availability.Property(a => a.Revision).IsConcurrencyToken();
        availability.ToTable("SourcingAvailability", t => t.HasCheckConstraint("CK_SourcingAvailability",
            "\"Mode\" IN ('ready-stock','pre-order','personal-shopper') AND " +
            "\"PurchaseStatus\" IN ('not-purchased','ordered','purchased','returned') AND " +
            "\"Availability\" IN ('unknown','available','unavailable') AND " +
            "(\"Availability\" = 'unknown' OR \"LastCheckedAt\" IS NOT NULL) AND " +
            "(\"Mode\" <> 'ready-stock' OR \"Availability\" <> 'available' OR \"PurchaseStatus\" = 'purchased') AND " +
            "\"Revision\" > 0 AND \"DraftRevision\" > 0 AND \"ShopRevision\" > 0 AND \"SourceRevision\" > 0"));

        var file = model.Entity<SourceDocument>();
        file.HasKey(f => new { f.TenantId,f.StoreId,f.DraftId,f.ShopId,f.Id });
        file.HasOne<SourceLink>().WithMany().HasForeignKey(f => new { f.TenantId,f.StoreId,f.DraftId })
            .OnDelete(DeleteBehavior.Restrict);
        file.HasOne<SourceShop>().WithMany().HasForeignKey(f => new { f.TenantId,f.StoreId,f.ShopId })
            .OnDelete(DeleteBehavior.Restrict);
        file.HasIndex(f => f.ObjectId).IsUnique();
        file.HasIndex(f => new { f.TenantId,f.StoreId,f.DraftId,f.ShopId,f.Digest }).IsUnique();
        file.Property(f => f.Revision).IsConcurrencyToken();
        file.Property(f => f.Type).HasMaxLength(32);
        file.Property(f => f.Kind).HasMaxLength(16);
        file.ToTable("SourceDocuments", t => t.HasCheckConstraint("CK_SourceDocuments",
            "\"Length\" BETWEEN 12 AND 10000000 AND length(\"Digest\") = 32 AND \"Revision\" > 0 " +
            "AND \"Kind\" IN ('receipt','supporting','authenticity') " +
            "AND \"Type\" IN ('image/png','image/jpeg','image/webp','application/pdf')"));

        var purchase = model.Entity<PurchaseCost>();
        purchase.HasKey(p => new { p.TenantId,p.StoreId,p.DraftId,p.ShopId });
        purchase.HasOne<SourceLink>().WithMany().HasForeignKey(p => new { p.TenantId,p.StoreId,p.DraftId })
            .OnDelete(DeleteBehavior.Restrict);
        purchase.HasOne<SourceShop>().WithMany().HasForeignKey(p => new { p.TenantId,p.StoreId,p.ShopId })
            .OnDelete(DeleteBehavior.Restrict);
        purchase.Property(p => p.Revision).IsConcurrencyToken();
        purchase.Property(p => p.Currency).HasMaxLength(3);
        purchase.Property(p => p.Retail).HasPrecision(14,2);
        purchase.Property(p => p.Discounted).HasPrecision(14,2);
        purchase.Property(p => p.Cost).HasPrecision(14,2);
        // SQLite maps decimal to text, which makes range checks lexicographic.
        if (Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
        {
            purchase.Property(p => p.Retail).HasConversion(v => (long)(v * 100m),v => v / 100m);
            purchase.Property(p => p.Discounted).HasConversion(v => (long)(v * 100m),v => v / 100m);
            purchase.Property(p => p.Cost).HasConversion(v => (long)(v * 100m),v => v / 100m);
        }
        purchase.ToTable("PurchaseCosts", t =>
        {
            t.HasCheckConstraint("CK_PurchaseCosts_Amounts",
                "\"Revision\" > 0 AND \"Retail\" > 0 AND \"Discounted\" BETWEEN 0 AND \"Retail\" AND \"Cost\" >= 0");
            t.HasCheckConstraint("CK_PurchaseCosts_Currency",
                "\"Currency\" IN ('" + StoreConfigurationInput.Currencies.Replace(" ", "','") + "')");
        });

        var shop = model.Entity<SourceShop>();
        shop.ToTable("SourceShops");
        shop.HasKey(s => new { s.TenantId, s.StoreId, s.Id });
        shop.HasOne<Store>().WithMany().HasForeignKey(s => new { s.TenantId, s.StoreId })
            .HasPrincipalKey(s => new { s.TenantId, s.Id }).OnDelete(DeleteBehavior.Restrict);
        shop.HasIndex(s => new { s.TenantId, s.StoreId, s.Country, s.Name, s.Branch }).IsUnique();
        shop.Property(s => s.Name).HasMaxLength(120);
        shop.Property(s => s.Branch).HasMaxLength(120);
        shop.Property(s => s.Country).HasMaxLength(2);
        shop.Property(s => s.Currency).HasMaxLength(3);
        shop.Property(s => s.Revision).IsConcurrencyToken();

        var source = model.Entity<SourceLink>();
        source.ToTable("DraftSources");
        source.HasKey(l => new { l.TenantId, l.StoreId, l.DraftId });
        source.HasOne<StudioDraft>().WithMany().HasForeignKey(l => new { l.TenantId, l.StoreId, l.DraftId })
            .OnDelete(DeleteBehavior.Restrict);
        source.HasOne<SourceShop>().WithMany().HasForeignKey(l => new { l.TenantId, l.StoreId, l.ShopId })
            .OnDelete(DeleteBehavior.Restrict);
        source.Property(l => l.SupplierReference).HasMaxLength(120);
        source.Property(l => l.Notes).HasMaxLength(1000);
        source.Property(l => l.Revision).IsConcurrencyToken();

        var draft = model.Entity<StudioDraft>();
        draft.HasKey(x => new { x.TenantId, x.StoreId, x.Id });
        draft.HasOne<Store>().WithMany().HasForeignKey(x => new { x.TenantId, x.StoreId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        draft.Property(x => x.Recognition).HasMaxLength(12);
        draft.Property(x => x.Name).HasMaxLength(120);
        draft.Property(x => x.Revision).IsConcurrencyToken();
        draft.ToTable("StudioDrafts", table =>
        {
            table.HasCheckConstraint("CK_Studio_Revision", "\"Revision\" > 0");
            table.HasCheckConstraint("CK_Studio_Capture", "length(\"Capture\") = 196608");
        });

        var approval=model.Entity<PhotoApproval>();
        approval.HasKey(a=>new {a.TenantId,a.StoreId,a.DraftId,a.Number});
        approval.HasIndex(a=>new {a.TenantId,a.StoreId,a.DraftId,a.Operation}).IsUnique();
        approval.HasOne<PhotoVersion>().WithMany().HasForeignKey(a=>new {a.TenantId,a.StoreId,a.DraftId,a.Number})
            .OnDelete(DeleteBehavior.Restrict);
        approval.ToTable("PhotoApprovals",t=>t.HasCheckConstraint("CK_PhotoApproval",
            """ "Number" BETWEEN 1 AND "Head" AND "Head" <= 50 AND "Revision" > 0 AND length("Digest") = 32 """));

        var version = model.Entity<PhotoVersion>();
        version.HasKey(x => new { x.TenantId, x.StoreId, x.DraftId, x.Number });
        version.HasIndex(x => new { x.TenantId, x.StoreId, x.DraftId, x.Operation }).IsUnique();
        version.HasOne<StudioDraft>().WithMany().HasForeignKey(x => new { x.TenantId, x.StoreId, x.DraftId })
            .OnDelete(DeleteBehavior.Restrict);
        version.Property(x => x.Source).HasMaxLength(16);
        version.Property(x => x.Method).HasMaxLength(40);
        version.Property(x => x.Edit).HasMaxLength(256).HasConversion(
            edit => System.Text.Json.JsonSerializer.Serialize(edit, (System.Text.Json.JsonSerializerOptions?)null),
            json => System.Text.Json.JsonSerializer.Deserialize<PhotoEdit>(json, (System.Text.Json.JsonSerializerOptions?)null));
        version.ToTable("PhotoVersions", t => t.HasCheckConstraint("CK_PhotoVersion",
            """ "Number" BETWEEN 1 AND 50 AND "Revision" > 0 AND "Width" BETWEEN 1 AND 1024 AND "Height" BETWEEN 1 AND 1024 AND length("Bytes") BETWEEN 1 AND 5000000 AND length("SourceDigest") = 32 AND length("Digest") = 32 """));

        var history = model.Entity<StudioEvidence>();
        history.ToTable("StudioEvidence");
        history.HasKey(x => new { x.TenantId, x.StoreId, x.DraftId, x.Revision, x.Field });
        history.HasOne<StudioDraft>().WithMany().HasForeignKey(x => new { x.TenantId, x.StoreId, x.DraftId })
            .OnDelete(DeleteBehavior.Restrict);
        history.Property(x => x.Field).HasMaxLength(32);
        history.Property(x => x.Origin).HasMaxLength(32);
        history.Property(x => x.Value).HasMaxLength(2000);
        history.Property(x => x.Previous).HasMaxLength(2000);
        history.Property(x => x.Evidence).HasMaxLength(240);

        var fact = model.Entity<StudioFact>();
        fact.HasKey(x => new { x.TenantId, x.StoreId, x.DraftId, x.Field });
        fact.HasOne<StudioDraft>().WithMany(x => x.Facts)
            .HasForeignKey(x => new { x.TenantId, x.StoreId, x.DraftId }).OnDelete(DeleteBehavior.Restrict);
        fact.Property(x => x.Source).HasConversion<string>().HasMaxLength(32);
        fact.Property(x => x.Value).HasMaxLength(2000);
        var skuValue = Database.IsNpgsql() ? "upper(\"Value\" COLLATE \"C\")" : "upper(\"Value\")";
        fact.Property<string>("SkuKey").HasMaxLength(64)
            .HasComputedColumnSql($"CASE WHEN \"Field\" IN ('sellerSku','manufacturerSku') THEN {skuValue} END", stored: true);
        fact.HasIndex("TenantId", "StoreId", "Field", "SkuKey").IsUnique().HasDatabaseName("UX_StudioFacts_StoreSku");
        var padded = Database.IsNpgsql() ? """lpad("Value", 14, '0')""" : """substr('00000000000000' || "Value", -14)""";
        fact.Property<string>("GtinKey").HasMaxLength(14)
            .HasComputedColumnSql($"CASE WHEN \"Field\" = 'gtin' THEN {padded} END", stored: true);
        fact.HasIndex("TenantId", "StoreId", "GtinKey").IsUnique().HasDatabaseName("UX_StudioFacts_StoreGtin");
        var digits = Database.IsNpgsql() ? """ "Value" COLLATE "C" ~ '^[0-9]+$' """ : """ "Value" NOT GLOB '*[^0-9]*' """;
        var weighted = string.Join(" + ", Enumerable.Range(1, 14).Select(position =>
            $"CAST(substr(\"GtinKey\", {position}, 1) AS integer) * {(position % 2 == 1 ? 3 : 1)}"));
        fact.ToTable("StudioFacts", table =>
        {
            table.HasCheckConstraint("CK_StudioFacts_Field", "\"Field\" IN ('brand','category','model','description','sellerSku','manufacturerSku','gtin','subcategory','unit','tags','color','size','material','condition','length','width','height','weight','capacity','strapDrop','sleeveLength','care','origin','warranty')");
            table.HasCheckConstraint("CK_StudioFacts_Gtin", $"""
                CASE WHEN "Field" <> 'gtin' THEN TRUE
                     WHEN length("Value") IN (8,12,13,14) AND {digits} AND "GtinKey" <> '00000000000000'
                     THEN ({weighted}) % 10 = 0 ELSE FALSE END
                """);
            table.HasCheckConstraint("CK_StudioFacts_Sku", Database.IsNpgsql()
                ? """ "SkuKey" IS NULL OR "Value" COLLATE "C" ~ '^[A-Za-z0-9][A-Za-z0-9._/-]{0,63}$' """
                : """ "SkuKey" IS NULL OR (length("Value") <= 64 AND "Value" GLOB '[A-Za-z0-9]*' AND "Value" NOT GLOB '*[^A-Za-z0-9._/-]*') """);
            table.HasCheckConstraint("CK_StudioFacts_Source", "\"Source\" IN ('UserEntered','UserConfirmed')");
            table.HasCheckConstraint("CK_StudioFacts_Value", "length(trim(\"Value\")) BETWEEN 1 AND 2000 AND (\"Field\" = 'description' OR length(\"Value\") <= 120)");
        });

        var original = model.Entity<StudioOriginal>();
        original.HasKey(x => new { x.TenantId, x.StoreId, x.DraftId });
        original.HasOne<StudioDraft>().WithOne().HasForeignKey<StudioOriginal>(x => new { x.TenantId, x.StoreId, x.DraftId })
            .OnDelete(DeleteBehavior.Restrict);
        original.HasIndex(x => x.ObjectId).IsUnique();
        original.ToTable("StudioOriginals", table =>
        {
            table.HasCheckConstraint("CK_Original_Length", "\"Length\" BETWEEN 1 AND 10000000");
            table.HasCheckConstraint("CK_Original_Digest", "length(\"Digest\") = 32");
            table.HasCheckConstraint("CK_Original_Type", "\"Type\" IN ('image/jpeg','image/png','image/webp')");
        });

        var configuration = model.Entity<StoreConfiguration>();
        configuration.HasKey(x => new { x.TenantId, x.StoreId });
        configuration.HasOne<Store>().WithMany().HasForeignKey(x => new { x.TenantId, x.StoreId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        configuration.Property(x => x.Description).HasMaxLength(2000);
        configuration.Property(x => x.BusinessCountry).HasMaxLength(2);
        configuration.Property(x => x.DefaultCurrency).HasMaxLength(3);
        configuration.Property(x => x.PreferredLanguage).HasMaxLength(3);
        configuration.Property(x => x.DeliveryPolicy).HasMaxLength(4000);
        configuration.Property(x => x.ReturnPolicy).HasMaxLength(4000);
        configuration.Property(x => x.CancellationPolicy).HasMaxLength(4000);
        configuration.Property(x => x.Revision).IsConcurrencyToken();
        configuration.ToTable(table => table.HasCheckConstraint("CK_StoreConfigurations_Revision", "\"Revision\" > 0"));
        configuration.ToTable(table => table.HasCheckConstraint("CK_StoreConfigurations_Country", "\"BusinessCountry\" IN ('" + StoreConfigurationInput.Countries.Replace(" ", "','") + "')"));
        configuration.ToTable(table => table.HasCheckConstraint("CK_StoreConfigurations_Currency", "\"DefaultCurrency\" IN ('" + StoreConfigurationInput.Currencies.Replace(" ", "','") + "')"));
        configuration.ToTable(table => table.HasCheckConstraint("CK_StoreConfigurations_Language", "\"PreferredLanguage\" IN ('" + StoreConfigurationInput.Languages.Replace(" ", "','") + "')"));
    }
}

// Every lookup binds both identity and the requested tenant/store. There is no default grant.
public sealed class StoreAuthorization(PlatformDbContext db) : IStoreAuthorization
{
    public Task<bool> AllowsAsync(IdentityKey identity, Guid tenantId, Guid storeId, StorePermission permission, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(identity.Issuer) || string.IsNullOrWhiteSpace(identity.Subject) ||
            tenantId == Guid.Empty || storeId == Guid.Empty || !Enum.IsDefined(permission)) return Task.FromResult(false);
        return ScopedMembers(db, identity, tenantId, storeId).AnyAsync(x =>
            (permission == StorePermission.EditProducts ? x.CanEditProducts : x.CanApproveProducts), ct);
    }

    // Legacy string-key StoreMemberships are preserved for review but never authorize a request.
    internal static IQueryable<StoreMember> ScopedMembers(PlatformDbContext db, IdentityKey identity, Guid tenantId, Guid storeId)
        => OwnedMembers(db, identity).Where(member => member.TenantId == tenantId && member.StoreId == storeId);

    internal static IQueryable<StoreMember> OwnedMembers(PlatformDbContext db, IdentityKey identity)
        => from member in db.StoreMembers.AsNoTracking()
           join profile in db.UserProfiles on member.UserProfileId equals profile.Id
           join store in db.Stores on new { member.TenantId, Id = member.StoreId } equals new { store.TenantId, store.Id }
           join tenant in db.Tenants on store.TenantId equals tenant.Id
           join seller in db.SellerProfiles on tenant.SellerProfileId equals seller.Id
           join owner in db.TenantMembers on new { member.TenantId, member.UserProfileId } equals new { owner.TenantId, owner.UserProfileId }
           where profile.Issuer == identity.Issuer && profile.Subject == identity.Subject &&
                 seller.UserProfileId == profile.Id && owner.Role == TenantRole.Owner
           select member;
}
