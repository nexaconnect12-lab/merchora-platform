using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PhotoApprovals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PhotoApprovals",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    StoreId = table.Column<Guid>(type: "uuid", nullable: false),
                    DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    Head = table.Column<int>(type: "integer", nullable: false),
                    Operation = table.Column<Guid>(type: "uuid", nullable: false),
                    ProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    ApprovedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Digest = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PhotoApprovals", x => new { x.TenantId, x.StoreId, x.DraftId, x.Number });
                    table.CheckConstraint("CK_PhotoApproval", " \"Number\" BETWEEN 1 AND \"Head\" AND \"Head\" <= 50 AND \"Revision\" > 0 AND length(\"Digest\") = 32 ");
                    table.ForeignKey(
                        name: "FK_PhotoApprovals_PhotoVersions_TenantId_StoreId_DraftId_Number",
                        columns: x => new { x.TenantId, x.StoreId, x.DraftId, x.Number },
                        principalTable: "PhotoVersions",
                        principalColumns: new[] { "TenantId", "StoreId", "DraftId", "Number" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PhotoApprovals_TenantId_StoreId_DraftId_Operation",
                table: "PhotoApprovals",
                columns: new[] { "TenantId", "StoreId", "DraftId", "Operation" },
                unique: true);
            migrationBuilder.Sql("""
                CREATE TRIGGER immutable_photo_approvals BEFORE UPDATE OR DELETE OR TRUNCATE ON "PhotoApprovals"
                    FOR EACH STATEMENT EXECUTE FUNCTION reject_photo_version_change();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            SourceDowngradeGuard.Check(migrationBuilder);
            migrationBuilder.Sql("""
                LOCK TABLE "PhotoApprovals" IN ACCESS EXCLUSIVE MODE;
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM "PhotoApprovals") THEN
                        RAISE EXCEPTION 'Cannot drop stored photo approvals';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropTable(
                name: "PhotoApprovals");
        }
    }
}
