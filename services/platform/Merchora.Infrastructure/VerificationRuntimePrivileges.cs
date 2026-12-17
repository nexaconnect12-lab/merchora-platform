using System.Text.RegularExpressions;
using Npgsql;

namespace Merchora.Infrastructure;

// Explicit operator tool, never called by the API, migration or decision adapter.
// Provision a fresh, dedicated role first. Existing/shared roles are not repaired or broadened.
public static partial class VerificationRuntimePrivileges
{
    [GeneratedRegex("^[a-z][a-z0-9_]{0,62}$", RegexOptions.CultureInvariant)]
    private static partial Regex Identifier();

    public static Task GrantAsync(NpgsqlConnection migrationOwner, string schema, string runtimeRole, CancellationToken ct = default)
        => GrantCoreAsync(migrationOwner, schema, runtimeRole, false, ct);

    public static Task GrantReadOnlyAsync(NpgsqlConnection migrationOwner, string schema, string runtimeRole, CancellationToken ct = default)
        => GrantCoreAsync(migrationOwner, schema, runtimeRole, true, ct);

    public static Task GrantReceiptReadOnlyAsync(NpgsqlConnection migrationOwner, string schema, string runtimeRole, CancellationToken ct = default)
        => GrantCoreAsync(migrationOwner, schema, runtimeRole, true, ct, true);

    private static async Task GrantCoreAsync(NpgsqlConnection migrationOwner, string schema, string runtimeRole, bool readOnly, CancellationToken ct, bool receipt = false)
    {
        if (!Identifier().IsMatch(schema) || !Identifier().IsMatch(runtimeRole)) throw new ArgumentException("Explicit bounded identifiers required.");
        await using var check = new NpgsqlCommand("""
            SELECT NOT (r.rolsuper OR r.rolcreaterole OR r.rolcreatedb OR r.rolreplication OR r.rolbypassrls OR r.rolinherit)
                AND NOT pg_has_role(r.oid, n.nspowner, 'MEMBER')
                AND NOT has_schema_privilege(r.oid, n.oid, 'CREATE')
                AND NOT EXISTS (SELECT 1 FROM pg_auth_members m WHERE m.member = r.oid)
                AND NOT EXISTS (SELECT 1 FROM pg_class c WHERE c.relowner = r.oid)
                AND NOT EXISTS (SELECT 1 FROM pg_namespace s WHERE s.nspowner = r.oid)
                AND NOT EXISTS (SELECT 1 FROM information_schema.table_privileges p WHERE p.grantee = r.rolname)
                AND NOT EXISTS (SELECT 1 FROM information_schema.column_privileges p WHERE p.grantee = r.rolname)
            FROM pg_roles r CROSS JOIN pg_namespace n WHERE r.rolname = @role AND n.nspname = @schema
            """, migrationOwner);
        check.Parameters.AddWithValue("role", runtimeRole); check.Parameters.AddWithValue("schema", schema);
        if (await check.ExecuteScalarAsync(ct) is not true) throw new InvalidOperationException("A separate unprivileged non-owner role is required.");
        // Identifiers validated above; every grant is explicit, no ALL TABLES/future default privileges.
        var sql = $"""
            GRANT USAGE ON SCHEMA "{schema}" TO "{runtimeRole}";
            GRANT SELECT ON "{schema}"."VerificationReviewerGrants", "{schema}"."VerificationReviewerConflicts",
                "{schema}"."SellerProfiles", "{schema}"."SellerVerificationCases", "{schema}"."Tenants" TO "{runtimeRole}";
            """;
        if (!readOnly) sql += $"""
            GRANT UPDATE ("LockMarker") ON "{schema}"."VerificationReviewerGrants", "{schema}"."VerificationReviewerConflicts",
                "{schema}"."SellerVerificationCases" TO "{runtimeRole}";
            GRANT UPDATE ("VerificationStatus", "VerificationRevision") ON "{schema}"."SellerProfiles" TO "{runtimeRole}";
            GRANT SELECT, INSERT ON "{schema}"."SellerVerificationEvents" TO "{runtimeRole}";
            """;
        if (receipt) sql += $"GRANT SELECT ON \"{schema}\".\"SellerVerificationEvents\" TO \"{runtimeRole}\";";
        await using (var installed = new NpgsqlCommand("SELECT to_regclass(format('%I.\"ReviewV2ManagedCases\"',@schema)) IS NOT NULL", migrationOwner)) {
            installed.Parameters.AddWithValue("schema", schema);
            if (await installed.ExecuteScalarAsync(ct) is true) sql += $"GRANT SELECT ON \"{schema}\".\"ReviewV2ManagedCases\" TO \"{runtimeRole}\";";
        }
        await using var grant = new NpgsqlCommand(sql, migrationOwner);
        await grant.ExecuteNonQueryAsync(ct);
    }
}
