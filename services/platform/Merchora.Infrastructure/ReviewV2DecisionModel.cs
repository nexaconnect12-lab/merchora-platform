using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

// Owner-provisioned cutover marker. Runtime can neither create nor remove it.
public sealed class ReviewV2ManagedCase
{
    public Guid SellerId { get; set; }
    public Guid CaseId { get; set; }
    public Guid ScopeId { get; set; }
    public Guid CutoverId { get; set; }
    public long LegacyRevision { get; set; }
}
// Separate from security-purpose authority denial and all legacy numeric masks.
public sealed class ReviewV2DecisionGrant
{
    public Guid ScopeId { get; set; }
    public string Issuer { get; set; } = "";
    public string Subject { get; set; } = "";
    public Guid EnrollmentId { get; set; }
    public long Generation { get; set; }
    public long GrantRevision { get; set; }
    public int Permissions { get; set; }
    public bool LockMarker { get; set; }
}
public sealed class ReviewV2DecisionReceiptRow
{
    public Guid OperationId { get; set; }
    public Guid EventId { get; set; }
    public Guid ScopeId { get; set; }
    public Guid SellerId { get; set; }
    public Guid CaseId { get; set; }
    public Guid? CompletionId { get; set; }
    public long ExpectedRevision { get; set; }
    public long Revision { get; set; }
    public int Command { get; set; }
    public string ReasonCode { get; set; } = "";
    public int PreviousStatus { get; set; }
    public int NextStatus { get; set; }
    public string CommandDigest { get; set; } = "";
    public string AuthorityDigest { get; set; } = "";
    public int ContractVersion { get; set; } = 2;
    public int CommandFormat { get; set; } = 1;
    public int SourceFormat { get; set; }
    public Guid? ActorAdmissionId { get; set; }
    public Guid? CompleterAdmissionId { get; set; }
    public string? SourceBindingCiphertext { get; set; }
}
internal static class ReviewV2DecisionModel
{
    internal static void Configure(ModelBuilder model, bool postgres)
    {
        var managed = model.Entity<ReviewV2ManagedCase>(); managed.ToTable("ReviewV2ManagedCases"); managed.HasKey(x => x.SellerId);
        managed.HasIndex(x => x.CaseId).IsUnique();
        managed.HasOne<SellerVerificationCase>().WithMany().HasForeignKey(x => new { x.SellerId, Id = x.CaseId }).HasPrincipalKey(x => new { x.SellerId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        managed.HasOne<ReviewScopeRow>().WithMany().HasForeignKey(x => x.ScopeId).OnDelete(DeleteBehavior.Restrict);
        managed.ToTable(t => t.HasCheckConstraint("CK_ReviewV2Managed_Values", "\"LegacyRevision\" >= 0 AND \"CutoverId\" <> '00000000-0000-0000-0000-000000000000'"));
        var grant = model.Entity<ReviewV2DecisionGrant>(); grant.ToTable("ReviewV2DecisionGrants"); grant.HasKey(x => new { x.ScopeId, x.Issuer, x.Subject });
        grant.HasOne<ReviewAuthorityRow>().WithMany().HasForeignKey(x => new { x.ScopeId, x.Issuer, x.Subject }).OnDelete(DeleteBehavior.Restrict);
        grant.ToTable(t => t.HasCheckConstraint("CK_ReviewV2DecisionGrant_Values", "\"Permissions\" BETWEEN 0 AND 3 AND \"Generation\" > 0 AND \"GrantRevision\" >= 0"));
        var receipt = model.Entity<ReviewV2DecisionReceiptRow>(); receipt.ToTable("ReviewV2DecisionReceipts"); receipt.HasKey(x => x.OperationId);
        receipt.Property(x=>x.SourceBindingCiphertext).HasMaxLength(24000);
        receipt.HasOne<SourceAdmissionRow>().WithMany().HasForeignKey(x=>x.ActorAdmissionId).OnDelete(DeleteBehavior.Restrict);
        receipt.HasOne<SourceAdmissionRow>().WithMany().HasForeignKey(x=>x.CompleterAdmissionId).OnDelete(DeleteBehavior.Restrict);
        receipt.ToTable(t=>t.HasCheckConstraint("CK_DecisionSourceBinding","(\"SourceFormat\"=0 AND \"ActorAdmissionId\" IS NULL AND \"CompleterAdmissionId\" IS NULL AND \"SourceBindingCiphertext\" IS NULL) OR (\"SourceFormat\"=1 AND \"ActorAdmissionId\" IS NOT NULL AND \"SourceBindingCiphertext\" IS NOT NULL AND length(\"SourceBindingCiphertext\") BETWEEN 40 AND 24000 AND ((\"CompletionId\" IS NULL AND \"CompleterAdmissionId\" IS NULL) OR (\"CompletionId\" IS NOT NULL AND \"CompleterAdmissionId\" IS NOT NULL)))"));
        receipt.HasIndex(x => new { x.SellerId, x.Revision }).IsUnique();
        receipt.HasOne<ReviewOperationRow>().WithMany().HasForeignKey(x => new { x.OperationId, x.EventId }).HasPrincipalKey(x => new { x.OperationId, x.EventId }).OnDelete(DeleteBehavior.Restrict);
        receipt.HasOne<ReviewAuditRow>().WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Restrict);
        receipt.HasOne<ReviewScopeRow>().WithMany().HasForeignKey(x => x.ScopeId).OnDelete(DeleteBehavior.Restrict);
        receipt.HasOne<SellerVerificationCase>().WithMany().HasForeignKey(x => new { x.SellerId, Id = x.CaseId }).HasPrincipalKey(x => new { x.SellerId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        receipt.HasOne<ReviewCompletionRow>().WithMany().HasForeignKey(x => x.CompletionId).OnDelete(DeleteBehavior.Restrict);
        receipt.Property(x => x.ReasonCode).HasMaxLength(64);
        receipt.ToTable(t => t.HasCheckConstraint("CK_ReviewV2DecisionReceipt_Values", "\"ContractVersion\"=2 AND \"CommandFormat\"=1 AND \"ExpectedRevision\">=0 AND \"Revision\">0 AND \"Revision\"-1=\"ExpectedRevision\" AND \"Command\" BETWEEN 0 AND 3 AND \"PreviousStatus\" BETWEEN 0 AND 3 AND \"NextStatus\" BETWEEN 0 AND 3"));
        foreach (var type in new[] { typeof(ReviewV2ManagedCase), typeof(ReviewV2DecisionGrant), typeof(ReviewV2DecisionReceiptRow) })
            foreach (var property in model.Entity(type).Metadata.GetProperties())
            {
                if (property.ClrType == typeof(Guid)) model.Entity(type).Property(property.Name).ValueGeneratedNever();
                if (property.Name is "Issuer" or "Subject") { var p = model.Entity(type).Property(property.Name).HasMaxLength(property.Name == "Issuer" ? 500 : 200); if (postgres) p.UseCollation("C"); }
                if (property.Name.EndsWith("Digest", StringComparison.Ordinal)) { model.Entity(type).Property(property.Name).HasMaxLength(64);
                    if (postgres) receipt.ToTable(t => t.HasCheckConstraint("CK_ReviewV2Decision_" + property.Name, $"\"{property.Name}\" ~ '^[a-f0-9]{{64}}$'")); }
            }
    }
}
