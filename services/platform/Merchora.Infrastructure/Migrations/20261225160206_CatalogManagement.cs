using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CatalogManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Archived",
                table: "CatalogProducts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasPhoto",
                table: "CatalogProducts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "SearchKey",
                table: "CatalogProducts",
                type: "text",
                nullable: false,
                defaultValue: "");
            migrationBuilder.Sql("""
                UPDATE "CatalogProducts" p SET
                    "HasPhoto" = (p."Snapshot"::jsonb->>'ApprovedPhoto')::integer > 0,
                    "SearchKey" = upper(p."Name" || chr(10) || COALESCE((
                        SELECT string_agg(v->>'Sku',chr(10))
                        FROM jsonb_array_elements(p."Snapshot"::jsonb->'Variants') v
                    ),''));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            SourceDowngradeGuard.Check(migrationBuilder);
            migrationBuilder.DropColumn(
                name: "Archived",
                table: "CatalogProducts");

            migrationBuilder.DropColumn(
                name: "HasPhoto",
                table: "CatalogProducts");

            migrationBuilder.DropColumn(
                name: "SearchKey",
                table: "CatalogProducts");
        }
    }
}
