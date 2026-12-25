using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReviewV2DecisionIntegration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE \"ReviewCompletions\" ADD COLUMN \"LockMarker\" boolean NOT NULL DEFAULT false;");
            migrationBuilder.DropCheckConstraint(
                name: "CK_ReviewOperation_Kind",
                table: "ReviewOperations");

            migrationBuilder.CreateTable(
                name: "ReviewV2DecisionGrants",
                columns: table => new
                {
                    ScopeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Issuer = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "C"),
                    Subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "C"),
                    EnrollmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Generation = table.Column<long>(type: "bigint", nullable: false),
                    GrantRevision = table.Column<long>(type: "bigint", nullable: false),
                    Permissions = table.Column<int>(type: "integer", nullable: false),
                    LockMarker = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewV2DecisionGrants", x => new { x.ScopeId, x.Issuer, x.Subject });
                    table.CheckConstraint("CK_ReviewV2DecisionGrant_Values", "\"Permissions\" BETWEEN 0 AND 3 AND \"Generation\" > 0 AND \"GrantRevision\" >= 0");
                    table.ForeignKey(
                        name: "FK_ReviewV2DecisionGrants_ReviewAuthorities_ScopeId_Issuer_Sub~",
                        columns: x => new { x.ScopeId, x.Issuer, x.Subject },
                        principalTable: "ReviewAuthorities",
                        principalColumns: new[] { "ScopeId", "Issuer", "Subject" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewV2DecisionReceipts",
                columns: table => new
                {
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    ScopeId = table.Column<Guid>(type: "uuid", nullable: false),
                    SellerId = table.Column<Guid>(type: "uuid", nullable: false),
                    CaseId = table.Column<Guid>(type: "uuid", nullable: false),
                    CompletionId = table.Column<Guid>(type: "uuid", nullable: true),
                    ExpectedRevision = table.Column<long>(type: "bigint", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    Command = table.Column<int>(type: "integer", nullable: false),
                    ReasonCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    PreviousStatus = table.Column<int>(type: "integer", nullable: false),
                    NextStatus = table.Column<int>(type: "integer", nullable: false),
                    CommandDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    AuthorityDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ContractVersion = table.Column<int>(type: "integer", nullable: false),
                    CommandFormat = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewV2DecisionReceipts", x => x.OperationId);
                    table.CheckConstraint("CK_ReviewV2Decision_AuthorityDigest", "\"AuthorityDigest\" ~ '^[a-f0-9]{64}$'");
                    table.CheckConstraint("CK_ReviewV2Decision_CommandDigest", "\"CommandDigest\" ~ '^[a-f0-9]{64}$'");
                    table.CheckConstraint("CK_ReviewV2DecisionReceipt_Values", "\"ContractVersion\"=2 AND \"CommandFormat\"=1 AND \"ExpectedRevision\">=0 AND \"Revision\">0 AND \"Revision\"-1=\"ExpectedRevision\" AND \"Command\" BETWEEN 0 AND 3 AND \"PreviousStatus\" BETWEEN 0 AND 3 AND \"NextStatus\" BETWEEN 0 AND 3");
                    table.ForeignKey(
                        name: "FK_ReviewV2DecisionReceipts_ReviewAudit_EventId",
                        column: x => x.EventId,
                        principalTable: "ReviewAudit",
                        principalColumn: "EventId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewV2DecisionReceipts_ReviewCompletions_CompletionId",
                        column: x => x.CompletionId,
                        principalTable: "ReviewCompletions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewV2DecisionReceipts_ReviewOperations_OperationId_Event~",
                        columns: x => new { x.OperationId, x.EventId },
                        principalTable: "ReviewOperations",
                        principalColumns: new[] { "OperationId", "EventId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewV2DecisionReceipts_ReviewScopes_ScopeId",
                        column: x => x.ScopeId,
                        principalTable: "ReviewScopes",
                        principalColumn: "ScopeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewV2DecisionReceipts_SellerVerificationCases_SellerId_C~",
                        columns: x => new { x.SellerId, x.CaseId },
                        principalTable: "SellerVerificationCases",
                        principalColumns: new[] { "SellerId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewV2ManagedCases",
                columns: table => new
                {
                    SellerId = table.Column<Guid>(type: "uuid", nullable: false),
                    CaseId = table.Column<Guid>(type: "uuid", nullable: false),
                    ScopeId = table.Column<Guid>(type: "uuid", nullable: false),
                    CutoverId = table.Column<Guid>(type: "uuid", nullable: false),
                    LegacyRevision = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewV2ManagedCases", x => x.SellerId);
                    table.CheckConstraint("CK_ReviewV2Managed_Values", "\"LegacyRevision\" >= 0 AND \"CutoverId\" <> '00000000-0000-0000-0000-000000000000'");
                    table.ForeignKey(
                        name: "FK_ReviewV2ManagedCases_ReviewScopes_ScopeId",
                        column: x => x.ScopeId,
                        principalTable: "ReviewScopes",
                        principalColumn: "ScopeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewV2ManagedCases_SellerVerificationCases_SellerId_CaseId",
                        columns: x => new { x.SellerId, x.CaseId },
                        principalTable: "SellerVerificationCases",
                        principalColumns: new[] { "SellerId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ReviewOperation_Kind",
                table: "ReviewOperations",
                sql: "\"Kind\" BETWEEN 0 AND 4 AND \"Revision\" >= 0 AND ((\"Kind\" = 0 AND \"ScopeId\" IS NULL) OR (\"Kind\" > 0 AND \"ScopeId\" IS NOT NULL))");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2DecisionReceipts_CompletionId",
                table: "ReviewV2DecisionReceipts",
                column: "CompletionId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2DecisionReceipts_EventId",
                table: "ReviewV2DecisionReceipts",
                column: "EventId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2DecisionReceipts_OperationId_EventId",
                table: "ReviewV2DecisionReceipts",
                columns: new[] { "OperationId", "EventId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2DecisionReceipts_ScopeId",
                table: "ReviewV2DecisionReceipts",
                column: "ScopeId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2DecisionReceipts_SellerId_CaseId",
                table: "ReviewV2DecisionReceipts",
                columns: new[] { "SellerId", "CaseId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2ManagedCases_CaseId",
                table: "ReviewV2ManagedCases",
                column: "CaseId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2ManagedCases_ScopeId",
                table: "ReviewV2ManagedCases",
                column: "ScopeId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2ManagedCases_SellerId_CaseId",
                table: "ReviewV2ManagedCases",
                columns: new[] { "SellerId", "CaseId" });
            migrationBuilder.CreateIndex(name: "IX_ReviewV2DecisionReceipts_SellerId_Revision", table: "ReviewV2DecisionReceipts", columns: new[] { "SellerId", "Revision" }, unique: true);
            migrationBuilder.Sql("""
                CREATE FUNCTION "GuardReviewV2Cutover"() RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path=pg_catalog AS $$
                DECLARE revision bigint; total bigint; last_revision bigint; status integer; last_status integer; valid boolean;
                BEGIN
                    EXECUTE format('SELECT "VerificationRevision","VerificationStatus" FROM %I."SellerProfiles" WHERE "Id"=$1 FOR UPDATE',TG_TABLE_SCHEMA) INTO revision,status USING NEW."SellerId";
                    EXECUTE format('SELECT count(*),COALESCE(max("NextRevision"),0) FROM %I."SellerVerificationEvents" WHERE "SellerId"=$1',TG_TABLE_SCHEMA) INTO total,last_revision USING NEW."SellerId";
                    IF revision IS NULL OR revision<>NEW."LegacyRevision" OR total<>revision OR last_revision<>revision THEN
                        RAISE EXCEPTION 'Unreconciled legacy history' USING ERRCODE='23514'; END IF;
                    EXECUTE format('SELECT COALESCE(bool_and("PreviousStatus"=COALESCE(previous_next,0) AND "CaseId"=$2),true) FROM
                        (SELECT "PreviousStatus","CaseId",lag("NextStatus") OVER(ORDER BY "NextRevision") previous_next FROM %I."SellerVerificationEvents" WHERE "SellerId"=$1) chain',TG_TABLE_SCHEMA)
                        INTO valid USING NEW."SellerId",NEW."CaseId";
                    EXECUTE format('SELECT "NextStatus" FROM %I."SellerVerificationEvents" WHERE "SellerId"=$1 ORDER BY "NextRevision" DESC LIMIT 1',TG_TABLE_SCHEMA) INTO last_status USING NEW."SellerId";
                    IF NOT valid OR status<>COALESCE(last_status,0) THEN RAISE EXCEPTION 'Inconsistent legacy states' USING ERRCODE='23514'; END IF;
                    RETURN NEW;
                END $$;
                REVOKE ALL ON FUNCTION "GuardReviewV2Cutover"() FROM PUBLIC;
                CREATE TRIGGER "GuardReviewV2Cutover" BEFORE INSERT ON "ReviewV2ManagedCases" FOR EACH ROW EXECUTE FUNCTION "GuardReviewV2Cutover"();
                CREATE TRIGGER "ImmutableReviewV2Managed" BEFORE UPDATE OR DELETE ON "ReviewV2ManagedCases" FOR EACH ROW EXECUTE FUNCTION "ImmutableReviewV2Projection"();
                CREATE TRIGGER "ImmutableReviewV2Decision" BEFORE UPDATE OR DELETE ON "ReviewV2DecisionReceipts" FOR EACH ROW EXECUTE FUNCTION "ImmutableReviewV2Projection"();
                CREATE FUNCTION "FenceLegacyReviewEvent"() RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path=pg_catalog AS $$
                DECLARE managed boolean;
                BEGIN
                    EXECUTE format('SELECT EXISTS(SELECT 1 FROM %I."ReviewV2ManagedCases" WHERE "SellerId"=$1)',TG_TABLE_SCHEMA) INTO managed USING NEW."SellerId";
                    IF managed THEN RAISE EXCEPTION 'Managed review requires v2 authority' USING ERRCODE='23514'; END IF;
                    RETURN NEW;
                END $$;
                REVOKE ALL ON FUNCTION "FenceLegacyReviewEvent"() FROM PUBLIC;
                CREATE TRIGGER "FenceLegacyReviewEvent" BEFORE INSERT ON "SellerVerificationEvents" FOR EACH ROW EXECUTE FUNCTION "FenceLegacyReviewEvent"();
                CREATE FUNCTION "ValidateReviewV2Decision"() RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path=pg_catalog AS $$
                DECLARE valid boolean;
                BEGIN
                    EXECUTE format('SELECT EXISTS(SELECT 1 FROM %I."ReviewOperations" o JOIN %I."SellerProfiles" s ON s."Id"=$1
                        JOIN %I."ReviewV2ManagedCases" m ON m."SellerId"=s."Id" AND m."CaseId"=$2 AND m."ScopeId"=$3
                        WHERE o."OperationId"=$4 AND o."EventId"=$5 AND o."Kind"=4 AND o."ScopeId"=$3 AND o."TargetId"=$2
                        AND o."Revision"=$6 AND o."BindingDigest"=$7 AND s."VerificationRevision"=$6 AND s."VerificationStatus"=$8)',TG_TABLE_SCHEMA,TG_TABLE_SCHEMA,TG_TABLE_SCHEMA)
                        INTO valid USING NEW."SellerId",NEW."CaseId",NEW."ScopeId",NEW."OperationId",NEW."EventId",NEW."Revision",NEW."CommandDigest",NEW."NextStatus";
                    IF NOT valid OR NEW."ReasonCode" !~ '^[a-z][a-z0-9_]{0,63}$' OR NOT (
                        (NEW."Command"=0 AND NEW."PreviousStatus"=0 AND NEW."NextStatus"=1 AND NEW."CompletionId" IS NOT NULL) OR
                        (NEW."Command"=1 AND NEW."PreviousStatus"=0 AND NEW."NextStatus"=2 AND NEW."CompletionId" IS NULL) OR
                        (NEW."Command"=2 AND NEW."PreviousStatus"=1 AND NEW."NextStatus"=3 AND NEW."CompletionId" IS NULL) OR
                        (NEW."Command"=3 AND NEW."PreviousStatus" IN (2,3) AND NEW."NextStatus"=0 AND NEW."CompletionId" IS NULL)) THEN
                        RAISE EXCEPTION 'Invalid decision binding' USING ERRCODE='23514'; END IF;
                    RETURN NEW;
                END $$;
                REVOKE ALL ON FUNCTION "ValidateReviewV2Decision"() FROM PUBLIC;
                CREATE TRIGGER "ValidateReviewV2Decision" BEFORE INSERT ON "ReviewV2DecisionReceipts" FOR EACH ROW EXECUTE FUNCTION "ValidateReviewV2Decision"();
                CREATE FUNCTION "RequireReviewV2Decision"() RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path=pg_catalog AS $$
                DECLARE managed boolean; valid boolean;
                BEGIN
                    IF NEW."VerificationStatus"=OLD."VerificationStatus" AND NEW."VerificationRevision"=OLD."VerificationRevision" THEN RETURN NEW; END IF;
                    EXECUTE format('SELECT EXISTS(SELECT 1 FROM %I."ReviewV2ManagedCases" WHERE "SellerId"=$1)',TG_TABLE_SCHEMA) INTO managed USING NEW."Id";
                    IF NOT managed THEN RETURN NEW; END IF;
                    EXECUTE format('SELECT EXISTS(SELECT 1 FROM %I."ReviewV2DecisionReceipts" WHERE "SellerId"=$1 AND "ExpectedRevision"=$2 AND "Revision"=$3 AND "PreviousStatus"=$4 AND "NextStatus"=$5)',TG_TABLE_SCHEMA)
                        INTO valid USING NEW."Id",OLD."VerificationRevision",NEW."VerificationRevision",OLD."VerificationStatus",NEW."VerificationStatus";
                    IF NOT valid THEN RAISE EXCEPTION 'Missing atomic decision' USING ERRCODE='23514'; END IF;
                    RETURN NEW;
                END $$;
                REVOKE ALL ON FUNCTION "RequireReviewV2Decision"() FROM PUBLIC;
                CREATE CONSTRAINT TRIGGER "RequireReviewV2Decision" AFTER UPDATE ON "SellerProfiles" DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION "RequireReviewV2Decision"();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN IF EXISTS(SELECT 1 FROM "ReviewV2ManagedCases") OR EXISTS(SELECT 1 FROM "ReviewV2DecisionReceipts") OR EXISTS(SELECT 1 FROM "ReviewV2DecisionGrants") THEN
                    RAISE EXCEPTION 'Managed review history requires reviewed retention' USING ERRCODE='23514'; END IF; END $$;
                DROP TRIGGER "RequireReviewV2Decision" ON "SellerProfiles";
                DROP TRIGGER "FenceLegacyReviewEvent" ON "SellerVerificationEvents";
                DROP FUNCTION "RequireReviewV2Decision"(); DROP FUNCTION "FenceLegacyReviewEvent"();
                """);
            migrationBuilder.DropTable(
                name: "ReviewV2DecisionGrants");

            migrationBuilder.DropTable(
                name: "ReviewV2DecisionReceipts");

            migrationBuilder.DropTable(
                name: "ReviewV2ManagedCases");
            migrationBuilder.Sql("DROP FUNCTION \"ValidateReviewV2Decision\"(); DROP FUNCTION \"GuardReviewV2Cutover\"();");
            migrationBuilder.Sql("ALTER TABLE \"ReviewCompletions\" DROP COLUMN \"LockMarker\";");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ReviewOperation_Kind",
                table: "ReviewOperations");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ReviewOperation_Kind",
                table: "ReviewOperations",
                sql: "\"Kind\" BETWEEN 0 AND 3 AND \"Revision\" >= 0 AND ((\"Kind\" = 0 AND \"ScopeId\" IS NULL) OR (\"Kind\" > 0 AND \"ScopeId\" IS NOT NULL))");
        }
    }
}
