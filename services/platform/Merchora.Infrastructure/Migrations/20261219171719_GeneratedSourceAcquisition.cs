using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class GeneratedSourceAcquisition : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_SourceTrust",
                table: "SourceTrustRecords");

            migrationBuilder.CreateTable(
                name: "SourceAcquisitionRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IdentitySourceId = table.Column<Guid>(type: "uuid", nullable: false),
                    IdentityGeneration = table.Column<long>(type: "bigint", nullable: false),
                    ConsentSourceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ConsentGeneration = table.Column<long>(type: "bigint", nullable: false),
                    Ciphertext = table.Column<string>(type: "character varying(40000)", maxLength: 40000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourceAcquisitionRequests", x => x.Id);
                    table.CheckConstraint("CK_SourceAcquisitionRequest", "\"IdentitySourceId\"<>\"ConsentSourceId\" AND \"IdentityGeneration\">0 AND \"ConsentGeneration\">0");
                    table.CheckConstraint("CK_SourceAcquisitionRequestRow_Cipher", "length(\"Ciphertext\") BETWEEN 40 AND 40000");
                });

            migrationBuilder.CreateTable(
                name: "SourceAcquisitionEvidence",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Ciphertext = table.Column<string>(type: "character varying(40000)", maxLength: 40000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourceAcquisitionEvidence", x => x.Id);
                    table.CheckConstraint("CK_SourceAcquisitionEvidenceRow_Cipher", "length(\"Ciphertext\") BETWEEN 40 AND 40000");
                    table.ForeignKey(
                        name: "FK_SourceAcquisitionEvidence_SourceAcquisitionRequests_Id",
                        column: x => x.Id,
                        principalTable: "SourceAcquisitionRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SourceAcquisitionEvidence_SourceAcquisitions_Id",
                        column: x => x.Id,
                        principalTable: "SourceAcquisitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_SourceTrust",
                table: "SourceTrustRecords",
                sql: "\"Kind\" BETWEEN 0 AND 3");
            migrationBuilder.Sql(AcquisitionGuards);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN
                  IF EXISTS(SELECT 1 FROM "SourceAcquisitionRequests") OR EXISTS(SELECT 1 FROM "SourceAcquisitionEvidence") OR EXISTS(SELECT 1 FROM "SourceTrustRecords" WHERE "Kind"=3) THEN
                    RAISE EXCEPTION 'Populated source acquisition downgrade refused' USING ERRCODE='23514';
                  END IF;
                END $$;
                DROP TRIGGER "SourceAcquisitionEvidenceParent" ON "SourceAcquisitions";
                DROP FUNCTION "SourceAcquisitionEvidenceParent"();
                DROP TRIGGER "SourceAcquisitionBudget" ON "SourceAcquisitionRequests";
                DROP FUNCTION "SourceAcquisitionBudget"();
                """);
            migrationBuilder.DropTable(
                name: "SourceAcquisitionEvidence");

            migrationBuilder.DropTable(
                name: "SourceAcquisitionRequests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_SourceTrust",
                table: "SourceTrustRecords");

            migrationBuilder.AddCheckConstraint(
                name: "CK_SourceTrust",
                table: "SourceTrustRecords",
                sql: "\"Kind\" BETWEEN 0 AND 2");
        }

        private const string AcquisitionGuards = """
            CREATE TRIGGER "SourceAcquisitionRequestImmutable" BEFORE UPDATE OR DELETE ON "SourceAcquisitionRequests" FOR EACH ROW EXECUTE FUNCTION "SourceImmutable"();
            CREATE TRIGGER "SourceAcquisitionEvidenceImmutable" BEFORE UPDATE OR DELETE ON "SourceAcquisitionEvidence" FOR EACH ROW EXECUTE FUNCTION "SourceImmutable"();
            CREATE FUNCTION "SourceAcquisitionBudget"() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path=pg_catalog AS $$
            DECLARE total bigint; identity_count bigint; consent_count bigint; BEGIN
              PERFORM pg_advisory_xact_lock(hashtextextended('source-acquisition-budget/'||TG_TABLE_SCHEMA,0));
              EXECUTE format('SELECT count(*), count(*) FILTER (WHERE ("IdentitySourceId"=$1 AND "IdentityGeneration"=$2) OR ("ConsentSourceId"=$1 AND "ConsentGeneration"=$2)), count(*) FILTER (WHERE ("IdentitySourceId"=$3 AND "IdentityGeneration"=$4) OR ("ConsentSourceId"=$3 AND "ConsentGeneration"=$4)) FROM %I."SourceAcquisitionRequests"',TG_TABLE_SCHEMA)
                INTO total,identity_count,consent_count USING NEW."IdentitySourceId",NEW."IdentityGeneration",NEW."ConsentSourceId",NEW."ConsentGeneration";
              IF total>=100 OR identity_count>=20 OR consent_count>=20 THEN RAISE EXCEPTION 'Source acquisition capacity reached' USING ERRCODE='23514'; END IF;
              RETURN NEW;
            END $$;
            REVOKE ALL ON FUNCTION "SourceAcquisitionBudget"() FROM PUBLIC;
            CREATE TRIGGER "SourceAcquisitionBudget" BEFORE INSERT ON "SourceAcquisitionRequests" FOR EACH ROW EXECUTE FUNCTION "SourceAcquisitionBudget"();
            CREATE FUNCTION "SourceAcquisitionEvidenceParent"() RETURNS trigger LANGUAGE plpgsql SECURITY DEFINER SET search_path=pg_catalog AS $$
            DECLARE requested boolean; verified boolean; BEGIN
              EXECUTE format('SELECT EXISTS(SELECT 1 FROM %I."SourceAcquisitionRequests" WHERE "Id"=$1)',TG_TABLE_SCHEMA) INTO requested USING NEW."Id";
              EXECUTE format('SELECT EXISTS(SELECT 1 FROM %I."SourceAcquisitionEvidence" WHERE "Id"=$1)',TG_TABLE_SCHEMA) INTO verified USING NEW."Id";
              IF requested AND NOT verified THEN RAISE EXCEPTION 'Source acquisition evidence required' USING ERRCODE='23514'; END IF;
              RETURN NEW;
            END $$;
            REVOKE ALL ON FUNCTION "SourceAcquisitionEvidenceParent"() FROM PUBLIC;
            CREATE CONSTRAINT TRIGGER "SourceAcquisitionEvidenceParent" AFTER INSERT ON "SourceAcquisitions" DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION "SourceAcquisitionEvidenceParent"();
            """;
    }
}
