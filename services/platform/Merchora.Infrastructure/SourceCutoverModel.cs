using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed class SourceManagedScopeRow {public Guid ScopeId{get;set;}public Guid RunId{get;set;}public long Epoch{get;set;}=1;public bool Enabled{get;set;}public string Digest{get;set;}="";public DateTimeOffset RecordedAt{get;set;}}
public sealed class SourceParticipantBindingRow {public Guid ScopeId{get;set;}public string ActorHash{get;set;}="";public Guid EnrollmentId{get;set;}public long Generation{get;set;}public Guid AdmissionId{get;set;}public string Ciphertext{get;set;}="";}
public sealed class SourceCutoverRoleRow {public Guid ScopeId{get;set;}public string RoleName{get;set;}="";public bool Drained{get;set;}public string Digest{get;set;}="";}
public sealed class SourceCutoverEvidenceRow {public Guid ScopeId{get;set;}public int Path{get;set;}public int Actions{get;set;}public int Disposition{get;set;}public string Digest{get;set;}="";}
internal static class SourceCutoverModel
{
    internal static void Configure(ModelBuilder m){
        var scope=m.Entity<SourceManagedScopeRow>();scope.ToTable("SourceManagedScopes");scope.HasKey(x=>x.ScopeId);scope.HasIndex(x=>x.RunId).IsUnique();scope.Property(x=>x.Digest).HasMaxLength(64);scope.ToTable(t=>t.HasCheckConstraint("CK_SourceManagedOff","NOT \"Enabled\" AND \"Epoch\"=1"));
        var binding=m.Entity<SourceParticipantBindingRow>();binding.ToTable("SourceParticipantBindings");binding.HasKey(x=>new{x.ScopeId,x.ActorHash});binding.Property(x=>x.ActorHash).HasMaxLength(64);binding.Property(x=>x.Ciphertext).HasMaxLength(40000);binding.HasOne<SourceAdmissionRow>().WithMany().HasForeignKey(x=>x.AdmissionId).OnDelete(DeleteBehavior.Restrict);binding.ToTable(t=>t.HasCheckConstraint("CK_SourceParticipantBinding","\"Generation\">0 AND length(\"ActorHash\")=64 AND length(\"Ciphertext\") BETWEEN 40 AND 40000"));
        var role=m.Entity<SourceCutoverRoleRow>();role.ToTable("SourceCutoverRoles");role.HasKey(x=>new{x.ScopeId,x.RoleName});role.Property(x=>x.RoleName).HasMaxLength(63);role.Property(x=>x.Digest).HasMaxLength(64);role.HasOne<SourceManagedScopeRow>().WithMany().HasForeignKey(x=>x.ScopeId).OnDelete(DeleteBehavior.Restrict);
        var evidence=m.Entity<SourceCutoverEvidenceRow>();evidence.ToTable("SourceCutoverEvidence");evidence.HasKey(x=>new{x.ScopeId,x.Path});evidence.Property(x=>x.Digest).HasMaxLength(64);evidence.HasOne<SourceManagedScopeRow>().WithMany().HasForeignKey(x=>x.ScopeId).OnDelete(DeleteBehavior.Restrict);evidence.ToTable(t=>t.HasCheckConstraint("CK_SourceCutoverEvidence","\"Path\" BETWEEN 1 AND 15 AND \"Actions\">0 AND \"Disposition\" IN (1,2) AND length(\"Digest\")=64"));
    }
}
