using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PrivateStudioOriginals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StudioOriginals",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    StoreId = table.Column<Guid>(type: "uuid", nullable: false),
                    DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                    ObjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<string>(type: "text", nullable: false),
                    Length = table.Column<int>(type: "integer", nullable: false),
                    Digest = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudioOriginals", x => new { x.TenantId, x.StoreId, x.DraftId });
                    table.CheckConstraint("CK_Original_Digest", "length(\"Digest\") = 32");
                    table.CheckConstraint("CK_Original_Length", "\"Length\" BETWEEN 1 AND 10000000");
                    table.CheckConstraint("CK_Original_Type", "\"Type\" IN ('image/jpeg','image/png','image/webp')");
                    table.ForeignKey(
                        name: "FK_StudioOriginals_StudioDrafts_TenantId_StoreId_DraftId",
                        columns: x => new { x.TenantId, x.StoreId, x.DraftId },
                        principalTable: "StudioDrafts",
                        principalColumns: new[] { "TenantId", "StoreId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StudioOriginals_ObjectId",
                table: "StudioOriginals",
                column: "ObjectId",
                unique: true);

            migrationBuilder.Sql("""
                CREATE FUNCTION studio_original_immutable() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'Studio original bindings are immutable';
                END $$;
                CREATE TRIGGER studio_original_immutable BEFORE UPDATE OR DELETE ON "StudioOriginals"
                FOR EACH ROW EXECUTE FUNCTION studio_original_immutable();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            SourceDowngradeGuard.Check(migrationBuilder);
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM "StudioOriginals") THEN
                        RAISE EXCEPTION 'Cannot drop populated Studio originals';
                    END IF;
                END $$;
                DROP TRIGGER studio_original_immutable ON "StudioOriginals";
                DROP FUNCTION studio_original_immutable();
                """);
            migrationBuilder.DropTable(
                name: "StudioOriginals");
        }
    }
}
