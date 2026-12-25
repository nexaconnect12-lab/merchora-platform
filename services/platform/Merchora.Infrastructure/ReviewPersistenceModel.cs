using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

// Additive storage only. No runtime registration and no evidence bodies/credentials.
public sealed class ReviewPolicyRow
{
    public Guid Id { get; set; }
    public Guid ScopeId { get; set; }
    public long Version { get; set; }
    public string Digest { get; set; } = "";
    public string Payload { get; set; } = "";
}
public sealed class ReviewScopeRow
{
    public Guid ScopeId { get; set; }
    public Guid PolicyId { get; set; }
    public long Revision { get; set; }
    public int State { get; set; }
    public DateTimeOffset ValidFrom { get; set; }
    public DateTimeOffset ValidUntil { get; set; }
    public bool LockMarker { get; set; }
}
public sealed class ReviewEnrollmentRow
{
    public Guid Id { get; set; }
    public Guid ScopeId { get; set; }
    public string Issuer { get; set; } = "";
    public string Subject { get; set; } = "";
    public long Generation { get; set; }
    public long Revision { get; set; }
    public int State { get; set; }
    public string Payload { get; set; } = "";
    public string? TargetGrantDigest { get; set; }
    public bool LockMarker { get; set; }
}
public sealed class ReviewAuthorityRow
{
    public Guid ScopeId { get; set; }
    public string Issuer { get; set; } = "";
    public string Subject { get; set; } = "";
    public Guid EnrollmentId { get; set; }
    public long Generation { get; set; }
    public long LifecycleRevision { get; set; }
    public int State { get; set; }
    public bool Active { get; set; }
    public string GrantPayload { get; set; } = ""; // Owner-provisioned authority/coverage, never writable by a runtime role.
    public bool LockMarker { get; set; }
}
public sealed class ReviewInputRow
{
    public Guid CaseId { get; set; }
    public Guid SellerId { get; set; }
    public Guid ScopeId { get; set; }
    public long Revision { get; set; }
    public string Payload { get; set; } = "";
    public bool LockMarker { get; set; }
}
public sealed class ReviewOperationRow
{
    public Guid OperationId { get; set; }
    public int Kind { get; set; } // 0 reserved legacy decision, 1 completion, 2 trusted input projection, 3 lifecycle, 4 v2 decision.
    public Guid? ScopeId { get; set; }
    public Guid TargetId { get; set; }
    public string Issuer { get; set; } = "";
    public string Subject { get; set; } = "";
    public string BindingDigest { get; set; } = "";
    public Guid EventId { get; set; }
    public long Revision { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
}
public sealed class ReviewCompletionRow
{
    public Guid Id { get; set; }
    public Guid OperationId { get; set; }
    public Guid ScopeId { get; set; }
    public Guid CaseId { get; set; }
    public Guid SellerId { get; set; }
    public string Issuer { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Payload { get; set; } = "";
}
public sealed class ReviewAuditRow
{
    public Guid EventId { get; set; }
    public Guid OperationId { get; set; }
    public string Payload { get; set; } = ""; // Immutable state/binding/provenance; no raw authentication token.
}

internal static class ReviewPersistenceModel
{
    internal static void Configure(ModelBuilder model, bool postgres)
    {
        // The migration's non-authorizing seller lock column is SQL-only: legacy EF queries must
        // remain compatible with an unmigrated shared database. Only this adapter uses its privilege.
        var policy = model.Entity<ReviewPolicyRow>(); policy.ToTable("ReviewPolicies"); policy.HasKey(x => x.Id);
        policy.HasAlternateKey(x => new { x.Id, x.ScopeId }); policy.HasIndex(x => new { x.ScopeId, x.Version }).IsUnique();
        var scope = model.Entity<ReviewScopeRow>(); scope.ToTable("ReviewScopes"); scope.HasKey(x => x.ScopeId);
        scope.HasOne<ReviewPolicyRow>().WithMany().HasForeignKey(x => new { x.PolicyId, x.ScopeId }).HasPrincipalKey(x => new { x.Id, x.ScopeId }).OnDelete(DeleteBehavior.Restrict);
        var enrollment = model.Entity<ReviewEnrollmentRow>(); enrollment.ToTable("ReviewEnrollments"); enrollment.HasKey(x => x.Id);
        enrollment.HasIndex(x => new { x.ScopeId, x.Issuer, x.Subject, x.Generation }).IsUnique();
        enrollment.HasOne<ReviewScopeRow>().WithMany().HasForeignKey(x => x.ScopeId).OnDelete(DeleteBehavior.Restrict);
        var authority = model.Entity<ReviewAuthorityRow>(); authority.ToTable("ReviewAuthorities"); authority.HasKey(x => new { x.ScopeId, x.Issuer, x.Subject });
        authority.HasOne<ReviewEnrollmentRow>().WithMany().HasForeignKey(x => x.EnrollmentId).OnDelete(DeleteBehavior.Restrict);
        var input = model.Entity<ReviewInputRow>(); input.ToTable("ReviewInputs"); input.HasKey(x => x.CaseId);
        input.HasOne<SellerVerificationCase>().WithMany().HasForeignKey(x => new { x.SellerId, Id = x.CaseId }).HasPrincipalKey(x => new { x.SellerId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        input.HasOne<ReviewScopeRow>().WithMany().HasForeignKey(x => x.ScopeId).OnDelete(DeleteBehavior.Restrict);
        var operation = model.Entity<ReviewOperationRow>(); operation.ToTable("ReviewOperations"); operation.HasKey(x => x.OperationId);
        operation.HasAlternateKey(x => new { x.OperationId, x.EventId });
        operation.HasIndex(x => x.EventId).IsUnique();
        var completion = model.Entity<ReviewCompletionRow>(); completion.ToTable("ReviewCompletions"); completion.HasKey(x => x.Id);
        completion.HasOne<ReviewOperationRow>().WithMany().HasForeignKey(x => x.OperationId).OnDelete(DeleteBehavior.Restrict);
        completion.HasIndex(x => x.OperationId).IsUnique();
        completion.HasOne<SellerVerificationCase>().WithMany().HasForeignKey(x => new { x.SellerId, Id = x.CaseId }).HasPrincipalKey(x => new { x.SellerId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        completion.HasOne<ReviewScopeRow>().WithMany().HasForeignKey(x => x.ScopeId).OnDelete(DeleteBehavior.Restrict);
        var audit = model.Entity<ReviewAuditRow>(); audit.ToTable("ReviewAudit"); audit.HasKey(x => x.EventId);
        audit.HasOne<ReviewOperationRow>().WithMany().HasForeignKey(x => new { x.OperationId, x.EventId })
            .HasPrincipalKey(x => new { x.OperationId, x.EventId }).OnDelete(DeleteBehavior.Restrict);
        audit.HasIndex(x => x.OperationId).IsUnique();
        foreach (var type in new[] { typeof(ReviewPolicyRow), typeof(ReviewScopeRow), typeof(ReviewEnrollmentRow), typeof(ReviewAuthorityRow),
            typeof(ReviewInputRow), typeof(ReviewOperationRow), typeof(ReviewCompletionRow), typeof(ReviewAuditRow) })
        {
            var entity = model.Entity(type);
            foreach (var property in entity.Metadata.GetProperties())
            {
                if (property.ClrType == typeof(Guid)) entity.Property(property.Name).ValueGeneratedNever();
                if (property.Name is "Issuer" or "Subject")
                {
                    var text = entity.Property(property.Name).HasMaxLength(property.Name == "Issuer" ? 500 : 200);
                    if (postgres) text.UseCollation("C");
                }
                if (property.Name.Contains("Digest", StringComparison.Ordinal)) entity.Property(property.Name).HasMaxLength(64);
                if (property.Name is "Payload" or "GrantPayload")
                {
                    entity.Property(property.Name).HasColumnType(postgres ? "jsonb" : "TEXT");
                    if (postgres) entity.ToTable(t => t.HasCheckConstraint("CK_" + type.Name + "_" + property.Name,
                        $"jsonb_typeof(\"{property.Name}\") = 'object' AND octet_length(\"{property.Name}\"::text) <= 32768"));
                }
            }
        }
        policy.ToTable(t => t.HasCheckConstraint("CK_ReviewPolicy_Version", "\"Version\" > 0"));
        scope.ToTable(t => t.HasCheckConstraint("CK_ReviewScope_State", "\"Revision\" >= 0 AND \"State\" BETWEEN 0 AND 3 AND \"ValidFrom\" < \"ValidUntil\""));
        enrollment.ToTable(t => t.HasCheckConstraint("CK_ReviewEnrollment_State", "\"Revision\" >= 0 AND \"Generation\" > 0 AND \"State\" BETWEEN 0 AND 6"));
        authority.ToTable(t => t.HasCheckConstraint("CK_ReviewAuthority_State", "\"LifecycleRevision\" >= 0 AND \"Generation\" > 0 AND \"State\" BETWEEN 0 AND 6 AND (NOT \"Active\" OR \"State\" = 4)"));
        input.ToTable(t => t.HasCheckConstraint("CK_ReviewInput_Revision", "\"Revision\" >= 0"));
        operation.ToTable(t => t.HasCheckConstraint("CK_ReviewOperation_Kind", "\"Kind\" BETWEEN 0 AND 4 AND \"Revision\" >= 0 AND ((\"Kind\" = 0 AND \"ScopeId\" IS NULL) OR (\"Kind\" > 0 AND \"ScopeId\" IS NOT NULL))"));
        if (postgres)
        {
            policy.ToTable(t => t.HasCheckConstraint("CK_ReviewPolicy_Digest", "\"Digest\" ~ '^[a-f0-9]{64}$'"));
            operation.ToTable(t => t.HasCheckConstraint("CK_ReviewOperation_Digest", "\"BindingDigest\" ~ '^[a-f0-9]{64}$'"));
        }
    }
}
