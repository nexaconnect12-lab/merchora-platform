using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class StudioGalleryStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "OriginalDelivered",
                table: "StudioDrafts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Recognition",
                table: "StudioDrafts",
                type: "character varying(12)",
                maxLength: 12,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            SourceDowngradeGuard.Check(migrationBuilder);
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM "StudioDrafts" WHERE "OriginalDelivered" OR "Recognition" IS NOT NULL) THEN
                        RAISE EXCEPTION 'Preserve saved Studio status';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropColumn(
                name: "OriginalDelivered",
                table: "StudioDrafts");

            migrationBuilder.DropColumn(
                name: "Recognition",
                table: "StudioDrafts");
        }
    }
}
