using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class StoreScopedStudioSkus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_StudioFacts_Field",
                table: "StudioFacts");

            migrationBuilder.AddColumn<string>(
                name: "SkuKey",
                table: "StudioFacts",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true,
                computedColumnSql: "CASE WHEN \"Field\" IN ('sellerSku','manufacturerSku') THEN upper(\"Value\" COLLATE \"C\") END",
                stored: true);

            migrationBuilder.CreateIndex(
                name: "UX_StudioFacts_StoreSku",
                table: "StudioFacts",
                columns: new[] { "TenantId", "StoreId", "Field", "SkuKey" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_StudioFacts_Field",
                table: "StudioFacts",
                sql: "\"Field\" IN ('brand','category','model','description','sellerSku','manufacturerSku')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StudioFacts_Sku",
                table: "StudioFacts",
                sql: " \"SkuKey\" IS NULL OR \"Value\" COLLATE \"C\" ~ '^[A-Za-z0-9][A-Za-z0-9._/-]{0,63}$' ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            SourceDowngradeGuard.Check(migrationBuilder);
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM "StudioFacts" WHERE "Field" IN ('sellerSku','manufacturerSku')) THEN
                        RAISE EXCEPTION 'Cannot downgrade populated Studio SKUs';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropIndex(
                name: "UX_StudioFacts_StoreSku",
                table: "StudioFacts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StudioFacts_Field",
                table: "StudioFacts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StudioFacts_Sku",
                table: "StudioFacts");

            migrationBuilder.DropColumn(
                name: "SkuKey",
                table: "StudioFacts");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StudioFacts_Field",
                table: "StudioFacts",
                sql: "\"Field\" IN ('brand','category','model','description')");
        }
    }
}
