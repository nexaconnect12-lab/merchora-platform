using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SourceBoundDecisionReceipts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ActorAdmissionId",
                table: "ReviewV2DecisionReceipts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompleterAdmissionId",
                table: "ReviewV2DecisionReceipts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceBindingCiphertext",
                table: "ReviewV2DecisionReceipts",
                type: "character varying(24000)",
                maxLength: 24000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SourceFormat",
                table: "ReviewV2DecisionReceipts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2DecisionReceipts_ActorAdmissionId",
                table: "ReviewV2DecisionReceipts",
                column: "ActorAdmissionId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2DecisionReceipts_CompleterAdmissionId",
                table: "ReviewV2DecisionReceipts",
                column: "CompleterAdmissionId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_DecisionSourceBinding",
                table: "ReviewV2DecisionReceipts",
                sql: "(\"SourceFormat\"=0 AND \"ActorAdmissionId\" IS NULL AND \"CompleterAdmissionId\" IS NULL AND \"SourceBindingCiphertext\" IS NULL) OR (\"SourceFormat\"=1 AND \"ActorAdmissionId\" IS NOT NULL AND \"SourceBindingCiphertext\" IS NOT NULL AND length(\"SourceBindingCiphertext\") BETWEEN 40 AND 24000 AND ((\"CompletionId\" IS NULL AND \"CompleterAdmissionId\" IS NULL) OR (\"CompletionId\" IS NOT NULL AND \"CompleterAdmissionId\" IS NOT NULL)))");

            migrationBuilder.AddForeignKey(
                name: "FK_ReviewV2DecisionReceipts_SourceAdmissions_ActorAdmissionId",
                table: "ReviewV2DecisionReceipts",
                column: "ActorAdmissionId",
                principalTable: "SourceAdmissions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ReviewV2DecisionReceipts_SourceAdmissions_CompleterAdmissio~",
                table: "ReviewV2DecisionReceipts",
                column: "CompleterAdmissionId",
                principalTable: "SourceAdmissions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
            migrationBuilder.Sql("""
                CREATE FUNCTION "RequireSourceDecision"() RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path=pg_catalog AS $$
                DECLARE valid boolean;
                BEGIN
                  IF NEW."Kind"=4 AND current_user='review_manageddecision_'||substring(TG_TABLE_SCHEMA from '^review_it_([a-f0-9]{32})$') THEN
                    EXECUTE format('SELECT EXISTS(SELECT 1 FROM %I."ReviewV2DecisionReceipts" WHERE "OperationId"=$1 AND "SourceFormat"=1)',TG_TABLE_SCHEMA) INTO valid USING NEW."OperationId";
                    IF NOT valid THEN RAISE EXCEPTION 'Source-bound decision receipt required' USING ERRCODE='23514'; END IF;
                  END IF;
                  RETURN NEW;
                END $$;
                REVOKE ALL ON FUNCTION "RequireSourceDecision"() FROM PUBLIC;
                CREATE CONSTRAINT TRIGGER "RequireSourceDecision" AFTER INSERT ON "ReviewOperations" DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION "RequireSourceDecision"();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // EF may commit each Down independently. Refuse before dropping any staged protection.
            migrationBuilder.Sql("""
                DO $stage$ BEGIN
                  IF EXISTS (SELECT 1 FROM "SourceManagedScopes") OR
                     COALESCE(obj_description(current_schema()::regnamespace, 'pg_namespace'), '') LIKE 'merchora-source-quarantine/1/%'
                  THEN RAISE EXCEPTION 'Staged source downgrade refused' USING ERRCODE='23514'; END IF;
                END $stage$;
                """);
            migrationBuilder.Sql("""
                DO $$ BEGIN IF EXISTS(SELECT 1 FROM "ReviewV2DecisionReceipts" WHERE "SourceFormat"<>0) THEN RAISE EXCEPTION 'Source-bound decision downgrade refused' USING ERRCODE='23514'; END IF; END $$;
                DROP TRIGGER "RequireSourceDecision" ON "ReviewOperations";
                DROP FUNCTION "RequireSourceDecision"();
                """);
            migrationBuilder.DropForeignKey(
                name: "FK_ReviewV2DecisionReceipts_SourceAdmissions_ActorAdmissionId",
                table: "ReviewV2DecisionReceipts");

            migrationBuilder.DropForeignKey(
                name: "FK_ReviewV2DecisionReceipts_SourceAdmissions_CompleterAdmissio~",
                table: "ReviewV2DecisionReceipts");

            migrationBuilder.DropIndex(
                name: "IX_ReviewV2DecisionReceipts_ActorAdmissionId",
                table: "ReviewV2DecisionReceipts");

            migrationBuilder.DropIndex(
                name: "IX_ReviewV2DecisionReceipts_CompleterAdmissionId",
                table: "ReviewV2DecisionReceipts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_DecisionSourceBinding",
                table: "ReviewV2DecisionReceipts");

            migrationBuilder.DropColumn(
                name: "ActorAdmissionId",
                table: "ReviewV2DecisionReceipts");

            migrationBuilder.DropColumn(
                name: "CompleterAdmissionId",
                table: "ReviewV2DecisionReceipts");

            migrationBuilder.DropColumn(
                name: "SourceBindingCiphertext",
                table: "ReviewV2DecisionReceipts");

            migrationBuilder.DropColumn(
                name: "SourceFormat",
                table: "ReviewV2DecisionReceipts");
        }
    }
}
