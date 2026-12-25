using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

// Immutable owner-provisioned mapping. Runtime never creates/updates evidence or its public handle.
public sealed class ReviewV2ReferenceRow
{
    public Guid ReferenceId { get; set; }
    public Guid ScopeId { get; set; }
    public Guid SellerId { get; set; }
    public Guid CaseId { get; set; }
    public long InputRevision { get; set; }
    public string CriterionCode { get; set; } = "";
    public Guid EvidenceId { get; set; }
    public Guid ObjectVersion { get; set; }
    public string EvidenceDigest { get; set; } = "";
}
public sealed class ReviewV2CompletionReceiptRow
{
    public Guid OperationId { get; set; }
    public Guid EventId { get; set; }
    public Guid ScopeId { get; set; }
    public Guid SellerId { get; set; }
    public Guid CaseId { get; set; }
    public Guid CompletionId { get; set; }
    public long InputRevision { get; set; }
    public int ContractVersion { get; set; } = 2;
    public int CommandFormat { get; set; } = 1;
    public int AuthorityFormat { get; set; } = 1;
    public int SourceFormat { get; set; }
    public Guid? SourceAdmissionId { get; set; }
    public string? SourceBindingCiphertext { get; set; }
    public string CommandDigest { get; set; } = "";
    public string AuthorityContextDigest { get; set; } = "";
    public string ProspectiveGrantDigest { get; set; } = "";
}
internal static class ReviewV2PersistenceModel
{
    internal static void Configure(ModelBuilder model, bool postgres)
    {
        var reference = model.Entity<ReviewV2ReferenceRow>(); reference.ToTable("ReviewV2References"); reference.HasKey(x => x.ReferenceId);
        reference.HasIndex(x => new { x.ScopeId, x.CaseId, x.InputRevision, x.CriterionCode }).IsUnique();
        reference.HasIndex(x => new { x.ScopeId, x.CaseId, x.InputRevision, x.EvidenceId }).IsUnique();
        reference.HasOne<ReviewScopeRow>().WithMany().HasForeignKey(x => x.ScopeId).OnDelete(DeleteBehavior.Restrict);
        reference.HasOne<SellerVerificationCase>().WithMany().HasForeignKey(x => new { x.SellerId, Id = x.CaseId }).HasPrincipalKey(x => new { x.SellerId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        reference.Property(x => x.CriterionCode).HasMaxLength(64); reference.Property(x => x.EvidenceDigest).HasMaxLength(64);
        reference.ToTable(t => t.HasCheckConstraint("CK_ReviewV2Reference_Values", "\"InputRevision\" >= 0 AND \"ReferenceId\" <> '00000000-0000-0000-0000-000000000000' AND \"EvidenceId\" <> '00000000-0000-0000-0000-000000000000' AND \"ObjectVersion\" <> '00000000-0000-0000-0000-000000000000'"));
        var receipt = model.Entity<ReviewV2CompletionReceiptRow>(); receipt.ToTable("ReviewV2CompletionReceipts"); receipt.HasKey(x => x.OperationId);
        receipt.Property(x=>x.SourceBindingCiphertext).HasMaxLength(16000);
        receipt.HasOne<SourceAdmissionRow>().WithMany().HasForeignKey(x=>x.SourceAdmissionId).OnDelete(DeleteBehavior.Restrict);
        receipt.ToTable(t=>t.HasCheckConstraint("CK_CompletionSourceBinding","(\"SourceFormat\"=0 AND \"SourceAdmissionId\" IS NULL AND \"SourceBindingCiphertext\" IS NULL) OR (\"SourceFormat\"=1 AND \"SourceAdmissionId\" IS NOT NULL AND \"SourceBindingCiphertext\" IS NOT NULL AND length(\"SourceBindingCiphertext\") BETWEEN 40 AND 16000)"));
        receipt.HasIndex(x => x.CompletionId).IsUnique();
        receipt.HasOne<ReviewOperationRow>().WithMany().HasForeignKey(x => new { x.OperationId, x.EventId }).HasPrincipalKey(x => new { x.OperationId, x.EventId }).OnDelete(DeleteBehavior.Restrict);
        receipt.HasOne<ReviewCompletionRow>().WithMany().HasForeignKey(x => x.CompletionId).OnDelete(DeleteBehavior.Restrict);
        receipt.HasOne<ReviewAuditRow>().WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Restrict);
        receipt.HasOne<ReviewScopeRow>().WithMany().HasForeignKey(x => x.ScopeId).OnDelete(DeleteBehavior.Restrict);
        receipt.HasOne<SellerVerificationCase>().WithMany().HasForeignKey(x => new { x.SellerId, Id = x.CaseId }).HasPrincipalKey(x => new { x.SellerId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        receipt.ToTable(t => t.HasCheckConstraint("CK_ReviewV2Receipt_Format", "\"ContractVersion\" = 2 AND \"CommandFormat\" = 1 AND \"AuthorityFormat\" = 1 AND \"InputRevision\" >= 0"));
        foreach (var name in new[] { "CommandDigest", "AuthorityContextDigest", "ProspectiveGrantDigest" })
        {
            receipt.Property<string>(name).HasMaxLength(64);
            if (postgres) receipt.ToTable(t => t.HasCheckConstraint("CK_ReviewV2Receipt_" + name, $"\"{name}\" ~ '^[a-f0-9]{{64}}$'"));
        }
        foreach (var type in new[] { typeof(ReviewV2ReferenceRow), typeof(ReviewV2CompletionReceiptRow) })
            foreach (var property in model.Entity(type).Metadata.GetProperties().Where(x => x.ClrType == typeof(Guid))) model.Entity(type).Property(property.Name).ValueGeneratedNever();
        if (postgres)
        {
            reference.Property(x => x.CriterionCode).UseCollation("C");
            reference.ToTable(t => t.HasCheckConstraint("CK_ReviewV2Reference_Syntax", "\"CriterionCode\" ~ '^[a-z][a-z0-9_]{0,63}$' AND \"EvidenceDigest\" ~ '^[a-f0-9]{64}$'"));
        }
    }
}
