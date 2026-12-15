using Merchora.Domain;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

// Provisioned by a separate, reviewed operator process; never by sign-in or this adapter.
public sealed class VerificationReviewerGrant
{
    public bool LockMarker { get; set; } // Only this non-authorizing column may be granted UPDATE for row locks.
    public string Issuer { get; set; } = "";
    public string Subject { get; set; } = "";
    public bool Active { get; set; }
    public long Revision { get; set; }
    public int Permissions { get; set; }
}

public sealed class VerificationReviewerConflict
{
    public bool LockMarker { get; set; }
    public string Issuer { get; set; } = "";
    public string Subject { get; set; } = "";
    public string ReviewedByIssuer { get; set; } = "";
    public string ReviewedBySubject { get; set; } = "";
    public bool Active { get; set; }
    public bool CoverageReviewed { get; set; }
    public long Revision { get; set; }
    public DateTimeOffset ReviewedAt { get; set; }
    public Guid[] PublicProfileIds { get; set; } = [];
    public Guid[] RelatedSellerIds { get; set; } = [];
}

public sealed class SellerVerificationCase
{
    public bool LockMarker { get; set; }
    public Guid Id { get; set; }
    public Guid SellerId { get; set; }
    public Guid SubmitterProfileId { get; set; }
    public bool Eligible { get; set; }
    public bool ReviewCompleted { get; set; }
    public long ReviewedRevision { get; set; }
}

public sealed class SellerVerificationEvent
{
    public Guid Id { get; set; }
    public Guid OperationId { get; set; }
    public string ActorIssuer { get; set; } = "";
    public string ActorSubject { get; set; } = "";
    public Guid SellerId { get; set; }
    public Guid CaseId { get; set; }
    public Guid TenantId { get; set; }
    public int Command { get; set; }
    public string ReasonCode { get; set; } = "";
    public SellerVerificationStatus PreviousStatus { get; set; }
    public SellerVerificationStatus NextStatus { get; set; }
    public long ExpectedRevision { get; set; }
    public long NextRevision { get; set; }
    public DateTimeOffset DecidedAt { get; set; }
    public DateTimeOffset AuthenticatedAt { get; set; }
    public string Assurance { get; set; } = "";
    public long GrantRevision { get; set; }
    public long ConflictDeclarationRevision { get; set; }
    public override string ToString() => nameof(SellerVerificationEvent);
}

internal static class VerificationPersistenceModel
{
    internal static void Configure(ModelBuilder model, bool postgres)
    {
        var grant = model.Entity<VerificationReviewerGrant>();
        grant.ToTable("VerificationReviewerGrants", t =>
        {
            t.HasCheckConstraint("CK_VerificationGrant_Revision", "\"Revision\" >= 0");
            t.HasCheckConstraint("CK_VerificationGrant_Permissions", "\"Permissions\" BETWEEN 0 AND 15");
        });
        grant.HasKey(x => new { x.Issuer, x.Subject });
        grant.Property(x => x.Issuer).HasMaxLength(500);
        grant.Property(x => x.Subject).HasMaxLength(200);
        var conflict = model.Entity<VerificationReviewerConflict>();
        conflict.ToTable("VerificationReviewerConflicts", t => t.HasCheckConstraint("CK_VerificationConflict_Revision", "\"Revision\" >= 0"));
        conflict.HasKey(x => new { x.Issuer, x.Subject });
        conflict.Property(x => x.Issuer).HasMaxLength(500);
        conflict.Property(x => x.Subject).HasMaxLength(200);
        conflict.Property(x => x.ReviewedByIssuer).HasMaxLength(500);
        conflict.Property(x => x.ReviewedBySubject).HasMaxLength(200);
        var review = model.Entity<SellerVerificationCase>();
        review.ToTable("SellerVerificationCases", t => t.HasCheckConstraint("CK_VerificationCase_ReviewedRevision", "\"ReviewedRevision\" >= 0"));
        review.HasKey(x => x.Id);
        review.HasAlternateKey(x => new { x.SellerId, x.Id });
        review.HasIndex(x => x.SellerId).IsUnique(); // One current case; lifecycle replacement is a later slice.
        review.HasOne<SellerProfile>().WithMany().HasForeignKey(x => x.SellerId).OnDelete(DeleteBehavior.Restrict);
        review.HasOne<UserProfile>().WithMany().HasForeignKey(x => x.SubmitterProfileId).OnDelete(DeleteBehavior.Restrict);
        var ledger = model.Entity<SellerVerificationEvent>();
        ledger.ToTable("SellerVerificationEvents", t =>
        {
            t.HasCheckConstraint("CK_VerificationEvent_Revision", "\"ExpectedRevision\" >= 0 AND \"ExpectedRevision\" < 9223372036854775807 AND \"NextRevision\" = \"ExpectedRevision\" + 1 AND \"GrantRevision\" >= 0 AND \"ConflictDeclarationRevision\" >= 0");
            t.HasCheckConstraint("CK_VerificationEvent_Transition", "(\"PreviousStatus\" = 0 AND \"Command\" = 0 AND \"NextStatus\" = 1) OR (\"PreviousStatus\" = 0 AND \"Command\" = 1 AND \"NextStatus\" = 2) OR (\"PreviousStatus\" = 1 AND \"Command\" = 2 AND \"NextStatus\" = 3) OR (\"PreviousStatus\" IN (2,3) AND \"Command\" = 3 AND \"NextStatus\" = 0)");
            if (postgres) t.HasCheckConstraint("CK_VerificationEvent_Reason", "\"ReasonCode\" ~ '^[a-z][a-z0-9_]{0,63}$'");
        });
        ledger.HasKey(x => x.Id);
        ledger.HasIndex(x => x.OperationId).IsUnique();
        ledger.HasIndex(x => new { x.SellerId, x.NextRevision }).IsUnique();
        ledger.HasOne<SellerVerificationCase>().WithMany().HasForeignKey(x => new { x.SellerId, x.CaseId })
            .HasPrincipalKey(x => new { x.SellerId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        ledger.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        ledger.Property(x => x.ActorIssuer).HasMaxLength(500);
        ledger.Property(x => x.ActorSubject).HasMaxLength(200);
        ledger.Property(x => x.ReasonCode).HasMaxLength(64);
        ledger.Property(x => x.Assurance).HasMaxLength(100);
        if (postgres)
        {
            grant.Property(x => x.Issuer).UseCollation("C"); grant.Property(x => x.Subject).UseCollation("C");
            conflict.Property(x => x.Issuer).UseCollation("C"); conflict.Property(x => x.Subject).UseCollation("C");
            ledger.Property(x => x.ActorIssuer).UseCollation("C"); ledger.Property(x => x.ActorSubject).UseCollation("C");
        }
    }
}
