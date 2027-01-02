using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class StudioEvidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_StudioFacts_Field",
                table: "StudioFacts");

            migrationBuilder.CreateTable(
                name: "StudioEvidence",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    StoreId = table.Column<Guid>(type: "uuid", nullable: false),
                    DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    Field = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Previous = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Value = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Confirmed = table.Column<bool>(type: "boolean", nullable: false),
                    Origin = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Evidence = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: true),
                    RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudioEvidence", x => new { x.TenantId, x.StoreId, x.DraftId, x.Revision, x.Field });
                    table.ForeignKey(
                        name: "FK_StudioEvidence_StudioDrafts_TenantId_StoreId_DraftId",
                        columns: x => new { x.TenantId, x.StoreId, x.DraftId },
                        principalTable: "StudioDrafts",
                        principalColumns: new[] { "TenantId", "StoreId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql("""
                CREATE FUNCTION "StudioEvidenceImmutable"() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'Studio evidence is append-only';
                END $$;
                CREATE TRIGGER "StudioEvidenceImmutable" BEFORE UPDATE OR DELETE ON "StudioEvidence"
                    FOR EACH ROW EXECUTE FUNCTION "StudioEvidenceImmutable"();
                """);

            migrationBuilder.AddCheckConstraint(
                name: "CK_StudioFacts_Field",
                table: "StudioFacts",
                sql: "\"Field\" IN ('brand','category','model','description','sellerSku','manufacturerSku','gtin','subcategory','unit','tags','color','size','material','condition','length','width','height','weight','capacity','strapDrop','sleeveLength','care','origin','warranty')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            SourceDowngradeGuard.Check(migrationBuilder);
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM "StudioEvidence") THEN
                        RAISE EXCEPTION 'Preserve saved Studio evidence';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropTable(
                name: "StudioEvidence");
            migrationBuilder.Sql("""DROP FUNCTION "StudioEvidenceImmutable"()""");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StudioFacts_Field",
                table: "StudioFacts");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StudioFacts_Field",
                table: "StudioFacts",
                sql: "\"Field\" IN ('brand','category','model','description','sellerSku','manufacturerSku','gtin')");
        }
    }
}
