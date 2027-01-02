using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PhotoVersions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PhotoVersions",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    StoreId = table.Column<Guid>(type: "uuid", nullable: false),
                    DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    Operation = table.Column<Guid>(type: "uuid", nullable: false),
                    Source = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    SourceDigest = table.Column<byte[]>(type: "bytea", nullable: false),
                    Method = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Width = table.Column<int>(type: "integer", nullable: false),
                    Height = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Png = table.Column<byte[]>(type: "bytea", nullable: false),
                    Digest = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PhotoVersions", x => new { x.TenantId, x.StoreId, x.DraftId, x.Number });
                    table.CheckConstraint("CK_PhotoVersion", " \"Number\" BETWEEN 1 AND 50 AND \"Revision\" > 0 AND \"Width\" BETWEEN 1 AND 1024 AND \"Height\" BETWEEN 1 AND 1024 AND length(\"Png\") BETWEEN 1 AND 5000000 AND length(\"SourceDigest\") = 32 AND length(\"Digest\") = 32 ");
                    table.ForeignKey(
                        name: "FK_PhotoVersions_StudioDrafts_TenantId_StoreId_DraftId",
                        columns: x => new { x.TenantId, x.StoreId, x.DraftId },
                        principalTable: "StudioDrafts",
                        principalColumns: new[] { "TenantId", "StoreId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PhotoVersions_TenantId_StoreId_DraftId_Operation",
                table: "PhotoVersions",
                columns: new[] { "TenantId", "StoreId", "DraftId", "Operation" },
                unique: true);
            migrationBuilder.Sql("""
                CREATE FUNCTION reject_photo_version_change() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'Photo versions are immutable';
                END $$;
                CREATE TRIGGER immutable_photo_versions BEFORE UPDATE OR DELETE OR TRUNCATE ON "PhotoVersions"
                    FOR EACH STATEMENT EXECUTE FUNCTION reject_photo_version_change();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            SourceDowngradeGuard.Check(migrationBuilder);
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    LOCK TABLE "PhotoVersions" IN ACCESS EXCLUSIVE MODE;
                    IF EXISTS (SELECT 1 FROM "PhotoVersions") THEN
                        RAISE EXCEPTION 'Cannot drop stored photo history';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropTable(
                name: "PhotoVersions");
            migrationBuilder.Sql("DROP FUNCTION reject_photo_version_change();");
        }
    }
}
