using Microsoft.EntityFrameworkCore.Migrations;

namespace Merchora.Infrastructure.Migrations;

// EF can commit each Down independently. Refuse before dropping any later table
// or deleting its migration history row in a quarantined or consent-bearing schema.
internal static class SourceDowngradeGuard
{
    internal static void Check(MigrationBuilder migrationBuilder)
    {
        if (migrationBuilder.ActiveProvider != "Npgsql.EntityFrameworkCore.PostgreSQL") return;
        migrationBuilder.Sql("""
            DO $stage$ BEGIN
              IF EXISTS (SELECT 1 FROM "ReviewV2OperationConsents") THEN
                RAISE EXCEPTION 'Retained candidate consent history' USING ERRCODE='23514';
              END IF;
              IF EXISTS (SELECT 1 FROM "SourceManagedScopes") OR
                 COALESCE(obj_description(current_schema()::regnamespace, 'pg_namespace'), '') LIKE 'merchora-source-quarantine/1/%'
              THEN RAISE EXCEPTION 'Staged source downgrade refused' USING ERRCODE='23514'; END IF;
            END $stage$;
            """);
    }
}
