using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CandidateOperationConsent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ReviewV2OperationConsents",
                columns: table => new
                {
                    ChallengeHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ConsentDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Ciphertext = table.Column<string>(type: "character varying(40000)", maxLength: 40000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewV2OperationConsents", x => x.ChallengeHash);
                    table.UniqueConstraint("AK_ReviewV2OperationConsents_ChallengeHash_ConsentDigest", x => new { x.ChallengeHash, x.ConsentDigest });
                    table.CheckConstraint("CK_ReviewV2OperationConsents_ChallengeHash", "\"ChallengeHash\" ~ '^[a-f0-9]{64}$'");
                    table.CheckConstraint("CK_ReviewV2OperationConsents_Cipher", "length(\"Ciphertext\") BETWEEN 40 AND 40000");
                    table.CheckConstraint("CK_ReviewV2OperationConsents_ConsentDigest", "\"ConsentDigest\" ~ '^[a-f0-9]{64}$'");
                    table.ForeignKey(
                        name: "FK_ReviewV2OperationConsents_ReviewV2Challenges_ChallengeHash",
                        column: x => x.ChallengeHash,
                        principalTable: "ReviewV2Challenges",
                        principalColumn: "ChallengeHash",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewV2ChallengeClaims",
                columns: table => new
                {
                    ChallengeHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ConsentDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Ciphertext = table.Column<string>(type: "character varying(40000)", maxLength: 40000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewV2ChallengeClaims", x => x.ChallengeHash);
                    table.CheckConstraint("CK_ReviewV2ChallengeClaims_ChallengeHash", "\"ChallengeHash\" ~ '^[a-f0-9]{64}$'");
                    table.CheckConstraint("CK_ReviewV2ChallengeClaims_Cipher", "length(\"Ciphertext\") BETWEEN 40 AND 40000");
                    table.CheckConstraint("CK_ReviewV2ChallengeClaims_ConsentDigest", "\"ConsentDigest\" ~ '^[a-f0-9]{64}$'");
                    table.ForeignKey(
                        name: "FK_ReviewV2ChallengeClaims_ReviewV2OperationConsents_Challenge~",
                        columns: x => new { x.ChallengeHash, x.ConsentDigest },
                        principalTable: "ReviewV2OperationConsents",
                        principalColumns: new[] { "ChallengeHash", "ConsentDigest" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2ChallengeClaims_ChallengeHash_ConsentDigest",
                table: "ReviewV2ChallengeClaims",
                columns: new[] { "ChallengeHash", "ConsentDigest" },
                unique: true);

            migrationBuilder.Sql("""
                CREATE TRIGGER "ImmutableOperationConsent" BEFORE UPDATE OR DELETE ON "ReviewV2OperationConsents"
                    FOR EACH ROW EXECUTE FUNCTION "ImmutableReviewV2Projection"();
                CREATE TRIGGER "ImmutableChallengeClaim" BEFORE UPDATE OR DELETE ON "ReviewV2ChallengeClaims"
                    FOR EACH ROW EXECUTE FUNCTION "ImmutableReviewV2Projection"();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $consent$ BEGIN
                    IF EXISTS (SELECT 1 FROM "ReviewV2OperationConsents") THEN
                        RAISE EXCEPTION 'Retained candidate consent history' USING ERRCODE='23514';
                    END IF;
                END $consent$;
                """);
            // EF may commit each Down independently. Refuse before dropping any staged protection.
            migrationBuilder.Sql("""
                DO $stage$ BEGIN
                  IF EXISTS (SELECT 1 FROM "SourceManagedScopes") OR
                     COALESCE(obj_description(current_schema()::regnamespace, 'pg_namespace'), '') LIKE 'merchora-source-quarantine/1/%'
                  THEN RAISE EXCEPTION 'Staged source downgrade refused' USING ERRCODE='23514'; END IF;
                END $stage$;
                """);
            migrationBuilder.DropTable(
                name: "ReviewV2ChallengeClaims");

            migrationBuilder.DropTable(
                name: "ReviewV2OperationConsents");
        }
    }
}
