using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SourcingAvailability : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SourcingAvailability",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    StoreId = table.Column<Guid>(type: "uuid", nullable: false),
                    DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                    ShopId = table.Column<Guid>(type: "uuid", nullable: false),
                    DraftRevision = table.Column<int>(type: "integer", nullable: false),
                    ShopRevision = table.Column<int>(type: "integer", nullable: false),
                    SourceRevision = table.Column<int>(type: "integer", nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    Mode = table.Column<string>(type: "text", nullable: false),
                    PurchaseStatus = table.Column<string>(type: "text", nullable: false),
                    Availability = table.Column<string>(type: "text", nullable: false),
                    LastCheckedAt = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourcingAvailability", x => new { x.TenantId, x.StoreId, x.DraftId, x.ShopId });
                    table.CheckConstraint("CK_SourcingAvailability", "\"Mode\" IN ('ready-stock','pre-order','personal-shopper') AND \"PurchaseStatus\" IN ('not-purchased','ordered','purchased','returned') AND \"Availability\" IN ('unknown','available','unavailable') AND (\"Availability\" = 'unknown' OR \"LastCheckedAt\" IS NOT NULL) AND (\"Mode\" <> 'ready-stock' OR \"Availability\" <> 'available' OR \"PurchaseStatus\" = 'purchased') AND \"Revision\" > 0 AND \"DraftRevision\" > 0 AND \"ShopRevision\" > 0 AND \"SourceRevision\" > 0");
                    table.ForeignKey(
                        name: "FK_SourcingAvailability_DraftSources_TenantId_StoreId_DraftId",
                        columns: x => new { x.TenantId, x.StoreId, x.DraftId },
                        principalTable: "DraftSources",
                        principalColumns: new[] { "TenantId", "StoreId", "DraftId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SourcingAvailability_SourceShops_TenantId_StoreId_ShopId",
                        columns: x => new { x.TenantId, x.StoreId, x.ShopId },
                        principalTable: "SourceShops",
                        principalColumns: new[] { "TenantId", "StoreId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SourcingAvailability_TenantId_StoreId_ShopId",
                table: "SourcingAvailability",
                columns: new[] { "TenantId", "StoreId", "ShopId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            SourceDowngradeGuard.Check(migrationBuilder);
            migrationBuilder.DropTable(
                name: "SourcingAvailability");
        }
    }
}
