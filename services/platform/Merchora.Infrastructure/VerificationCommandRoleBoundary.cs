using Npgsql;

namespace Merchora.Infrastructure;

// Read-only startup check; never grants, repairs or migrates anything.
public static class VerificationCommandRoleBoundary
{
    public static async Task ValidateAsync(string source, string schema, string kind, CancellationToken ct)
    {
        if (kind is not ("reader" or "receipt" or "writer")) throw new ArgumentException("Unknown role boundary.");
        await using var connection = new NpgsqlConnection(source); await connection.OpenAsync(ct);
        await using var query = new NpgsqlCommand("""
            SELECT NOT (r.rolsuper OR r.rolcreaterole OR r.rolcreatedb OR r.rolreplication OR r.rolbypassrls OR r.rolinherit)
                AND NOT EXISTS (SELECT 1 FROM pg_auth_members m WHERE m.member = r.oid)
                AND NOT EXISTS (SELECT 1 FROM pg_class c WHERE c.relowner = r.oid)
                AND NOT EXISTS (SELECT 1 FROM pg_namespace n WHERE n.nspowner = r.oid)
                AND NOT has_database_privilege(current_user, current_database(), 'CREATE')
                AND EXISTS (SELECT 1 FROM pg_namespace n WHERE n.nspname = @schema)
                AND (SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname=@schema AND c.relkind='r'
                    AND c.relname IN ('VerificationReviewerGrants','VerificationReviewerConflicts','SellerProfiles','SellerVerificationCases','Tenants','SellerVerificationEvents')) = 6
                AND NOT EXISTS (SELECT 1 FROM pg_namespace n WHERE n.nspname !~ '^pg_' AND n.nspname <> 'information_schema'
                    AND has_schema_privilege(current_user,n.oid,'CREATE'))
            FROM pg_roles r WHERE r.rolname = current_user
            """, connection);
        query.Parameters.AddWithValue("schema", schema);
        if (await query.ExecuteScalarAsync(ct) is not true) throw new InvalidOperationException("Unsafe command role.");
        await using var tables = new NpgsqlCommand("""
            SELECT NOT EXISTS (
                SELECT 1 FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
                WHERE c.relkind IN ('r','p','v','m','f') AND n.nspname !~ '^pg_' AND n.nspname <> 'information_schema' AND (
                    has_table_privilege(current_user,c.oid,'SELECT') <>
                        (n.nspname = @schema AND (c.relname = ANY(@common) OR (@ledger AND c.relname = 'SellerVerificationEvents')))
                    OR has_table_privilege(current_user,c.oid,'INSERT') <> (@writer AND n.nspname = @schema AND c.relname = 'SellerVerificationEvents')
                    OR has_table_privilege(current_user,c.oid,'UPDATE,DELETE,TRUNCATE,REFERENCES,TRIGGER')
                    OR EXISTS (SELECT 1 FROM pg_attribute a WHERE a.attrelid=c.oid AND a.attnum>0 AND NOT a.attisdropped AND (
                        has_column_privilege(current_user,c.oid,a.attnum,'UPDATE') <>
                            (@writer AND n.nspname=@schema AND (
                                (c.relname='SellerProfiles' AND a.attname IN ('VerificationStatus','VerificationRevision')) OR
                                (c.relname IN ('VerificationReviewerGrants','VerificationReviewerConflicts','SellerVerificationCases') AND a.attname='LockMarker')))
                        OR has_column_privilege(current_user,c.oid,a.attnum,'REFERENCES')
                        OR (has_column_privilege(current_user,c.oid,a.attnum,'SELECT') AND NOT has_table_privilege(current_user,c.oid,'SELECT'))
                        OR (has_column_privilege(current_user,c.oid,a.attnum,'INSERT') AND NOT has_table_privilege(current_user,c.oid,'INSERT'))
                    ))
                )
            )
            """, connection);
        tables.Parameters.AddWithValue("schema", schema); tables.Parameters.AddWithValue("writer", kind == "writer"); tables.Parameters.AddWithValue("ledger", kind != "reader");
        tables.Parameters.AddWithValue("common", new[] { "VerificationReviewerGrants", "VerificationReviewerConflicts", "SellerProfiles", "SellerVerificationCases", "Tenants", "ReviewV2ManagedCases" });
        if (await tables.ExecuteScalarAsync(ct) is not true) throw new InvalidOperationException("Unsafe command privileges.");
    }
}
