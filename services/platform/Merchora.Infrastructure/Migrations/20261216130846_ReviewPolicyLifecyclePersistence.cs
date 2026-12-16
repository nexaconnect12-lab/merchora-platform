using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReviewPolicyLifecyclePersistence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ReviewLockMarker",
                table: "SellerProfiles",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ReviewOperations",
                columns: table => new
                {
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    ScopeId = table.Column<Guid>(type: "uuid", nullable: true),
                    TargetId = table.Column<Guid>(type: "uuid", nullable: false),
                    Issuer = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "C"),
                    Subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "C"),
                    BindingDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewOperations", x => x.OperationId);
                    table.UniqueConstraint("AK_ReviewOperations_OperationId_EventId", x => new { x.OperationId, x.EventId });
                    table.CheckConstraint("CK_ReviewOperation_Digest", "\"BindingDigest\" ~ '^[a-f0-9]{64}$'");
                    table.CheckConstraint("CK_ReviewOperation_Kind", "\"Kind\" BETWEEN 0 AND 3 AND \"Revision\" >= 0 AND ((\"Kind\" = 0 AND \"ScopeId\" IS NULL) OR (\"Kind\" > 0 AND \"ScopeId\" IS NOT NULL))");
                });

            migrationBuilder.CreateTable(
                name: "ReviewPolicies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ScopeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    Digest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Payload = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewPolicies", x => x.Id);
                    table.UniqueConstraint("AK_ReviewPolicies_Id_ScopeId", x => new { x.Id, x.ScopeId });
                    table.CheckConstraint("CK_ReviewPolicy_Digest", "\"Digest\" ~ '^[a-f0-9]{64}$'");
                    table.CheckConstraint("CK_ReviewPolicy_Version", "\"Version\" > 0");
                    table.CheckConstraint("CK_ReviewPolicyRow_Payload", "jsonb_typeof(\"Payload\") = 'object' AND octet_length(\"Payload\"::text) <= 32768");
                });

            migrationBuilder.CreateTable(
                name: "ReviewAudit",
                columns: table => new
                {
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Payload = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewAudit", x => x.EventId);
                    table.CheckConstraint("CK_ReviewAuditRow_Payload", "jsonb_typeof(\"Payload\") = 'object' AND octet_length(\"Payload\"::text) <= 32768");
                    table.ForeignKey(
                        name: "FK_ReviewAudit_ReviewOperations_OperationId_EventId",
                        columns: x => new { x.OperationId, x.EventId },
                        principalTable: "ReviewOperations",
                        principalColumns: new[] { "OperationId", "EventId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewScopes",
                columns: table => new
                {
                    ScopeId = table.Column<Guid>(type: "uuid", nullable: false),
                    PolicyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    State = table.Column<int>(type: "integer", nullable: false),
                    ValidFrom = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ValidUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LockMarker = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewScopes", x => x.ScopeId);
                    table.CheckConstraint("CK_ReviewScope_State", "\"Revision\" >= 0 AND \"State\" BETWEEN 0 AND 3 AND \"ValidFrom\" < \"ValidUntil\"");
                    table.ForeignKey(
                        name: "FK_ReviewScopes_ReviewPolicies_PolicyId_ScopeId",
                        columns: x => new { x.PolicyId, x.ScopeId },
                        principalTable: "ReviewPolicies",
                        principalColumns: new[] { "Id", "ScopeId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewCompletions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ScopeId = table.Column<Guid>(type: "uuid", nullable: false),
                    CaseId = table.Column<Guid>(type: "uuid", nullable: false),
                    SellerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Issuer = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "C"),
                    Subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "C"),
                    Payload = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewCompletions", x => x.Id);
                    table.CheckConstraint("CK_ReviewCompletionRow_Payload", "jsonb_typeof(\"Payload\") = 'object' AND octet_length(\"Payload\"::text) <= 32768");
                    table.ForeignKey(
                        name: "FK_ReviewCompletions_ReviewOperations_OperationId",
                        column: x => x.OperationId,
                        principalTable: "ReviewOperations",
                        principalColumn: "OperationId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewCompletions_ReviewScopes_ScopeId",
                        column: x => x.ScopeId,
                        principalTable: "ReviewScopes",
                        principalColumn: "ScopeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewCompletions_SellerVerificationCases_SellerId_CaseId",
                        columns: x => new { x.SellerId, x.CaseId },
                        principalTable: "SellerVerificationCases",
                        principalColumns: new[] { "SellerId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewEnrollments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ScopeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Issuer = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "C"),
                    Subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "C"),
                    Generation = table.Column<long>(type: "bigint", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    State = table.Column<int>(type: "integer", nullable: false),
                    Payload = table.Column<string>(type: "jsonb", nullable: false),
                    TargetGrantDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    LockMarker = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewEnrollments", x => x.Id);
                    table.CheckConstraint("CK_ReviewEnrollment_State", "\"Revision\" >= 0 AND \"Generation\" > 0 AND \"State\" BETWEEN 0 AND 6");
                    table.CheckConstraint("CK_ReviewEnrollmentRow_Payload", "jsonb_typeof(\"Payload\") = 'object' AND octet_length(\"Payload\"::text) <= 32768");
                    table.ForeignKey(
                        name: "FK_ReviewEnrollments_ReviewScopes_ScopeId",
                        column: x => x.ScopeId,
                        principalTable: "ReviewScopes",
                        principalColumn: "ScopeId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewInputs",
                columns: table => new
                {
                    CaseId = table.Column<Guid>(type: "uuid", nullable: false),
                    SellerId = table.Column<Guid>(type: "uuid", nullable: false),
                    ScopeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    Payload = table.Column<string>(type: "jsonb", nullable: false),
                    LockMarker = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewInputs", x => x.CaseId);
                    table.CheckConstraint("CK_ReviewInput_Revision", "\"Revision\" >= 0");
                    table.CheckConstraint("CK_ReviewInputRow_Payload", "jsonb_typeof(\"Payload\") = 'object' AND octet_length(\"Payload\"::text) <= 32768");
                    table.ForeignKey(
                        name: "FK_ReviewInputs_ReviewScopes_ScopeId",
                        column: x => x.ScopeId,
                        principalTable: "ReviewScopes",
                        principalColumn: "ScopeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewInputs_SellerVerificationCases_SellerId_CaseId",
                        columns: x => new { x.SellerId, x.CaseId },
                        principalTable: "SellerVerificationCases",
                        principalColumns: new[] { "SellerId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewAuthorities",
                columns: table => new
                {
                    ScopeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Issuer = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "C"),
                    Subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "C"),
                    EnrollmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Generation = table.Column<long>(type: "bigint", nullable: false),
                    LifecycleRevision = table.Column<long>(type: "bigint", nullable: false),
                    State = table.Column<int>(type: "integer", nullable: false),
                    Active = table.Column<bool>(type: "boolean", nullable: false),
                    GrantPayload = table.Column<string>(type: "jsonb", nullable: false),
                    LockMarker = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewAuthorities", x => new { x.ScopeId, x.Issuer, x.Subject });
                    table.CheckConstraint("CK_ReviewAuthority_State", "\"LifecycleRevision\" >= 0 AND \"Generation\" > 0 AND \"State\" BETWEEN 0 AND 6 AND (NOT \"Active\" OR \"State\" = 4)");
                    table.CheckConstraint("CK_ReviewAuthorityRow_GrantPayload", "jsonb_typeof(\"GrantPayload\") = 'object' AND octet_length(\"GrantPayload\"::text) <= 32768");
                    table.ForeignKey(
                        name: "FK_ReviewAuthorities_ReviewEnrollments_EnrollmentId",
                        column: x => x.EnrollmentId,
                        principalTable: "ReviewEnrollments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewAudit_OperationId",
                table: "ReviewAudit",
                column: "OperationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReviewAudit_OperationId_EventId",
                table: "ReviewAudit",
                columns: new[] { "OperationId", "EventId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewAuthorities_EnrollmentId",
                table: "ReviewAuthorities",
                column: "EnrollmentId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewCompletions_OperationId",
                table: "ReviewCompletions",
                column: "OperationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReviewCompletions_ScopeId",
                table: "ReviewCompletions",
                column: "ScopeId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewCompletions_SellerId_CaseId",
                table: "ReviewCompletions",
                columns: new[] { "SellerId", "CaseId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewEnrollments_ScopeId_Issuer_Subject_Generation",
                table: "ReviewEnrollments",
                columns: new[] { "ScopeId", "Issuer", "Subject", "Generation" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReviewInputs_ScopeId",
                table: "ReviewInputs",
                column: "ScopeId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewInputs_SellerId_CaseId",
                table: "ReviewInputs",
                columns: new[] { "SellerId", "CaseId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewOperations_EventId",
                table: "ReviewOperations",
                column: "EventId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReviewPolicies_ScopeId_Version",
                table: "ReviewPolicies",
                columns: new[] { "ScopeId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReviewScopes_PolicyId_ScopeId",
                table: "ReviewScopes",
                columns: new[] { "PolicyId", "ScopeId" });

            // Reserve historical and future legacy decision IDs without modifying their receipts/statuses.
            // Only this fixed trigger may use owner authority; app roles cannot execute the function or write authority data.
            migrationBuilder.Sql("""
                INSERT INTO "ReviewOperations" ("OperationId","Kind","ScopeId","TargetId","Issuer","Subject","BindingDigest","EventId","Revision","RecordedAt")
                SELECT "OperationId",0,NULL,"CaseId","ActorIssuer","ActorSubject",repeat('0',64),"Id","NextRevision","DecidedAt"
                FROM "SellerVerificationEvents";
                DO $install$
                DECLARE s text := current_schema();
                BEGIN
                  EXECUTE format($definition$
                    CREATE FUNCTION %I."ReserveReviewOperation"() RETURNS trigger
                    LANGUAGE plpgsql SECURITY DEFINER SET search_path=pg_catalog AS $body$
                    BEGIN
                      PERFORM pg_advisory_xact_lock(hashtextextended(NEW."OperationId"::text,0));
                      EXECUTE format('INSERT INTO %%I."ReviewOperations" ("OperationId","Kind","ScopeId","TargetId","Issuer","Subject","BindingDigest","EventId","Revision","RecordedAt") VALUES ($1,0,NULL,$2,$3,$4,$5,$6,$7,$8)',TG_TABLE_SCHEMA)
                      USING NEW."OperationId",NEW."CaseId",NEW."ActorIssuer",NEW."ActorSubject",repeat('0',64),NEW."Id",NEW."NextRevision",NEW."DecidedAt";
                      RETURN NEW;
                    END $body$
                  $definition$,s);
                  EXECUTE format('REVOKE ALL ON FUNCTION %I."ReserveReviewOperation"() FROM PUBLIC',s);
                  EXECUTE format('CREATE TRIGGER "ReserveReviewOperation" BEFORE INSERT ON %I."SellerVerificationEvents" FOR EACH ROW EXECUTE FUNCTION %I."ReserveReviewOperation"()',s,s);
                END $install$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $remove$
                DECLARE s text := current_schema();
                BEGIN
                  EXECUTE format('DROP TRIGGER "ReserveReviewOperation" ON %I."SellerVerificationEvents"',s);
                  EXECUTE format('DROP FUNCTION %I."ReserveReviewOperation"()',s);
                END $remove$;
                """);
            migrationBuilder.DropTable(
                name: "ReviewAudit");

            migrationBuilder.DropTable(
                name: "ReviewAuthorities");

            migrationBuilder.DropTable(
                name: "ReviewCompletions");

            migrationBuilder.DropTable(
                name: "ReviewInputs");

            migrationBuilder.DropTable(
                name: "ReviewEnrollments");

            migrationBuilder.DropTable(
                name: "ReviewOperations");

            migrationBuilder.DropTable(
                name: "ReviewScopes");

            migrationBuilder.DropTable(
                name: "ReviewPolicies");

            migrationBuilder.DropColumn(
                name: "ReviewLockMarker",
                table: "SellerProfiles");
        }
    }
}
