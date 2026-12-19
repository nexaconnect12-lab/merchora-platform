using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed class ReviewV2SecurityWebRow
{
    public string Hash {get;set;}="";
    public int Kind {get;set;} // 0 one-use login transaction, 1 immutable semantic intent
    public string? SessionHash {get;set;}
    public Guid? OperationId {get;set;}
    public Guid? EnrollmentId {get;set;}
    public string? BindingDigest {get;set;}
    public long Version {get;set;}
    public DateTimeOffset ValidUntil {get;set;}
    public string Ciphertext {get;set;}="";
}
internal static class ReviewV2SecurityWebModel
{
    public static void Configure(ModelBuilder model,bool postgres){
        var e=model.Entity<ReviewV2SecurityWebRow>();e.ToTable("ReviewV2SecurityWebRecords");e.HasKey(x=>x.Hash);e.Property(x=>x.Hash).HasMaxLength(64);
        e.Property(x=>x.SessionHash).HasMaxLength(64);e.Property(x=>x.BindingDigest).HasMaxLength(64);e.Property(x=>x.Ciphertext).HasMaxLength(40000);
        e.HasOne<ReviewV2SessionRow>().WithMany().HasForeignKey(x=>x.SessionHash).OnDelete(DeleteBehavior.Restrict);e.HasIndex(x=>new{x.SessionHash,x.Kind});
        e.ToTable(t=>t.HasCheckConstraint("CK_SecurityWeb_Record","\"Kind\" IN (0,1) AND \"Version\">=0 AND length(\"Ciphertext\") BETWEEN 40 AND 40000 AND ((\"Kind\"=0 AND \"SessionHash\" IS NULL AND \"OperationId\" IS NULL AND \"EnrollmentId\" IS NULL AND \"BindingDigest\" IS NULL) OR (\"Kind\"=1 AND \"SessionHash\" IS NOT NULL AND \"OperationId\" IS NOT NULL AND \"EnrollmentId\" IS NOT NULL AND \"BindingDigest\" IS NOT NULL))"));
        if(postgres)e.ToTable(t=>t.HasCheckConstraint("CK_SecurityWeb_Hashes","\"Hash\" ~ '^[a-f0-9]{64}$' AND (\"SessionHash\" IS NULL OR \"SessionHash\" ~ '^[a-f0-9]{64}$') AND (\"BindingDigest\" IS NULL OR \"BindingDigest\" ~ '^[a-f0-9]{64}$')"));
    }
}
