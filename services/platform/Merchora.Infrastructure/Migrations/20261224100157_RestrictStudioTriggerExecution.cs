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
        }
    }
}
