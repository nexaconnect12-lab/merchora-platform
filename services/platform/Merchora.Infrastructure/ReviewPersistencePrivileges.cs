using System.Text.RegularExpressions;
using Npgsql;

namespace Merchora.Infrastructure;

public enum ReviewStorageRole { Reader, Completion, Input, Lifecycle, Decision, LifecycleV2, LifecycleReaderV2, BrokerAcquisitionV2, SecurityWebV2, ManagedReader, ManagedCompletion, ManagedDecision, ManagedLifecycleReader, ManagedSession, ManagedSessionIssuer, CandidateIssuer, CandidateSession, ChallengeReader, ChallengeReserve, ChallengeCancel, ChallengeConsent, ChallengeClaim, ClaimedReader, CandidateRoot, CandidateStep, StepReader, StepConsumer }

// Explicit disposable/operator provisioning only. Never called by a request or migration.
public static class ReviewPersistencePrivileges
{
    private static void Identifier(string value)
    {
        if (!Regex.IsMatch(value, "^[a-z][a-z0-9_]{0,62}$", RegexOptions.CultureInvariant)) throw new ArgumentException("Bounded identifier required.");
    }
    private static string[] Selects(ReviewStorageRole kind) => kind switch
    {
        ReviewStorageRole.CandidateIssuer or ReviewStorageRole.CandidateSession => [..Selects(ReviewStorageRole.ManagedSession),
            "ReviewV2LifecycleSources", "ReviewV2LifecycleStates", "ReviewV2Containments", "ReviewV2SubjectFences"],
        ReviewStorageRole.ManagedSessionIssuer => Selects(ReviewStorageRole.ManagedSession),
        ReviewStorageRole.ManagedSession => ["ReviewScopes", "ReviewAuthorities", "ReviewEnrollments", "ReviewV2Sessions",
            "SourceManagedScopes", "SourceParticipantBindings", "SourceGuards", "SourceAdmissions", "SourceAssertions", "SourceEventHeads"],
        ReviewStorageRole.StepConsumer => [..Selects(ReviewStorageRole.StepReader), "ReviewV2Consumptions"],
        ReviewStorageRole.StepReader or ReviewStorageRole.CandidateStep => [..Selects(ReviewStorageRole.CandidateRoot), "ReviewV2ProofSteps"],
        ReviewStorageRole.CandidateRoot => [..Selects(ReviewStorageRole.ClaimedReader), "ReviewV2ProofRoots"],
        ReviewStorageRole.ClaimedReader or ReviewStorageRole.ChallengeConsent or ReviewStorageRole.ChallengeClaim =>
            [..Selects(ReviewStorageRole.ChallengeReserve), "ReviewV2OperationConsents"],
        ReviewStorageRole.ChallengeReader or ReviewStorageRole.ChallengeReserve =>
            [..Selects(ReviewStorageRole.ManagedLifecycleReader), "ReviewV2Challenges", "ReviewV2ChallengeClaims"],
        ReviewStorageRole.ChallengeCancel => ["SourceParticipantBindings", "SourceManagedScopes", "ReviewV2Challenges", "ReviewV2Sessions"],
        ReviewStorageRole.ManagedLifecycleReader=>[..Selects(ReviewStorageRole.LifecycleReaderV2),"SourceManagedScopes","SourceParticipantBindings","SourceGuards","SourceAdmissions","SourceAssertions","SourceEventHeads"],
        ReviewStorageRole.ManagedReader=>[..Selects(ReviewStorageRole.Reader),"SourceManagedScopes","SourceParticipantBindings","SourceGuards","SourceAdmissions","SourceAssertions","SourceEventHeads"],
        ReviewStorageRole.ManagedDecision=>Selects(ReviewStorageRole.ManagedReader),
        ReviewStorageRole.ManagedCompletion=>Selects(ReviewStorageRole.ManagedReader),
        ReviewStorageRole.SecurityWebV2 => ["ReviewScopes","ReviewAuthorities","ReviewEnrollments","ReviewV2Sessions","ReviewV2SessionSecrets","ReviewV2SecurityWebRecords","ReviewOperations","ReviewV2LifecycleReceipts"],
        ReviewStorageRole.BrokerAcquisitionV2 => ["ReviewScopes", "ReviewAuthorities", "ReviewEnrollments", "ReviewOperations", "ReviewV2DecisionGrants", "ReviewV2Sessions",
            "ReviewV2LifecycleSources", "ReviewV2Containments", "ReviewV2SubjectFences", "ReviewV2LifecycleStates", "ReviewV2Challenges", "ReviewV2ProofRoots", "ReviewV2ProofSteps", "ReviewV2Consumptions"],
        ReviewStorageRole.LifecycleV2 => ReviewV2LifecyclePrivileges.LifecycleSelects,
        ReviewStorageRole.LifecycleReaderV2 => ["ReviewScopes", "ReviewAuthorities", "ReviewEnrollments", "ReviewOperations", "ReviewV2DecisionGrants", "ReviewV2Sessions",
            "ReviewV2LifecycleSources", "ReviewV2Containments", "ReviewV2SubjectFences", "ReviewV2LifecycleStates", "ReviewV2LifecycleReceipts", "ReviewV2DenialEffects"],
        ReviewStorageRole.Input => ["ReviewScopes", "ReviewInputs", "ReviewOperations", "SellerProfiles", "SellerVerificationCases", "Tenants"],
        ReviewStorageRole.Lifecycle => ["ReviewPolicies", "ReviewScopes", "ReviewAuthorities", "ReviewEnrollments", "ReviewOperations"],
        ReviewStorageRole.Reader or ReviewStorageRole.Completion or ReviewStorageRole.Decision => ["ReviewPolicies", "ReviewScopes", "ReviewInputs", "ReviewAuthorities", "ReviewEnrollments",
            "ReviewCompletions", "ReviewOperations", "ReviewV2References", "ReviewV2CompletionReceipts", "ReviewV2ManagedCases", "ReviewV2DecisionGrants", "ReviewV2DecisionReceipts", "SellerProfiles", "SellerVerificationCases", "Tenants"],
        _ => throw new ArgumentException("Unknown storage role.")
    };
    private static string[] Inserts(ReviewStorageRole kind) => kind switch
    {
        ReviewStorageRole.StepConsumer => ["ReviewOperations", "ReviewAudit", "ReviewV2LifecycleReceipts", "ReviewV2Consumptions"],
        ReviewStorageRole.CandidateStep => ["ReviewV2ProofSteps"],
        ReviewStorageRole.CandidateRoot => ["ReviewV2ProofRoots"],
        ReviewStorageRole.ChallengeConsent => ["ReviewV2OperationConsents"],
        ReviewStorageRole.ChallengeClaim => ["ReviewV2ChallengeClaims"],
        ReviewStorageRole.ChallengeReserve => ["ReviewV2Challenges"],
        ReviewStorageRole.ChallengeCancel or ReviewStorageRole.CandidateSession => [],
        ReviewStorageRole.CandidateIssuer or ReviewStorageRole.ManagedSessionIssuer => ["ReviewV2Sessions"],
        ReviewStorageRole.SecurityWebV2 => ["ReviewV2Sessions","ReviewV2SessionSecrets","ReviewV2SecurityWebRecords"],
        ReviewStorageRole.BrokerAcquisitionV2 => ["ReviewV2Sessions", "ReviewV2Challenges", "ReviewV2ProofRoots", "ReviewV2ProofSteps"],
        ReviewStorageRole.StepReader or ReviewStorageRole.ClaimedReader or ReviewStorageRole.ChallengeReader or ReviewStorageRole.Reader or ReviewStorageRole.LifecycleReaderV2 or ReviewStorageRole.ManagedReader or ReviewStorageRole.ManagedLifecycleReader or ReviewStorageRole.ManagedSession => [], ReviewStorageRole.Completion or ReviewStorageRole.ManagedCompletion => ["ReviewOperations", "ReviewAudit", "ReviewCompletions", "ReviewV2CompletionReceipts"],
        ReviewStorageRole.Decision or ReviewStorageRole.ManagedDecision => ["ReviewOperations", "ReviewAudit", "ReviewV2DecisionReceipts"],
        ReviewStorageRole.LifecycleV2 => ["ReviewOperations", "ReviewAudit", "ReviewV2LifecycleReceipts", "ReviewV2Consumptions", "ReviewV2DenialEffects"],
        ReviewStorageRole.Input or ReviewStorageRole.Lifecycle => ["ReviewOperations", "ReviewAudit"], _ => throw new ArgumentException("Unknown storage role.")
    };
    private static Dictionary<string, string[]> CandidateUpdates(ReviewStorageRole role)
    {
        var updates = Updates(role == ReviewStorageRole.CandidateIssuer ? ReviewStorageRole.ManagedSessionIssuer : ReviewStorageRole.ManagedSession);
        foreach (var table in new[] { "ReviewV2LifecycleSources", "ReviewV2Containments", "ReviewV2SubjectFences" })
            updates[table] = ["LockMarker"];
        return updates;
    }
    private static Dictionary<string, string[]> ConsumptionUpdates()
    {
        var updates = Updates(ReviewStorageRole.ChallengeReserve);
        updates["ReviewAuthorities"] = ["LockMarker", "Active", "State", "LifecycleRevision"];
        updates["ReviewEnrollments"] = ["LockMarker", "Revision", "State", "Payload"];
        updates["ReviewV2LifecycleStates"] = ["ReviewPinPayload"];
        return updates;
    }

    private static Dictionary<string, string[]> Updates(ReviewStorageRole kind) => kind switch
    {
        ReviewStorageRole.ChallengeConsent or ReviewStorageRole.ChallengeClaim or ReviewStorageRole.CandidateRoot or ReviewStorageRole.CandidateStep => Updates(ReviewStorageRole.ChallengeReserve),
        ReviewStorageRole.StepConsumer => ConsumptionUpdates(),
        ReviewStorageRole.ChallengeReserve => new() { ["ReviewScopes"] = ["LockMarker"], ["ReviewAuthorities"] = ["LockMarker"],
            ["ReviewEnrollments"] = ["LockMarker"], ["ReviewV2SubjectFences"] = ["LockMarker"], ["ReviewV2Containments"] = ["LockMarker"],
            ["ReviewV2LifecycleSources"] = ["LockMarker"], ["ReviewV2Sessions"] = ["LockMarker"] },
        ReviewStorageRole.ChallengeCancel => new() { ["ReviewV2Challenges"] = ["Withdrawn"], ["ReviewV2Sessions"] = ["LockMarker"] },
        ReviewStorageRole.CandidateIssuer or ReviewStorageRole.CandidateSession => CandidateUpdates(kind),
        ReviewStorageRole.ManagedSessionIssuer => new() { ["ReviewScopes"] = ["LockMarker"], ["ReviewAuthorities"] = ["LockMarker"] },
        ReviewStorageRole.ManagedSession => new() { ["ReviewScopes"] = ["LockMarker"], ["ReviewAuthorities"] = ["LockMarker"],
            ["ReviewV2Sessions"] = ["Revoked", "Epoch"] },
        ReviewStorageRole.SecurityWebV2 => new(){["ReviewScopes"]=["LockMarker"],["ReviewAuthorities"]=["LockMarker"],["ReviewV2Sessions"]=["LockMarker","Revoked","Epoch"],
            ["ReviewV2SecurityWebRecords"]=["Version","Ciphertext"]},
        ReviewStorageRole.BrokerAcquisitionV2 => new() { ["ReviewScopes"] = ["LockMarker"], ["ReviewAuthorities"] = ["LockMarker"], ["ReviewEnrollments"] = ["LockMarker"],
            ["ReviewV2Containments"] = ["LockMarker"], ["ReviewV2SubjectFences"] = ["LockMarker"], ["ReviewV2LifecycleSources"] = ["LockMarker"],
            ["ReviewV2Sessions"] = ["LockMarker", "Revoked", "Epoch"], ["ReviewV2Challenges"] = ["Attempts", "Withdrawn"], ["ReviewV2ProofRoots"] = ["Withdrawn"], ["ReviewV2ProofSteps"] = ["Withdrawn"] },
        ReviewStorageRole.StepReader or ReviewStorageRole.ClaimedReader or ReviewStorageRole.ChallengeReader or ReviewStorageRole.Reader or ReviewStorageRole.LifecycleReaderV2 or ReviewStorageRole.ManagedReader or ReviewStorageRole.ManagedLifecycleReader => [],
        ReviewStorageRole.LifecycleV2 => ReviewV2LifecyclePrivileges.LifecycleUpdates,
        ReviewStorageRole.Decision or ReviewStorageRole.ManagedDecision => new() { ["ReviewScopes"] = ["LockMarker"], ["ReviewAuthorities"] = ["LockMarker"], ["ReviewV2DecisionGrants"] = ["LockMarker"],
            ["ReviewCompletions"] = ["LockMarker"],
            ["SellerProfiles"] = ["ReviewLockMarker", "VerificationStatus", "VerificationRevision"], ["SellerVerificationCases"] = ["LockMarker"], ["ReviewInputs"] = ["LockMarker"] },
        ReviewStorageRole.Completion or ReviewStorageRole.ManagedCompletion => new() { ["ReviewScopes"] = ["LockMarker"], ["ReviewAuthorities"] = ["LockMarker"],
            ["SellerProfiles"] = ["ReviewLockMarker"], ["SellerVerificationCases"] = ["LockMarker"], ["ReviewInputs"] = ["LockMarker"] },
        ReviewStorageRole.Input => new() { ["ReviewScopes"] = ["LockMarker"], ["SellerProfiles"] = ["ReviewLockMarker"],
            ["SellerVerificationCases"] = ["LockMarker"], ["ReviewInputs"] = ["LockMarker", "Revision", "Payload"] },
        ReviewStorageRole.Lifecycle => new() { ["ReviewScopes"] = ["LockMarker"], ["ReviewAuthorities"] = ["LockMarker", "Active", "State", "LifecycleRevision"],
            ["ReviewEnrollments"] = ["LockMarker", "Revision", "State", "Payload", "TargetGrantDigest"] },
        _ => throw new ArgumentException("Unknown storage role.")
    };
    public static Task GrantAsync(NpgsqlConnection owner, string schema, string role, ReviewStorageRole kind, CancellationToken ct = default)
        => GrantProfileAsync(owner, schema, role, Selects(kind), Inserts(kind), Updates(kind), ct, kind);
    internal static async Task GrantProfileAsync(NpgsqlConnection owner, string schema, string role, string[] select, string[] insert,
        Dictionary<string, string[]> update, CancellationToken ct, ReviewStorageRole? profile = null)
    {
        Identifier(schema); Identifier(role);
        await using var fresh = new NpgsqlCommand("""
            SELECT NOT (r.rolsuper OR r.rolcreaterole OR r.rolcreatedb OR r.rolreplication OR r.rolbypassrls OR r.rolinherit)
              AND NOT EXISTS (SELECT 1 FROM pg_auth_members WHERE member=r.oid)
              AND NOT EXISTS (SELECT 1 FROM pg_namespace WHERE nspowner=r.oid)
              AND NOT EXISTS (SELECT 1 FROM pg_class WHERE relowner=r.oid)
              AND NOT EXISTS (SELECT 1 FROM information_schema.table_privileges WHERE grantee=r.rolname)
              AND NOT EXISTS (SELECT 1 FROM information_schema.column_privileges WHERE grantee=r.rolname)
            FROM pg_roles r WHERE rolname=@role
            """, owner);
        fresh.Parameters.AddWithValue("role", role);
        if (await fresh.ExecuteScalarAsync(ct) is not true) throw new InvalidOperationException("Fresh non-owner role required.");
        var sql = $"GRANT USAGE ON SCHEMA \"{schema}\" TO \"{role}\";";
        if (profile == ReviewStorageRole.StepReader) sql += $"GRANT SELECT (\"ReferenceDigest\") ON \"{schema}\".\"ReviewV2Consumptions\" TO \"{role}\";";
        if (profile == ReviewStorageRole.ClaimedReader) sql += $"GRANT SELECT (\"ChallengeHash\") ON \"{schema}\".\"ReviewV2ProofRoots\" TO \"{role}\";";
        foreach (var table in select) sql += $"GRANT SELECT ON \"{schema}\".\"{table}\" TO \"{role}\";";
        foreach (var table in insert) sql += $"GRANT INSERT ON \"{schema}\".\"{table}\" TO \"{role}\";";
        foreach (var (table, columns) in update) sql += $"GRANT UPDATE ({string.Join(',', columns.Select(c => '"' + c + '"'))}) ON \"{schema}\".\"{table}\" TO \"{role}\";";
        await using var grant = new NpgsqlCommand(sql, owner); await grant.ExecuteNonQueryAsync(ct);
    }
    // Check actual privileges, including extra column/table authority and executable definer functions.
    public static async Task ValidateAsync(NpgsqlConnection connection, string schema, ReviewStorageRole kind, CancellationToken ct = default){
        if(kind is not(ReviewStorageRole.StepConsumer or ReviewStorageRole.StepReader or ReviewStorageRole.CandidateStep or ReviewStorageRole.CandidateRoot or ReviewStorageRole.ClaimedReader or ReviewStorageRole.ChallengeConsent or ReviewStorageRole.ChallengeClaim or ReviewStorageRole.ChallengeReserve or ReviewStorageRole.ChallengeCancel or ReviewStorageRole.ChallengeReader or ReviewStorageRole.CandidateIssuer or ReviewStorageRole.CandidateSession or ReviewStorageRole.ManagedSessionIssuer or ReviewStorageRole.ManagedSession or ReviewStorageRole.ManagedLifecycleReader or ReviewStorageRole.ManagedReader or ReviewStorageRole.ManagedCompletion or ReviewStorageRole.ManagedDecision)&&await SourceCutoverFence.Quarantined(connection,schema,ct))throw new InvalidOperationException("Unintegrated review profile is fenced.");
        await ValidateProfileAsync(connection,schema,Selects(kind),Inserts(kind),Updates(kind),ct,kind);
    }
    internal static async Task ValidateProfileAsync(NpgsqlConnection connection, string schema, string[] selects, string[] inserts,
        Dictionary<string, string[]> updates, CancellationToken ct, ReviewStorageRole? profile = null)
    {
        Identifier(schema);
        await using var guard = new NpgsqlCommand("""
            SELECT NOT (r.rolsuper OR r.rolcreaterole OR r.rolcreatedb OR r.rolreplication OR r.rolbypassrls OR r.rolinherit)
              AND NOT EXISTS (SELECT 1 FROM pg_auth_members WHERE member=r.oid)
              AND NOT EXISTS (SELECT 1 FROM pg_namespace WHERE nspowner=r.oid)
              AND NOT EXISTS (SELECT 1 FROM pg_class WHERE relowner=r.oid)
              AND NOT has_database_privilege(current_user,current_database(),'CREATE')
              AND NOT EXISTS (SELECT 1 FROM pg_namespace n WHERE n.nspname !~ '^pg_' AND n.nspname<>'information_schema'
                  AND has_schema_privilege(current_user,n.oid,'CREATE'))
              AND NOT EXISTS (SELECT 1 FROM pg_proc p JOIN pg_namespace n ON n.oid=p.pronamespace
                  WHERE n.nspname !~ '^pg_' AND n.nspname<>'information_schema' AND (n.nspname=@schema OR p.prosecdef)
                    AND has_schema_privilege(current_user,n.oid,'USAGE') AND has_function_privilege(current_user,p.oid,'EXECUTE'))
            FROM pg_roles r WHERE r.rolname=current_user
            """, connection);
        guard.Parameters.AddWithValue("schema", schema);
        if (await guard.ExecuteScalarAsync(ct) is not true) throw new InvalidOperationException("Unsafe review role.");
        await using var query = new NpgsqlCommand("""
            SELECT n.nspname,c.relname,a.attname,
                has_table_privilege(current_user,c.oid,'SELECT'),has_table_privilege(current_user,c.oid,'INSERT'),
                has_table_privilege(current_user,c.oid,'UPDATE,DELETE,TRUNCATE,REFERENCES,TRIGGER'),
                has_column_privilege(current_user,c.oid,a.attnum,'UPDATE'),has_column_privilege(current_user,c.oid,a.attnum,'REFERENCES'),
                has_column_privilege(current_user,c.oid,a.attnum,'SELECT'),has_column_privilege(current_user,c.oid,a.attnum,'INSERT')
            FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace JOIN pg_attribute a ON a.attrelid=c.oid
            WHERE c.relkind IN ('r','p','v','m','f') AND n.nspname !~ '^pg_' AND n.nspname<>'information_schema' AND a.attnum>0 AND NOT a.attisdropped
            """, connection);
        var seen = new HashSet<string>();
        await using var rows = await query.ExecuteReaderAsync(ct);
        while (await rows.ReadAsync(ct))
        {
            var local = rows.GetString(0) == schema; var table = rows.GetString(1); var column = rows.GetString(2);
            if (local) seen.Add(table);
            var select = local && selects.Contains(table); var insert = local && inserts.Contains(table);
            var columnSelect = select || local && (
                profile == ReviewStorageRole.ClaimedReader && table == "ReviewV2ProofRoots" && column == "ChallengeHash" ||
                profile == ReviewStorageRole.StepReader && table == "ReviewV2Consumptions" && column == "ReferenceDigest");
            var update = local && updates.TryGetValue(table, out var columns) && columns.Contains(column);
            if (rows.GetBoolean(3) != select || rows.GetBoolean(4) != insert || rows.GetBoolean(5) || rows.GetBoolean(6) != update ||
                rows.GetBoolean(7) || rows.GetBoolean(8) != columnSelect || rows.GetBoolean(9) != insert) throw new InvalidOperationException("Unsafe review privileges.");
        }
        if (selects.Concat(inserts).Any(table => !seen.Contains(table))) throw new InvalidOperationException("Missing review schema.");
    }
}
