using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PrivateStudioSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StudioAngles",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    StoreId = table.Column<Guid>(type: "uuid", nullable: false),
                    DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                    Slot = table.Column<int>(type: "integer", nullable: false),
                    ObjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<string>(type: "text", nullable: false),
                    Length = table.Column<int>(type: "integer", nullable: false),
                    Digest = table.Column<string>(type: "text", nullable: false),
                    Pending = table.Column<byte[]>(type: "bytea", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudioAngles", x => new { x.TenantId, x.StoreId, x.DraftId, x.Slot });
                    table.CheckConstraint("CK_Angle", " \"Slot\" BETWEEN 0 AND 5 AND length(\"Digest\") = 64 AND \"Length\" BETWEEN 12 AND 10000000 AND (\"Pending\" IS NULL OR length(\"Pending\") = \"Length\") ");
                    table.ForeignKey(
                        name: "FK_StudioAngles_StudioDrafts_TenantId_StoreId_DraftId",
                        columns: x => new { x.TenantId, x.StoreId, x.DraftId },
                        principalTable: "StudioDrafts",
                        principalColumns: new[] { "TenantId", "StoreId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StudioBlocks",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    StoreId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                    Offset = table.Column<int>(type: "integer", nullable: false),
                    Manifest = table.Column<string>(type: "text", nullable: false),
                    Bytes = table.Column<byte[]>(type: "bytea", nullable: false),
                    Expires = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudioBlocks", x => new { x.TenantId, x.StoreId, x.ProfileId, x.DraftId, x.Offset });
                    table.CheckConstraint("CK_Block_Size", " \"Offset\" >= 0 AND \"Offset\" + length(\"Bytes\") <= 33554432 AND length(\"Bytes\") BETWEEN 1 AND 1048576 ");
                    table.ForeignKey(
                        name: "FK_StudioBlocks_Stores_TenantId_StoreId",
                        columns: x => new { x.TenantId, x.StoreId },
                        principalTable: "Stores",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StudioReceipts",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    StoreId = table.Column<Guid>(type: "uuid", nullable: false),
                    DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    ProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    Manifest = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudioReceipts", x => new { x.TenantId, x.StoreId, x.DraftId, x.Revision });
                    table.ForeignKey(
                        name: "FK_StudioReceipts_StudioDrafts_TenantId_StoreId_DraftId",
                        columns: x => new { x.TenantId, x.StoreId, x.DraftId },
                        principalTable: "StudioDrafts",
                        principalColumns: new[] { "TenantId", "StoreId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StudioAngles_ObjectId",
                table: "StudioAngles",
                column: "ObjectId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudioAngles_TenantId_StoreId_DraftId_Digest",
                table: "StudioAngles",
                columns: new[] { "TenantId", "StoreId", "DraftId", "Digest" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudioBlocks_TenantId_StoreId_ProfileId_Expires",
                table: "StudioBlocks",
                columns: new[] { "TenantId", "StoreId", "ProfileId", "Expires" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            SourceDowngradeGuard.Check(migrationBuilder);
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT FROM "StudioAngles") OR EXISTS (SELECT FROM "StudioBlocks") OR EXISTS (SELECT FROM "StudioReceipts")
                    THEN RAISE EXCEPTION 'Cannot downgrade populated Studio sync storage'; END IF;
                END $$;
                """);
            migrationBuilder.DropTable(
                name: "StudioAngles");

            migrationBuilder.DropTable(
                name: "StudioBlocks");

            migrationBuilder.DropTable(
                name: "StudioReceipts");
        }
    }
}
