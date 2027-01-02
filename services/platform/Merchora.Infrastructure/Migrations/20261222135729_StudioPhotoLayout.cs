using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class StudioPhotoLayout : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Angle",
                table: "StudioAngles");

            migrationBuilder.AddColumn<string>(
                name: "PhotoOrder",
                table: "StudioDrafts",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PhotoRevision",
                table: "StudioDrafts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PrimaryPhoto",
                table: "StudioDrafts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Angle",
                table: "StudioAngles",
                sql: " \"Slot\" >= 0 AND length(\"Digest\") = 64 AND \"Length\" BETWEEN 12 AND 10000000 AND (\"Pending\" IS NULL OR length(\"Pending\") = \"Length\") ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            SourceDowngradeGuard.Check(migrationBuilder);
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM "StudioDrafts" WHERE "PhotoOrder" IS NOT NULL) THEN
                        RAISE EXCEPTION 'Preserve saved Studio photo layouts';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropCheckConstraint(
                name: "CK_Angle",
                table: "StudioAngles");

            migrationBuilder.DropColumn(
                name: "PhotoOrder",
                table: "StudioDrafts");

            migrationBuilder.DropColumn(
                name: "PhotoRevision",
                table: "StudioDrafts");

            migrationBuilder.DropColumn(
                name: "PrimaryPhoto",
                table: "StudioDrafts");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Angle",
                table: "StudioAngles",
                sql: " \"Slot\" BETWEEN 0 AND 5 AND length(\"Digest\") = 64 AND \"Length\" BETWEEN 12 AND 10000000 AND (\"Pending\" IS NULL OR length(\"Pending\") = \"Length\") ");
        }
    }
}
