using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SourceBoundCompletionReceipts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SourceAdmissionId",
                table: "ReviewV2CompletionReceipts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceBindingCiphertext",
                table: "ReviewV2CompletionReceipts",
                type: "character varying(16000)",
                maxLength: 16000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SourceFormat",
                table: "ReviewV2CompletionReceipts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2CompletionReceipts_SourceAdmissionId",
                table: "ReviewV2CompletionReceipts",
                column: "SourceAdmissionId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CompletionSourceBinding",
                table: "ReviewV2CompletionReceipts",
                sql: "(\"SourceFormat\"=0 AND \"SourceAdmissionId\" IS NULL AND \"SourceBindingCiphertext\" IS NULL) OR (\"SourceFormat\"=1 AND \"SourceAdmissionId\" IS NOT NULL AND \"SourceBindingCiphertext\" IS NOT NULL AND length(\"SourceBindingCiphertext\") BETWEEN 40 AND 16000)");

            migrationBuilder.AddForeignKey(
                name: "FK_ReviewV2CompletionReceipts_SourceAdmissions_SourceAdmission~",
                table: "ReviewV2CompletionReceipts",
                column: "SourceAdmissionId",
                principalTable: "SourceAdmissions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
            migrationBuilder.Sql("""
                CREATE FUNCTION "RequireSourceCompletion"() RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path=pg_catalog AS $$
                DECLARE valid boolean;
                BEGIN
                  IF NEW."Kind"=1 AND current_user='review_managedcompletion_'||substring(TG_TABLE_SCHEMA from '^review_it_([a-f0-9]{32})$') THEN
                    EXECUTE format('SELECT EXISTS(SELECT 1 FROM %I."ReviewV2CompletionReceipts" WHERE "OperationId"=$1 AND "SourceFormat"=1)',TG_TABLE_SCHEMA) INTO valid USING NEW."OperationId";
                    IF NOT valid THEN RAISE EXCEPTION 'Source-bound receipt required' USING ERRCODE='23514'; END IF;
                  END IF;
                  RETURN NEW;
                END $$;
                REVOKE ALL ON FUNCTION "RequireSourceCompletion"() FROM PUBLIC;
                CREATE CONSTRAINT TRIGGER "RequireSourceCompletion" AFTER INSERT ON "ReviewOperations" DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION "RequireSourceCompletion"();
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
                DO $$ BEGIN
                  IF EXISTS(SELECT 1 FROM "ReviewV2CompletionReceipts" WHERE "SourceFormat"<>0 OR "SourceAdmissionId" IS NOT NULL OR "SourceBindingCiphertext" IS NOT NULL) THEN RAISE EXCEPTION 'Source-bound completion downgrade refused' USING ERRCODE='23514'; END IF;
                END $$;
                DROP TRIGGER "RequireSourceCompletion" ON "ReviewOperations";
                DROP FUNCTION "RequireSourceCompletion"();
                """);
            migrationBuilder.DropForeignKey(
                name: "FK_ReviewV2CompletionReceipts_SourceAdmissions_SourceAdmission~",
                table: "ReviewV2CompletionReceipts");

            migrationBuilder.DropIndex(
                name: "IX_ReviewV2CompletionReceipts_SourceAdmissionId",
                table: "ReviewV2CompletionReceipts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CompletionSourceBinding",
                table: "ReviewV2CompletionReceipts");

            migrationBuilder.DropColumn(
                name: "SourceAdmissionId",
                table: "ReviewV2CompletionReceipts");

            migrationBuilder.DropColumn(
                name: "SourceBindingCiphertext",
                table: "ReviewV2CompletionReceipts");

            migrationBuilder.DropColumn(
                name: "SourceFormat",
                table: "ReviewV2CompletionReceipts");
        }
    }
}
