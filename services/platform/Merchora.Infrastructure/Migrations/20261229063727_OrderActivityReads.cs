using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class OrderActivityReads : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OrderActivityReads",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    StoreId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    Recipient = table.Column<Guid>(type: "uuid", nullable: false),
                    Seller = table.Column<bool>(type: "boolean", nullable: false),
                    Through = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderActivityReads", x => new { x.TenantId, x.StoreId, x.OrderId, x.Recipient, x.Seller });
                    table.ForeignKey(
                        name: "FK_OrderActivityReads_PreviewOrders_TenantId_StoreId_OrderId",
                        columns: x => new { x.TenantId, x.StoreId, x.OrderId },
                        principalTable: "PreviewOrders",
                        principalColumns: new[] { "TenantId", "StoreId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            SourceDowngradeGuard.Check(migrationBuilder);
            migrationBuilder.DropTable(
                name: "OrderActivityReads");
        }
    }
}
