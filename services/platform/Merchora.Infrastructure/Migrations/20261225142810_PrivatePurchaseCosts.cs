using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PrivatePurchaseCosts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PurchaseCosts",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    StoreId = table.Column<Guid>(type: "uuid", nullable: false),
                    DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                    ShopId = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    Retail = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    Discounted = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    Cost = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseCosts", x => new { x.TenantId, x.StoreId, x.DraftId, x.ShopId });
                    table.CheckConstraint("CK_PurchaseCosts_Amounts", "\"Revision\" > 0 AND \"Retail\" > 0 AND \"Discounted\" BETWEEN 0 AND \"Retail\" AND \"Cost\" >= 0");
                    table.CheckConstraint("CK_PurchaseCosts_Currency", "\"Currency\" IN ('SGD','MYR','THB','IDR','PHP','VND','AUD','GBP','JPY','USD','EUR','CNY','HKD')");
                    table.ForeignKey(
                        name: "FK_PurchaseCosts_DraftSources_TenantId_StoreId_DraftId",
                        columns: x => new { x.TenantId, x.StoreId, x.DraftId },
                        principalTable: "DraftSources",
                        principalColumns: new[] { "TenantId", "StoreId", "DraftId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseCosts_SourceShops_TenantId_StoreId_ShopId",
                        columns: x => new { x.TenantId, x.StoreId, x.ShopId },
                        principalTable: "SourceShops",
                        principalColumns: new[] { "TenantId", "StoreId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseCosts_TenantId_StoreId_ShopId",
                table: "PurchaseCosts",
                columns: new[] { "TenantId", "StoreId", "ShopId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            SourceDowngradeGuard.Check(migrationBuilder);
            migrationBuilder.DropTable(
                name: "PurchaseCosts");
        }
    }
}
