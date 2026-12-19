using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReviewV2SecurityWebPersistence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ReviewV2SecurityWebRecords",
                columns: table => new
                {
                    Hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    SessionHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: true),
                    EnrollmentId = table.Column<Guid>(type: "uuid", nullable: true),
                    BindingDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    ValidUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Ciphertext = table.Column<string>(type: "character varying(40000)", maxLength: 40000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewV2SecurityWebRecords", x => x.Hash);
                    table.CheckConstraint("CK_SecurityWeb_Hashes", "\"Hash\" ~ '^[a-f0-9]{64}$' AND (\"SessionHash\" IS NULL OR \"SessionHash\" ~ '^[a-f0-9]{64}$') AND (\"BindingDigest\" IS NULL OR \"BindingDigest\" ~ '^[a-f0-9]{64}$')");
                    table.CheckConstraint("CK_SecurityWeb_Record", "\"Kind\" IN (0,1) AND \"Version\">=0 AND length(\"Ciphertext\") BETWEEN 40 AND 40000 AND ((\"Kind\"=0 AND \"SessionHash\" IS NULL AND \"OperationId\" IS NULL AND \"EnrollmentId\" IS NULL AND \"BindingDigest\" IS NULL) OR (\"Kind\"=1 AND \"SessionHash\" IS NOT NULL AND \"OperationId\" IS NOT NULL AND \"EnrollmentId\" IS NOT NULL AND \"BindingDigest\" IS NOT NULL))");
                    table.ForeignKey(
                        name: "FK_ReviewV2SecurityWebRecords_ReviewV2Sessions_SessionHash",
                        column: x => x.SessionHash,
                        principalTable: "ReviewV2Sessions",
                        principalColumn: "SessionHash",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2SecurityWebRecords_SessionHash_Kind",
                table: "ReviewV2SecurityWebRecords",
                columns: new[] { "SessionHash", "Kind" });
            migrationBuilder.Sql("""
                CREATE FUNCTION "GuardSecurityWebRecord"() RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path=pg_catalog AS $$
                BEGIN
                  IF TG_OP='DELETE' OR NEW."Version"<>OLD."Version"+1 OR
                    (to_jsonb(NEW)-ARRAY['Ciphertext','Version'])<>(to_jsonb(OLD)-ARRAY['Ciphertext','Version']) THEN
                    RAISE EXCEPTION 'Immutable security intent binding' USING ERRCODE='23514'; END IF;
                  RETURN NEW;
                END $$;
                REVOKE ALL ON FUNCTION "GuardSecurityWebRecord"() FROM PUBLIC;
                CREATE TRIGGER "GuardSecurityWebRecord" BEFORE UPDATE OR DELETE ON "ReviewV2SecurityWebRecords" FOR EACH ROW EXECUTE FUNCTION "GuardSecurityWebRecord"();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN IF EXISTS(SELECT 1 FROM "ReviewV2SecurityWebRecords") THEN RAISE EXCEPTION 'Populated security web history cannot be downgraded' USING ERRCODE='23514'; END IF; END $$;
                DROP TRIGGER "GuardSecurityWebRecord" ON "ReviewV2SecurityWebRecords";
                DROP FUNCTION "GuardSecurityWebRecord"();
                """);
            migrationBuilder.DropTable(
                name: "ReviewV2SecurityWebRecords");
        }
    }
}
