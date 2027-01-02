using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class StoreScopedStudioGtin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_StudioFacts_Field",
                table: "StudioFacts");

            migrationBuilder.AddColumn<string>(
                name: "GtinKey",
                table: "StudioFacts",
                type: "character varying(14)",
                maxLength: 14,
                nullable: true,
                computedColumnSql: "CASE WHEN \"Field\" = 'gtin' THEN lpad(\"Value\", 14, '0') END",
                stored: true);

            migrationBuilder.CreateIndex(
                name: "UX_StudioFacts_StoreGtin",
                table: "StudioFacts",
                columns: new[] { "TenantId", "StoreId", "GtinKey" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_StudioFacts_Field",
                table: "StudioFacts",
                sql: "\"Field\" IN ('brand','category','model','description','sellerSku','manufacturerSku','gtin')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StudioFacts_Gtin",
                table: "StudioFacts",
                sql: "CASE WHEN \"Field\" <> 'gtin' THEN TRUE\n     WHEN length(\"Value\") IN (8,12,13,14) AND  \"Value\" COLLATE \"C\" ~ '^[0-9]+$'  AND \"GtinKey\" <> '00000000000000'\n     THEN (CAST(substr(\"GtinKey\", 1, 1) AS integer) * 3 + CAST(substr(\"GtinKey\", 2, 1) AS integer) * 1 + CAST(substr(\"GtinKey\", 3, 1) AS integer) * 3 + CAST(substr(\"GtinKey\", 4, 1) AS integer) * 1 + CAST(substr(\"GtinKey\", 5, 1) AS integer) * 3 + CAST(substr(\"GtinKey\", 6, 1) AS integer) * 1 + CAST(substr(\"GtinKey\", 7, 1) AS integer) * 3 + CAST(substr(\"GtinKey\", 8, 1) AS integer) * 1 + CAST(substr(\"GtinKey\", 9, 1) AS integer) * 3 + CAST(substr(\"GtinKey\", 10, 1) AS integer) * 1 + CAST(substr(\"GtinKey\", 11, 1) AS integer) * 3 + CAST(substr(\"GtinKey\", 12, 1) AS integer) * 1 + CAST(substr(\"GtinKey\", 13, 1) AS integer) * 3 + CAST(substr(\"GtinKey\", 14, 1) AS integer) * 1) % 10 = 0 ELSE FALSE END");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            SourceDowngradeGuard.Check(migrationBuilder);
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM "StudioFacts" WHERE "Field" = 'gtin') THEN
                        RAISE EXCEPTION 'Cannot downgrade populated Studio GTINs';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropIndex(
                name: "UX_StudioFacts_StoreGtin",
                table: "StudioFacts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StudioFacts_Field",
                table: "StudioFacts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StudioFacts_Gtin",
                table: "StudioFacts");

            migrationBuilder.DropColumn(
                name: "GtinKey",
                table: "StudioFacts");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StudioFacts_Field",
                table: "StudioFacts",
                sql: "\"Field\" IN ('brand','category','model','description','sellerSku','manufacturerSku')");
        }
    }
}
