using Npgsql;

namespace Merchora.Infrastructure;

public enum SourceStorageRole { Reader, Admission, Withdrawal, Materializer, AuditReader }
// Explicit owner provisioning in disposable resources only; never invoked by the adapter.
public static class SourcePersistencePrivileges
{
    private static string[] Select(SourceStorageRole r)=>r switch{
        SourceStorageRole.Reader=>["SourceGuards","SourceAdmissions","SourceAssertions","SourceEventHeads"],
        SourceStorageRole.Admission=>["SourceTrustRecords","SourceAcquisitions","SourceGuards","SourceOperations","SourceAdmissions","SourceAssertions","SourceEventHeads","SourceReceipts"],
        SourceStorageRole.Withdrawal=>["SourceTrustRecords","SourceGuards","SourceOperations","SourceAdmissions","SourceDependencies","SourceAssertions","SourceEventHeads","SourceReceipts","SourceManifests","SourceManifestMembers"],
        SourceStorageRole.Materializer=>["SourceOperations","SourceAdmissions","SourceManifests","SourceManifestMembers","SourceMaterializations"],
        SourceStorageRole.AuditReader=>["SourceOperations","SourceAudit","SourceReceipts"],_=>throw new ArgumentException()};
    private static string[] Insert(SourceStorageRole r)=>r switch{
        SourceStorageRole.Admission=>["SourceOperations","SourceAdmissions","SourceGuards","SourceDependencies","SourceAssertions","SourceEventHeads","SourceAudit","SourceReceipts"],
        SourceStorageRole.Withdrawal=>["SourceOperations","SourceAudit","SourceReceipts","SourceManifests","SourceManifestMembers"],
        SourceStorageRole.Materializer=>["SourceMaterializations"],SourceStorageRole.Reader or SourceStorageRole.AuditReader=>[],_=>throw new ArgumentException()};
    private static Dictionary<string,string[]> Update(SourceStorageRole r)=>r switch{
        SourceStorageRole.Admission=>new(){["SourceGuards"]=["LockMarker"],["SourceAcquisitions"]=["ConsumedBy"],["SourceEventHeads"]=["Version","Ciphertext"]},
        SourceStorageRole.Withdrawal=>new(){["SourceGuards"]=["LockMarker","Revision","Epoch","Withdrawn","Ciphertext","WithdrawalOperation"]},
        SourceStorageRole.Materializer=>new(){["SourceAdmissions"]=["Invalidated"],["SourceManifests"]=["Cursor","Version","LocalMaterialized"]},
        SourceStorageRole.Reader or SourceStorageRole.AuditReader=>[],_=>throw new ArgumentException()};
    public static Task GrantAsync(NpgsqlConnection owner,string schema,string role,SourceStorageRole profile,CancellationToken ct=default)=>ReviewPersistencePrivileges.GrantProfileAsync(owner,schema,role,Select(profile),Insert(profile),Update(profile),ct);
    public static Task ValidateAsync(NpgsqlConnection connection,string schema,SourceStorageRole profile,CancellationToken ct=default)=>ReviewPersistencePrivileges.ValidateProfileAsync(connection,schema,Select(profile),Insert(profile),Update(profile),ct);
}
