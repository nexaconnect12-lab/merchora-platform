using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReviewV2ReferenceReceipts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ReviewV2CompletionReceipts",
                columns: table => new
                {
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    ScopeId = table.Column<Guid>(type: "uuid", nullable: false),
                    SellerId = table.Column<Guid>(type: "uuid", nullable: false),
                    CaseId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompletionId = table.Column<Guid>(type: "uuid", nullable: false),
                    InputRevision = table.Column<long>(type: "bigint", nullable: false),
                    ContractVersion = table.Column<int>(type: "integer", nullable: false),
                    CommandFormat = table.Column<int>(type: "integer", nullable: false),
                    AuthorityFormat = table.Column<int>(type: "integer", nullable: false),
                    CommandDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    AuthorityContextDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ProspectiveGrantDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewV2CompletionReceipts", x => x.OperationId);
                    table.CheckConstraint("CK_ReviewV2Receipt_AuthorityContextDigest", "\"AuthorityContextDigest\" ~ '^[a-f0-9]{64}$'");
                    table.CheckConstraint("CK_ReviewV2Receipt_CommandDigest", "\"CommandDigest\" ~ '^[a-f0-9]{64}$'");
                    table.CheckConstraint("CK_ReviewV2Receipt_Format", "\"ContractVersion\" = 2 AND \"CommandFormat\" = 1 AND \"AuthorityFormat\" = 1 AND \"InputRevision\" >= 0");
                    table.CheckConstraint("CK_ReviewV2Receipt_ProspectiveGrantDigest", "\"ProspectiveGrantDigest\" ~ '^[a-f0-9]{64}$'");
                    table.ForeignKey(
                        name: "FK_ReviewV2CompletionReceipts_ReviewAudit_EventId",
                        column: x => x.EventId,
                        principalTable: "ReviewAudit",
                        principalColumn: "EventId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewV2CompletionReceipts_ReviewCompletions_CompletionId",
                        column: x => x.CompletionId,
                        principalTable: "ReviewCompletions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewV2CompletionReceipts_ReviewOperations_OperationId_Eve~",
                        columns: x => new { x.OperationId, x.EventId },
                        principalTable: "ReviewOperations",
                        principalColumns: new[] { "OperationId", "EventId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewV2CompletionReceipts_ReviewScopes_ScopeId",
                        column: x => x.ScopeId,
                        principalTable: "ReviewScopes",
                        principalColumn: "ScopeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewV2CompletionReceipts_SellerVerificationCases_SellerId~",
                        columns: x => new { x.SellerId, x.CaseId },
                        principalTable: "SellerVerificationCases",
                        principalColumns: new[] { "SellerId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewV2References",
                columns: table => new
                {
                    ReferenceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ScopeId = table.Column<Guid>(type: "uuid", nullable: false),
                    SellerId = table.Column<Guid>(type: "uuid", nullable: false),
                    CaseId = table.Column<Guid>(type: "uuid", nullable: false),
                    InputRevision = table.Column<long>(type: "bigint", nullable: false),
                    CriterionCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, collation: "C"),
                    EvidenceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ObjectVersion = table.Column<Guid>(type: "uuid", nullable: false),
                    EvidenceDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewV2References", x => x.ReferenceId);
                    table.CheckConstraint("CK_ReviewV2Reference_Syntax", "\"CriterionCode\" ~ '^[a-z][a-z0-9_]{0,63}$' AND \"EvidenceDigest\" ~ '^[a-f0-9]{64}$'");
                    table.CheckConstraint("CK_ReviewV2Reference_Values", "\"InputRevision\" >= 0 AND \"ReferenceId\" <> '00000000-0000-0000-0000-000000000000' AND \"EvidenceId\" <> '00000000-0000-0000-0000-000000000000' AND \"ObjectVersion\" <> '00000000-0000-0000-0000-000000000000'");
                    table.ForeignKey(
                        name: "FK_ReviewV2References_ReviewScopes_ScopeId",
                        column: x => x.ScopeId,
                        principalTable: "ReviewScopes",
                        principalColumn: "ScopeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewV2References_SellerVerificationCases_SellerId_CaseId",
                        columns: x => new { x.SellerId, x.CaseId },
                        principalTable: "SellerVerificationCases",
                        principalColumns: new[] { "SellerId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2CompletionReceipts_CompletionId",
                table: "ReviewV2CompletionReceipts",
                column: "CompletionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2CompletionReceipts_EventId",
                table: "ReviewV2CompletionReceipts",
                column: "EventId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2CompletionReceipts_OperationId_EventId",
                table: "ReviewV2CompletionReceipts",
                columns: new[] { "OperationId", "EventId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2CompletionReceipts_ScopeId",
                table: "ReviewV2CompletionReceipts",
                column: "ScopeId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2CompletionReceipts_SellerId_CaseId",
                table: "ReviewV2CompletionReceipts",
                columns: new[] { "SellerId", "CaseId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2References_ScopeId_CaseId_InputRevision_CriterionCo~",
                table: "ReviewV2References",
                columns: new[] { "ScopeId", "CaseId", "InputRevision", "CriterionCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2References_ScopeId_CaseId_InputRevision_EvidenceId",
                table: "ReviewV2References",
                columns: new[] { "ScopeId", "CaseId", "InputRevision", "EvidenceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2References_SellerId_CaseId",
                table: "ReviewV2References",
                columns: new[] { "SellerId", "CaseId" });

            migrationBuilder.Sql("""
                CREATE FUNCTION "ValidateReviewV2Receipt"() RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path=pg_catalog AS $$
                DECLARE valid boolean;
                BEGIN
                    EXECUTE format('SELECT EXISTS(SELECT 1 FROM %I."ReviewOperations" o JOIN %I."ReviewCompletions" c ON c."OperationId"=o."OperationId"
                        WHERE o."OperationId"=$1 AND o."EventId"=$2 AND o."Kind"=1 AND o."ScopeId"=$3 AND o."TargetId"=$4
                        AND o."Revision"=$5 AND o."BindingDigest"=$6 AND c."Id"=$7 AND c."SellerId"=$8 AND c."CaseId"=$4 AND c."ScopeId"=$3
                        AND c."Issuer"=o."Issuer" AND c."Subject"=o."Subject")', TG_TABLE_SCHEMA, TG_TABLE_SCHEMA)
                        INTO valid USING NEW."OperationId", NEW."EventId", NEW."ScopeId", NEW."CaseId", NEW."InputRevision", NEW."CommandDigest", NEW."CompletionId", NEW."SellerId";
                    IF NOT valid THEN RAISE EXCEPTION 'Invalid v2 receipt binding' USING ERRCODE='23514'; END IF;
                    RETURN NEW;
                END $$;
                REVOKE ALL ON FUNCTION "ValidateReviewV2Receipt"() FROM PUBLIC;
                CREATE TRIGGER "ValidateReviewV2Receipt" BEFORE INSERT ON "ReviewV2CompletionReceipts" FOR EACH ROW EXECUTE FUNCTION "ValidateReviewV2Receipt"();
                CREATE FUNCTION "ImmutableReviewV2Projection"() RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path=pg_catalog AS $$
                BEGIN RAISE EXCEPTION 'Immutable v2 projection' USING ERRCODE='23514'; END $$;
                REVOKE ALL ON FUNCTION "ImmutableReviewV2Projection"() FROM PUBLIC;
                CREATE TRIGGER "ImmutableReviewV2Reference" BEFORE UPDATE OR DELETE ON "ReviewV2References" FOR EACH ROW EXECUTE FUNCTION "ImmutableReviewV2Projection"();
                CREATE TRIGGER "ImmutableReviewV2Receipt" BEFORE UPDATE OR DELETE ON "ReviewV2CompletionReceipts" FOR EACH ROW EXECUTE FUNCTION "ImmutableReviewV2Projection"();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM "ReviewV2References") OR EXISTS (SELECT 1 FROM "ReviewV2CompletionReceipts") THEN
                        RAISE EXCEPTION 'Populated v2 history requires a separately reviewed retention plan' USING ERRCODE='23514';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropTable(
                name: "ReviewV2CompletionReceipts");

            migrationBuilder.DropTable(
                name: "ReviewV2References");
            migrationBuilder.Sql("DROP FUNCTION \"ValidateReviewV2Receipt\"(); DROP FUNCTION \"ImmutableReviewV2Projection\"();");
        }
    }
}
