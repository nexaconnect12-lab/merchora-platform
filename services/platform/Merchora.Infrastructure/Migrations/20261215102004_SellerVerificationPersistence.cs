using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SellerVerificationPersistence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "VerificationRevision",
                table: "SellerProfiles",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "SellerVerificationCases",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LockMarker = table.Column<bool>(type: "boolean", nullable: false),
                    SellerId = table.Column<Guid>(type: "uuid", nullable: false),
                    SubmitterProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    Eligible = table.Column<bool>(type: "boolean", nullable: false),
                    ReviewCompleted = table.Column<bool>(type: "boolean", nullable: false),
                    ReviewedRevision = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SellerVerificationCases", x => x.Id);
                    table.UniqueConstraint("AK_SellerVerificationCases_SellerId_Id", x => new { x.SellerId, x.Id });
                    table.CheckConstraint("CK_VerificationCase_ReviewedRevision", "\"ReviewedRevision\" >= 0");
                    table.ForeignKey(
                        name: "FK_SellerVerificationCases_SellerProfiles_SellerId",
                        column: x => x.SellerId,
                        principalTable: "SellerProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SellerVerificationCases_UserProfiles_SubmitterProfileId",
                        column: x => x.SubmitterProfileId,
                        principalTable: "UserProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "VerificationReviewerConflicts",
                columns: table => new
                {
                    Issuer = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "C"),
                    Subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "C"),
                    LockMarker = table.Column<bool>(type: "boolean", nullable: false),
                    ReviewedByIssuer = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ReviewedBySubject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Active = table.Column<bool>(type: "boolean", nullable: false),
                    CoverageReviewed = table.Column<bool>(type: "boolean", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PublicProfileIds = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                    RelatedSellerIds = table.Column<Guid[]>(type: "uuid[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VerificationReviewerConflicts", x => new { x.Issuer, x.Subject });
                    table.CheckConstraint("CK_VerificationConflict_Revision", "\"Revision\" >= 0");
                });

            migrationBuilder.CreateTable(
                name: "VerificationReviewerGrants",
                columns: table => new
                {
                    Issuer = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "C"),
                    Subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "C"),
                    LockMarker = table.Column<bool>(type: "boolean", nullable: false),
                    Active = table.Column<bool>(type: "boolean", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    Permissions = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VerificationReviewerGrants", x => new { x.Issuer, x.Subject });
                    table.CheckConstraint("CK_VerificationGrant_Permissions", "\"Permissions\" BETWEEN 0 AND 15");
                    table.CheckConstraint("CK_VerificationGrant_Revision", "\"Revision\" >= 0");
                });

            migrationBuilder.CreateTable(
                name: "SellerVerificationEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorIssuer = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "C"),
                    ActorSubject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "C"),
                    SellerId = table.Column<Guid>(type: "uuid", nullable: false),
                    CaseId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    Command = table.Column<int>(type: "integer", nullable: false),
                    ReasonCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    PreviousStatus = table.Column<int>(type: "integer", nullable: false),
                    NextStatus = table.Column<int>(type: "integer", nullable: false),
                    ExpectedRevision = table.Column<long>(type: "bigint", nullable: false),
                    NextRevision = table.Column<long>(type: "bigint", nullable: false),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    AuthenticatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Assurance = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    GrantRevision = table.Column<long>(type: "bigint", nullable: false),
                    ConflictDeclarationRevision = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SellerVerificationEvents", x => x.Id);
                    table.CheckConstraint("CK_VerificationEvent_Reason", "\"ReasonCode\" ~ '^[a-z][a-z0-9_]{0,63}$'");
                    table.CheckConstraint("CK_VerificationEvent_Revision", "\"ExpectedRevision\" >= 0 AND \"ExpectedRevision\" < 9223372036854775807 AND \"NextRevision\" = \"ExpectedRevision\" + 1 AND \"GrantRevision\" >= 0 AND \"ConflictDeclarationRevision\" >= 0");
                    table.CheckConstraint("CK_VerificationEvent_Transition", "(\"PreviousStatus\" = 0 AND \"Command\" = 0 AND \"NextStatus\" = 1) OR (\"PreviousStatus\" = 0 AND \"Command\" = 1 AND \"NextStatus\" = 2) OR (\"PreviousStatus\" = 1 AND \"Command\" = 2 AND \"NextStatus\" = 3) OR (\"PreviousStatus\" IN (2,3) AND \"Command\" = 3 AND \"NextStatus\" = 0)");
                    table.ForeignKey(
                        name: "FK_SellerVerificationEvents_SellerVerificationCases_SellerId_C~",
                        columns: x => new { x.SellerId, x.CaseId },
                        principalTable: "SellerVerificationCases",
                        principalColumns: new[] { "SellerId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SellerVerificationEvents_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_SellerProfiles_VerificationRevision",
                table: "SellerProfiles",
                sql: "\"VerificationRevision\" >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_SellerVerificationCases_SellerId",
                table: "SellerVerificationCases",
                column: "SellerId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SellerVerificationCases_SubmitterProfileId",
                table: "SellerVerificationCases",
                column: "SubmitterProfileId");

            migrationBuilder.CreateIndex(
                name: "IX_SellerVerificationEvents_OperationId",
                table: "SellerVerificationEvents",
                column: "OperationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SellerVerificationEvents_SellerId_CaseId",
                table: "SellerVerificationEvents",
                columns: new[] { "SellerId", "CaseId" });

            migrationBuilder.CreateIndex(
                name: "IX_SellerVerificationEvents_SellerId_NextRevision",
                table: "SellerVerificationEvents",
                columns: new[] { "SellerId", "NextRevision" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SellerVerificationEvents_TenantId",
                table: "SellerVerificationEvents",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SellerVerificationEvents");

            migrationBuilder.DropTable(
                name: "VerificationReviewerConflicts");

            migrationBuilder.DropTable(
                name: "VerificationReviewerGrants");

            migrationBuilder.DropTable(
                name: "SellerVerificationCases");

            migrationBuilder.DropCheckConstraint(
                name: "CK_SellerProfiles_VerificationRevision",
                table: "SellerProfiles");

            migrationBuilder.DropColumn(
                name: "VerificationRevision",
                table: "SellerProfiles");
        }
    }
}
