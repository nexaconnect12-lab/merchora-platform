using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SourceServiceSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SourceServiceSessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    Revoked = table.Column<bool>(type: "boolean", nullable: false),
                    LockMarker = table.Column<bool>(type: "boolean", nullable: false),
                    Ciphertext = table.Column<string>(type: "character varying(40000)", maxLength: 40000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourceServiceSessions", x => x.Id);
                    table.CheckConstraint("CK_SourceServiceSession", "(\"Revision\"=1 AND NOT \"Revoked\") OR (\"Revision\"=2 AND \"Revoked\")");
                    table.CheckConstraint("CK_SourceServiceSessionRow_Cipher", "length(\"Ciphertext\") BETWEEN 40 AND 40000");
                });
            migrationBuilder.Sql("""
                CREATE FUNCTION "SourceServiceSessionGuard"() RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path=pg_catalog AS $$
                BEGIN
                  IF TG_OP='DELETE' THEN RAISE EXCEPTION 'Source session history retained' USING ERRCODE='23514'; END IF;
                  IF NEW."Id"<>OLD."Id" OR NEW."Ciphertext"<>OLD."Ciphertext" OR NOT (
                    (NEW."Revision"=OLD."Revision" AND NEW."Revoked"=OLD."Revoked") OR
                    (NOT OLD."Revoked" AND NEW."Revoked" AND NEW."Revision"=OLD."Revision"+1)) THEN
                    RAISE EXCEPTION 'Source session is deny-only' USING ERRCODE='23514';
                  END IF;
                  RETURN NEW;
                END $$;
                REVOKE ALL ON FUNCTION "SourceServiceSessionGuard"() FROM PUBLIC;
                CREATE TRIGGER "SourceServiceSessionGuard" BEFORE UPDATE OR DELETE ON "SourceServiceSessions" FOR EACH ROW EXECUTE FUNCTION "SourceServiceSessionGuard"();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN IF EXISTS(SELECT 1 FROM "SourceServiceSessions") THEN RAISE EXCEPTION 'Populated source session downgrade refused' USING ERRCODE='23514'; END IF; END $$;
                DROP TRIGGER "SourceServiceSessionGuard" ON "SourceServiceSessions";
                DROP FUNCTION "SourceServiceSessionGuard"();
                """);
            migrationBuilder.DropTable(
                name: "SourceServiceSessions");
        }
    }
}
