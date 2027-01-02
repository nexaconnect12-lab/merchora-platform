using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PhotoEdits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PhotoVersion",
                table: "PhotoVersions");

            migrationBuilder.RenameColumn(
                name: "Png",
                table: "PhotoVersions",
                newName: "Bytes");

            migrationBuilder.AddColumn<string>(
                name: "Edit",
                table: "PhotoVersions",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_PhotoVersion",
                table: "PhotoVersions",
                sql: " \"Number\" BETWEEN 1 AND 50 AND \"Revision\" > 0 AND \"Width\" BETWEEN 1 AND 1024 AND \"Height\" BETWEEN 1 AND 1024 AND length(\"Bytes\") BETWEEN 1 AND 5000000 AND length(\"SourceDigest\") = 32 AND length(\"Digest\") = 32 ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            SourceDowngradeGuard.Check(migrationBuilder);
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    LOCK TABLE "PhotoVersions" IN ACCESS EXCLUSIVE MODE;
                    IF EXISTS (SELECT 1 FROM "PhotoVersions" WHERE "Edit" IS NOT NULL) THEN
                        RAISE EXCEPTION 'Cannot discard saved photo edits';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropCheckConstraint(
                name: "CK_PhotoVersion",
                table: "PhotoVersions");

            migrationBuilder.DropColumn(
                name: "Edit",
                table: "PhotoVersions");

            migrationBuilder.RenameColumn(
                name: "Bytes",
                table: "PhotoVersions",
                newName: "Png");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PhotoVersion",
                table: "PhotoVersions",
                sql: " \"Number\" BETWEEN 1 AND 50 AND \"Revision\" > 0 AND \"Width\" BETWEEN 1 AND 1024 AND \"Height\" BETWEEN 1 AND 1024 AND length(\"Png\") BETWEEN 1 AND 5000000 AND length(\"SourceDigest\") = 32 AND length(\"Digest\") = 32 ");
        }
    }
}
