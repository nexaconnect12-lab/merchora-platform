using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed class ReviewV2SessionRow
{
    public string SessionHash { get; set; } = "";
    public Guid EnrollmentId { get; set; }
    public long Generation { get; set; }
    public long Epoch { get; set; }
    public bool Revoked { get; set; }
    public DateTimeOffset ValidUntil { get; set; }
    public string PinPayload { get; set; } = "";
    public bool LockMarker { get; set; }
}
public sealed class ReviewV2SessionSecretRow
{
    public string SessionHash { get; set; } = "";
    public string Ciphertext { get; set; } = "";
}
public sealed class ReviewV2LifecycleSourceRow
{
    public Guid EnrollmentId { get; set; }
    public long Generation { get; set; }
    public long Version { get; set; }
    public long WithdrawalEpoch { get; set; }
    public bool Withdrawn { get; set; }
    public string PinPayload { get; set; } = "";
    public bool LockMarker { get; set; }
}
public sealed class ReviewV2ContainmentRow
{
    public Guid Id { get; set; }
    public Guid EnrollmentId { get; set; }
    public long Generation { get; set; }
    public long Version { get; set; }
    public bool RecoveryBlocked { get; set; }
    public string PlanDigest { get; set; } = "";
    public string PlanPayload { get; set; } = "";
    public bool LockMarker { get; set; }
}
public sealed class ReviewV2SubjectFenceRow
{
    public string Issuer { get; set; } = "";
    public string Subject { get; set; } = "";
    public long Epoch { get; set; }
    public bool RecoveryBlocked { get; set; }
    public bool LockMarker { get; set; }
}
public sealed class ReviewV2LifecycleStateRow
{
    public Guid EnrollmentId { get; set; }
    public long Generation { get; set; }
    public string? ReviewPinPayload { get; set; }
}
public sealed class ReviewV2OperationConsentRow
{
    public string ChallengeHash { get; set; } = "";
    public string ConsentDigest { get; set; } = "";
    public DateTimeOffset RecordedAt { get; set; }
    public string Ciphertext { get; set; } = "";
}

public sealed class ReviewV2ChallengeClaimRow
{
    public string ChallengeHash { get; set; } = "";
    public string ConsentDigest { get; set; } = "";
    public DateTimeOffset RecordedAt { get; set; }
    public string Ciphertext { get; set; } = "";
}

public sealed class ReviewV2ChallengeRow
{
    public string ChallengeHash { get; set; } = "";
    public Guid EnrollmentId { get; set; }
    public long Generation { get; set; }
    public string OperatorSessionHash { get; set; } = "";
    public string BindingDigest { get; set; } = "";
    public int Attempts { get; set; }
    public bool Withdrawn { get; set; }
    public DateTimeOffset ValidUntil { get; set; }
    public string Ciphertext { get; set; } = "";
}
public sealed class ReviewV2ProofRootRow
{
    public Guid Id { get; set; }
    public string ChallengeHash { get; set; } = "";
    public Guid EnrollmentId { get; set; }
    public long Generation { get; set; }
    public string CandidateSessionHash { get; set; } = "";
    public string SourceDigest { get; set; } = "";
    public DateTimeOffset ValidUntil { get; set; }
    public bool Withdrawn { get; set; }
    public string Ciphertext { get; set; } = "";
}
public sealed class ReviewV2ProofStepRow
{
    public string ReferenceDigest { get; set; } = "";
    public Guid EnrollmentId { get; set; }
    public long Generation { get; set; }
    public int Kind { get; set; } // 0 identity, 1 candidate MFA
    public Guid? RootId { get; set; }
    public string OperatorSessionHash { get; set; } = "";
    public string SourceDigest { get; set; } = "";
    public DateTimeOffset ValidUntil { get; set; }
    public bool Withdrawn { get; set; }
    public string Ciphertext { get; set; } = "";
}
public sealed class ReviewV2LifecycleReceiptRow
{
    public Guid OperationId { get; set; }
    public Guid EventId { get; set; }
    public Guid ScopeId { get; set; }
    public Guid EnrollmentId { get; set; }
    public long Generation { get; set; }
    public long Revision { get; set; }
    public int Action { get; set; }
    public string CommandDigest { get; set; } = "";
    public string AuthorityDigest { get; set; } = "";
    public string ProspectiveDigest { get; set; } = "";
    public string SessionDigest { get; set; } = "";
    public string? ReviewPinPayload { get; set; }
    public int Format { get; set; } = 2;
}
public sealed class ReviewV2ConsumptionRow
{
    public string ReferenceDigest { get; set; } = "";
    public Guid OperationId { get; set; }
    public string Payload { get; set; } = "";
}
public sealed class ReviewV2DenialEffectRow
{
    public Guid Id { get; set; }
    public Guid OperationId { get; set; }
    public Guid EnrollmentId { get; set; }
    public long Generation { get; set; }
    public long DenialRevision { get; set; }
    public int Effect { get; set; }
    public string DestinationCode { get; set; } = "";
    public string IdempotencyDigest { get; set; } = "";
    public long Version { get; set; }
    public string TargetPayload { get; set; } = "";
    public string StatePayload { get; set; } = "";
}

internal static class ReviewV2LifecycleModel
{
    internal static readonly Type[] Types = [typeof(ReviewV2SessionRow), typeof(ReviewV2SessionSecretRow), typeof(ReviewV2LifecycleSourceRow),
        typeof(ReviewV2ContainmentRow), typeof(ReviewV2SubjectFenceRow), typeof(ReviewV2LifecycleStateRow), typeof(ReviewV2ChallengeRow),
        typeof(ReviewV2OperationConsentRow), typeof(ReviewV2ChallengeClaimRow),
        typeof(ReviewV2ProofRootRow), typeof(ReviewV2ProofStepRow), typeof(ReviewV2LifecycleReceiptRow), typeof(ReviewV2ConsumptionRow), typeof(ReviewV2DenialEffectRow)];
    internal static string Table(Type type) => type.Name[..^3] + "s";
    internal static void Configure(ModelBuilder model, bool postgres)
    {
        model.Entity<ReviewEnrollmentRow>().HasAlternateKey(x => new { x.Id, x.Generation });
        foreach (var type in Types)
        {
            var entity = model.Entity(type); entity.ToTable(Table(type));
            foreach (var p in entity.Metadata.GetProperties())
            {
                if (p.ClrType == typeof(Guid)) entity.Property(p.Name).ValueGeneratedNever();
                if (p.Name.EndsWith("Hash", StringComparison.Ordinal) || p.Name.EndsWith("Digest", StringComparison.Ordinal))
                {
                    entity.Property(p.Name).HasMaxLength(64);
                    if (postgres) entity.ToTable(t => t.HasCheckConstraint("CK_" + Table(type) + "_" + p.Name, $"\"{p.Name}\" ~ '^[a-f0-9]{{64}}$'"));
                }
                if (p.Name.EndsWith("Payload", StringComparison.Ordinal)) entity.Property(p.Name).HasColumnType(postgres ? "jsonb" : "TEXT");
                if (p.Name == "Ciphertext") { entity.Property(p.Name).HasMaxLength(40000); entity.ToTable(t => t.HasCheckConstraint("CK_" + Table(type) + "_Cipher", "length(\"Ciphertext\") BETWEEN 40 AND 40000")); }
            }
            if (entity.Metadata.FindProperty("EnrollmentId") is not null)
                entity.HasOne(typeof(ReviewEnrollmentRow)).WithMany().HasForeignKey("EnrollmentId", "Generation").HasPrincipalKey("Id", "Generation").OnDelete(DeleteBehavior.Restrict);
            if (entity.Metadata.FindProperty("Generation") is not null) entity.ToTable(t => t.HasCheckConstraint("CK_" + Table(type) + "_Generation", "\"Generation\">0"));
        }
        model.Entity<ReviewV2SessionRow>().HasKey(x => x.SessionHash);
        model.Entity<ReviewV2SessionRow>().ToTable(t => t.HasCheckConstraint("CK_V2Session_Epoch", "\"Epoch\">0"));
        model.Entity<ReviewV2SessionSecretRow>().HasKey(x => x.SessionHash);
        model.Entity<ReviewV2SessionSecretRow>().HasOne<ReviewV2SessionRow>().WithOne().HasForeignKey<ReviewV2SessionSecretRow>(x => x.SessionHash).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ReviewV2LifecycleSourceRow>().HasKey(x => x.EnrollmentId);
        model.Entity<ReviewV2LifecycleSourceRow>().ToTable(t => t.HasCheckConstraint("CK_V2Source_Version", "\"Version\">0 AND \"WithdrawalEpoch\">=0"));
        model.Entity<ReviewV2ContainmentRow>().HasKey(x => x.Id); model.Entity<ReviewV2ContainmentRow>().HasIndex(x => x.EnrollmentId).IsUnique();
        model.Entity<ReviewV2ContainmentRow>().ToTable(t => t.HasCheckConstraint("CK_V2Containment_Version", "\"Version\">0"));
        var fence = model.Entity<ReviewV2SubjectFenceRow>(); fence.HasKey(x => new { x.Issuer, x.Subject });
        fence.Property(x => x.Issuer).HasMaxLength(500); fence.Property(x => x.Subject).HasMaxLength(200);
        if (postgres) { fence.Property(x => x.Issuer).UseCollation("C"); fence.Property(x => x.Subject).UseCollation("C"); }
        fence.ToTable(t => t.HasCheckConstraint("CK_V2Fence_Epoch", "\"Epoch\">=0"));
        model.Entity<ReviewV2LifecycleStateRow>().HasKey(x => x.EnrollmentId);
        var consent = model.Entity<ReviewV2OperationConsentRow>();
        consent.HasKey(x => x.ChallengeHash);
        consent.HasOne<ReviewV2ChallengeRow>().WithOne().HasForeignKey<ReviewV2OperationConsentRow>(x => x.ChallengeHash).OnDelete(DeleteBehavior.Restrict);
        var claim = model.Entity<ReviewV2ChallengeClaimRow>();
        claim.HasKey(x => x.ChallengeHash);
        claim.HasOne<ReviewV2OperationConsentRow>().WithOne()
            .HasForeignKey<ReviewV2ChallengeClaimRow>(x => new { x.ChallengeHash, x.ConsentDigest })
            .HasPrincipalKey<ReviewV2OperationConsentRow>(x => new { x.ChallengeHash, x.ConsentDigest }).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ReviewV2ChallengeRow>().HasKey(x => x.ChallengeHash);
        model.Entity<ReviewV2ChallengeRow>().HasOne<ReviewV2SessionRow>().WithMany().HasForeignKey(x => x.OperatorSessionHash).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ReviewV2ChallengeRow>().ToTable(t => t.HasCheckConstraint("CK_V2Challenge_Attempts", "\"Attempts\" BETWEEN 0 AND 3"));
        model.Entity<ReviewV2ProofRootRow>().HasKey(x => x.Id); model.Entity<ReviewV2ProofRootRow>().HasIndex(x => x.ChallengeHash).IsUnique();
        model.Entity<ReviewV2ProofRootRow>().HasOne<ReviewV2ChallengeRow>().WithMany().HasForeignKey(x => x.ChallengeHash).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ReviewV2ProofRootRow>().HasOne<ReviewV2SessionRow>().WithMany().HasForeignKey(x => x.CandidateSessionHash).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ReviewV2ProofStepRow>().HasKey(x => x.ReferenceDigest);
        model.Entity<ReviewV2ProofStepRow>().HasOne<ReviewV2ProofRootRow>().WithMany().HasForeignKey(x => x.RootId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ReviewV2ProofStepRow>().HasOne<ReviewV2SessionRow>().WithMany().HasForeignKey(x => x.OperatorSessionHash).OnDelete(DeleteBehavior.Restrict);
        model.Entity<ReviewV2ProofStepRow>().ToTable(t => t.HasCheckConstraint("CK_V2Step_Kind", "(\"Kind\"=0 AND \"RootId\" IS NULL) OR (\"Kind\"=1 AND \"RootId\" IS NOT NULL)"));
        var receipt = model.Entity<ReviewV2LifecycleReceiptRow>(); receipt.HasKey(x => x.OperationId);
        receipt.HasIndex(x => new { x.EnrollmentId, x.Generation, x.Revision }).IsUnique();
        receipt.HasOne<ReviewOperationRow>().WithMany().HasForeignKey(x => new { x.OperationId, x.EventId }).HasPrincipalKey(x => new { x.OperationId, x.EventId }).OnDelete(DeleteBehavior.Restrict);
        receipt.HasOne<ReviewAuditRow>().WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Restrict);
        receipt.HasOne<ReviewScopeRow>().WithMany().HasForeignKey(x => x.ScopeId).OnDelete(DeleteBehavior.Restrict);
        receipt.ToTable(t => t.HasCheckConstraint("CK_V2Lifecycle_Format", "\"Format\"=2 AND \"Revision\">0 AND \"Action\" BETWEEN 0 AND 5"));
        var consumption = model.Entity<ReviewV2ConsumptionRow>(); consumption.HasKey(x => x.ReferenceDigest);
        consumption.HasOne<ReviewV2ProofStepRow>().WithMany().HasForeignKey(x => x.ReferenceDigest).OnDelete(DeleteBehavior.Restrict);
        consumption.HasOne<ReviewV2LifecycleReceiptRow>().WithMany().HasForeignKey(x => x.OperationId).OnDelete(DeleteBehavior.Restrict);
        var effect = model.Entity<ReviewV2DenialEffectRow>(); effect.HasKey(x => x.Id);
        effect.HasIndex(x => x.IdempotencyDigest).IsUnique(); effect.HasIndex(x => new { x.OperationId, x.Effect, x.DestinationCode }).IsUnique();
        effect.HasOne<ReviewV2LifecycleReceiptRow>().WithMany().HasForeignKey(x => x.OperationId).OnDelete(DeleteBehavior.Restrict);
        effect.Property(x => x.DestinationCode).HasMaxLength(64);
        effect.ToTable(t => t.HasCheckConstraint("CK_V2Effect_Values", "\"Version\">=0 AND \"DenialRevision\">0 AND \"Effect\" BETWEEN 0 AND 2"));
    }
}
