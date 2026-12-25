using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SourceStagedCutover : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SourceManagedScopes",
                columns: table => new
                {
                    ScopeId = table.Column<Guid>(type: "uuid", nullable: false),
                    RunId = table.Column<Guid>(type: "uuid", nullable: false),
                    Epoch = table.Column<long>(type: "bigint", nullable: false),
                    Enabled = table.Column<bool>(type: "boolean", nullable: false),
                    Digest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourceManagedScopes", x => x.ScopeId);
                    table.CheckConstraint("CK_SourceManagedOff", "NOT \"Enabled\" AND \"Epoch\"=1");
                });

            migrationBuilder.CreateTable(
                name: "SourceParticipantBindings",
                columns: table => new
                {
                    ScopeId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    EnrollmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Generation = table.Column<long>(type: "bigint", nullable: false),
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Ciphertext = table.Column<string>(type: "character varying(40000)", maxLength: 40000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourceParticipantBindings", x => new { x.ScopeId, x.ActorHash });
                    table.CheckConstraint("CK_SourceParticipantBinding", "\"Generation\">0 AND length(\"ActorHash\")=64 AND length(\"Ciphertext\") BETWEEN 40 AND 40000");
                    table.ForeignKey(
                        name: "FK_SourceParticipantBindings_SourceAdmissions_AdmissionId",
                        column: x => x.AdmissionId,
                        principalTable: "SourceAdmissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SourceCutoverEvidence",
                columns: table => new
                {
                    ScopeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Path = table.Column<int>(type: "integer", nullable: false),
                    Actions = table.Column<int>(type: "integer", nullable: false),
                    Disposition = table.Column<int>(type: "integer", nullable: false),
                    Digest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourceCutoverEvidence", x => new { x.ScopeId, x.Path });
                    table.CheckConstraint("CK_SourceCutoverEvidence", "\"Path\" BETWEEN 1 AND 15 AND \"Actions\">0 AND \"Disposition\" IN (1,2) AND length(\"Digest\")=64");
                    table.ForeignKey(
                        name: "FK_SourceCutoverEvidence_SourceManagedScopes_ScopeId",
                        column: x => x.ScopeId,
                        principalTable: "SourceManagedScopes",
                        principalColumn: "ScopeId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SourceCutoverRoles",
                columns: table => new
                {
                    ScopeId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoleName = table.Column<string>(type: "character varying(63)", maxLength: 63, nullable: false),
                    Drained = table.Column<bool>(type: "boolean", nullable: false),
                    Digest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourceCutoverRoles", x => new { x.ScopeId, x.RoleName });
                    table.ForeignKey(
                        name: "FK_SourceCutoverRoles_SourceManagedScopes_ScopeId",
                        column: x => x.ScopeId,
                        principalTable: "SourceManagedScopes",
                        principalColumn: "ScopeId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SourceManagedScopes_RunId",
                table: "SourceManagedScopes",
                column: "RunId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SourceParticipantBindings_AdmissionId",
                table: "SourceParticipantBindings",
                column: "AdmissionId");
            migrationBuilder.Sql("""
                CREATE TRIGGER "SourceManagedScopeImmutable" BEFORE UPDATE OR DELETE ON "SourceManagedScopes" FOR EACH ROW EXECUTE FUNCTION "SourceImmutable"();
                CREATE TRIGGER "SourceParticipantImmutable" BEFORE UPDATE OR DELETE ON "SourceParticipantBindings" FOR EACH ROW EXECUTE FUNCTION "SourceImmutable"();
                CREATE TRIGGER "SourceCutoverEvidenceImmutable" BEFORE UPDATE OR DELETE ON "SourceCutoverEvidence" FOR EACH ROW EXECUTE FUNCTION "SourceImmutable"();
                CREATE FUNCTION "SourceCutoverRoleGuard"() RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path=pg_catalog AS $$
                BEGIN
                  IF TG_OP='DELETE' THEN RAISE EXCEPTION 'Retirement history retained' USING ERRCODE='23514'; END IF;
                  IF NEW."ScopeId"<>OLD."ScopeId" OR NEW."RoleName"<>OLD."RoleName" OR NEW."Digest"<>OLD."Digest" OR OLD."Drained" AND NOT NEW."Drained" THEN RAISE EXCEPTION 'Retirement is monotonic' USING ERRCODE='23514'; END IF;
                  RETURN NEW;
                END $$;
                REVOKE ALL ON FUNCTION "SourceCutoverRoleGuard"() FROM PUBLIC;
                CREATE TRIGGER "SourceCutoverRoleGuard" BEFORE UPDATE OR DELETE ON "SourceCutoverRoles" FOR EACH ROW EXECUTE FUNCTION "SourceCutoverRoleGuard"();
                CREATE FUNCTION "SourceCutoverMarker"() RETURNS trigger LANGUAGE plpgsql SECURITY INVOKER SET search_path=pg_catalog AS $$
                BEGIN
                  IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname=TG_TABLE_SCHEMA AND COALESCE(obj_description(oid,'pg_namespace'),'') LIKE 'merchora-source-quarantine/1/%') THEN RAISE EXCEPTION 'Quarantine companion required' USING ERRCODE='23514'; END IF;
                  RETURN NEW;
                END $$;
                REVOKE ALL ON FUNCTION "SourceCutoverMarker"() FROM PUBLIC;
                CREATE CONSTRAINT TRIGGER "SourceCutoverMarker" AFTER INSERT ON "SourceManagedScopes" DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION "SourceCutoverMarker"();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN
                  IF EXISTS(SELECT 1 FROM "SourceManagedScopes") OR EXISTS(SELECT 1 FROM "SourceParticipantBindings") OR EXISTS(SELECT 1 FROM "SourceCutoverEvidence") OR EXISTS(SELECT 1 FROM "SourceCutoverRoles") THEN
                    RAISE EXCEPTION 'Populated source cutover downgrade refused' USING ERRCODE='23514';
                  END IF;
                END $$;
                DROP TRIGGER "SourceCutoverRoleGuard" ON "SourceCutoverRoles";
                DROP FUNCTION "SourceCutoverRoleGuard"();
                DROP TRIGGER "SourceCutoverMarker" ON "SourceManagedScopes";
                DROP FUNCTION "SourceCutoverMarker"();
                """);
            migrationBuilder.DropTable(
                name: "SourceCutoverEvidence");

            migrationBuilder.DropTable(
                name: "SourceCutoverRoles");

            migrationBuilder.DropTable(
                name: "SourceParticipantBindings");

            migrationBuilder.DropTable(
                name: "SourceManagedScopes");
        }
    }
}
