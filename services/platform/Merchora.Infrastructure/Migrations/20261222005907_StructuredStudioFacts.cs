using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class StructuredStudioFacts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StudioFacts",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    StoreId = table.Column<Guid>(type: "uuid", nullable: false),
                    DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                    Field = table.Column<string>(type: "text", nullable: false),
                    Value = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    Source = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudioFacts", x => new { x.TenantId, x.StoreId, x.DraftId, x.Field });
                    table.CheckConstraint("CK_StudioFacts_Field", "\"Field\" IN ('brand','category','model','description')");
                    table.CheckConstraint("CK_StudioFacts_Source", "\"Source\" IN ('UserEntered','UserConfirmed')");
                    table.CheckConstraint("CK_StudioFacts_Value", "length(trim(\"Value\")) BETWEEN 1 AND 2000 AND (\"Field\" = 'description' OR length(\"Value\") <= 120)");
                    table.ForeignKey(
                        name: "FK_StudioFacts_StudioDrafts_TenantId_StoreId_DraftId",
                        columns: x => new { x.TenantId, x.StoreId, x.DraftId },
                        principalTable: "StudioDrafts",
                        principalColumns: new[] { "TenantId", "StoreId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            SourceDowngradeGuard.Check(migrationBuilder);
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM "StudioFacts") THEN
                        RAISE EXCEPTION 'Cannot drop populated Studio facts';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropTable(
                name: "StudioFacts");
        }
    }
}
