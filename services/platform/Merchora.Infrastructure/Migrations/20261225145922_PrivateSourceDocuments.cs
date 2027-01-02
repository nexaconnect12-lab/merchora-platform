using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PrivateSourceDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SourceDocuments",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    StoreId = table.Column<Guid>(type: "uuid", nullable: false),
                    DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                    ShopId = table.Column<Guid>(type: "uuid", nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ObjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Digest = table.Column<byte[]>(type: "bytea", nullable: false),
                    Length = table.Column<int>(type: "integer", nullable: false),
                    Added = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Delivered = table.Column<bool>(type: "boolean", nullable: false),
                    Archived = table.Column<bool>(type: "boolean", nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourceDocuments", x => new { x.TenantId, x.StoreId, x.DraftId, x.ShopId, x.Id });
                    table.CheckConstraint("CK_SourceDocuments", "\"Length\" BETWEEN 12 AND 10000000 AND length(\"Digest\") = 32 AND \"Revision\" > 0 AND \"Kind\" IN ('receipt','supporting','authenticity') AND \"Type\" IN ('image/png','image/jpeg','image/webp','application/pdf')");
                    table.ForeignKey(
                        name: "FK_SourceDocuments_DraftSources_TenantId_StoreId_DraftId",
                        columns: x => new { x.TenantId, x.StoreId, x.DraftId },
                        principalTable: "DraftSources",
                        principalColumns: new[] { "TenantId", "StoreId", "DraftId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SourceDocuments_SourceShops_TenantId_StoreId_ShopId",
                        columns: x => new { x.TenantId, x.StoreId, x.ShopId },
                        principalTable: "SourceShops",
                        principalColumns: new[] { "TenantId", "StoreId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SourceDocuments_ObjectId",
                table: "SourceDocuments",
                column: "ObjectId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SourceDocuments_TenantId_StoreId_DraftId_ShopId_Digest",
                table: "SourceDocuments",
                columns: new[] { "TenantId", "StoreId", "DraftId", "ShopId", "Digest" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SourceDocuments_TenantId_StoreId_ShopId",
                table: "SourceDocuments",
                columns: new[] { "TenantId", "StoreId", "ShopId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            SourceDowngradeGuard.Check(migrationBuilder);
            migrationBuilder.DropTable(
                name: "SourceDocuments");
        }
    }
}
