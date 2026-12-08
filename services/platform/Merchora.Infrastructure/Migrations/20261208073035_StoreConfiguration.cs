using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class StoreConfiguration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StoreConfigurations",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    StoreId = table.Column<Guid>(type: "uuid", nullable: false),
                    Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    BusinessCountry = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    DefaultCurrency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    PreferredLanguage = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    DeliveryPolicy = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    ReturnPolicy = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    CancellationPolicy = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StoreConfigurations", x => new { x.TenantId, x.StoreId });
                    table.CheckConstraint("CK_StoreConfigurations_Country", "\"BusinessCountry\" IN ('SG','MY','TH','ID','PH','VN','AU','GB','JP','US','CN','HK')");
                    table.CheckConstraint("CK_StoreConfigurations_Currency", "\"DefaultCurrency\" IN ('SGD','MYR','THB','IDR','PHP','VND','AUD','GBP','JPY','USD','EUR','CNY','HKD')");
                    table.CheckConstraint("CK_StoreConfigurations_Language", "\"PreferredLanguage\" IN ('en','ms','th','id','fil','vi','zh','ja')");
                    table.CheckConstraint("CK_StoreConfigurations_Revision", "\"Revision\" > 0");
                    table.ForeignKey(
                        name: "FK_StoreConfigurations_Stores_TenantId_StoreId",
                        columns: x => new { x.TenantId, x.StoreId },
                        principalTable: "Stores",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StoreConfigurations");
        }
    }
}
