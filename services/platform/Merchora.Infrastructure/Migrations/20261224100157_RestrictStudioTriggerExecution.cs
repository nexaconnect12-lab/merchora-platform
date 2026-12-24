using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RestrictStudioTriggerExecution : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Existing triggers remain active. No application role calls these functions directly.
            migrationBuilder.Sql("""
                REVOKE EXECUTE ON FUNCTION studio_original_immutable() FROM PUBLIC;
                REVOKE EXECUTE ON FUNCTION "StudioEvidenceImmutable"() FROM PUBLIC;
                REVOKE EXECUTE ON FUNCTION reject_photo_version_change() FROM PUBLIC;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Keep the narrower permissions on rollback. The owning migrations drop the functions.
            // EF can commit each Down independently. Stop before even the history row is removed.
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
}
