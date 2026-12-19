using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SourceAdmissionPersistence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SourceEventHeads",
                columns: table => new
                {
                    SourceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Generation = table.Column<long>(type: "bigint", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    Ciphertext = table.Column<string>(type: "character varying(40000)", maxLength: 40000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourceEventHeads", x => new { x.SourceId, x.Generation, x.Kind, x.EventId });
                    table.CheckConstraint("CK_SourceEventHeadRow_Cipher", "length(\"Ciphertext\") BETWEEN 40 AND 40000");
                    table.CheckConstraint("CK_SourceHead", "\"Generation\">0 AND \"Version\">0 AND \"Kind\" IN (1,2)");
                });

            migrationBuilder.CreateTable(
                name: "SourceOperations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Digest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    TargetKey = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourceOperations", x => x.Id);
                    table.UniqueConstraint("AK_SourceOperations_Id_EventId", x => new { x.Id, x.EventId });
                    table.CheckConstraint("CK_SourceOperation", "\"Kind\" IN (0,1)");
                    table.CheckConstraint("CK_SourceOperationRow_Digest", "\"Digest\" ~ '^[a-f0-9]{64}$'");
                });

            migrationBuilder.CreateTable(
                name: "SourceTrustRecords",
                columns: table => new
                {
                    Key = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    Ciphertext = table.Column<string>(type: "character varying(40000)", maxLength: 40000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourceTrustRecords", x => x.Key);
                    table.CheckConstraint("CK_SourceTrust", "\"Kind\" BETWEEN 0 AND 2");
                    table.CheckConstraint("CK_SourceTrustRow_Cipher", "length(\"Ciphertext\") BETWEEN 40 AND 40000");
                });

            migrationBuilder.CreateTable(
                name: "SourceAcquisitions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ConsumedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    Ciphertext = table.Column<string>(type: "character varying(40000)", maxLength: 40000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourceAcquisitions", x => x.Id);
                    table.CheckConstraint("CK_SourceAcquisitionRow_Cipher", "length(\"Ciphertext\") BETWEEN 40 AND 40000");
                    table.ForeignKey(
                        name: "FK_SourceAcquisitions_SourceOperations_ConsumedBy",
                        column: x => x.ConsumedBy,
                        principalTable: "SourceOperations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SourceAdmissions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ScopeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Invalidated = table.Column<bool>(type: "boolean", nullable: false),
                    Ciphertext = table.Column<string>(type: "character varying(40000)", maxLength: 40000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourceAdmissions", x => x.Id);
                    table.CheckConstraint("CK_SourceAdmissionRow_Cipher", "length(\"Ciphertext\") BETWEEN 40 AND 40000");
                    table.ForeignKey(
                        name: "FK_SourceAdmissions_SourceOperations_OperationId",
                        column: x => x.OperationId,
                        principalTable: "SourceOperations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SourceAssertions",
                columns: table => new
                {
                    SourceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Generation = table.Column<long>(type: "bigint", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    Digest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Ciphertext = table.Column<string>(type: "character varying(40000)", maxLength: 40000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourceAssertions", x => new { x.SourceId, x.Generation, x.Kind, x.EventId, x.Version });
                    table.CheckConstraint("CK_SourceAssertion", "\"Generation\">0 AND \"Version\">0 AND \"Kind\" IN (1,2)");
                    table.CheckConstraint("CK_SourceAssertionRow_Cipher", "length(\"Ciphertext\") BETWEEN 40 AND 40000");
                    table.CheckConstraint("CK_SourceAssertionRow_Digest", "\"Digest\" ~ '^[a-f0-9]{64}$'");
                    table.ForeignKey(
                        name: "FK_SourceAssertions_SourceOperations_OperationId",
                        column: x => x.OperationId,
                        principalTable: "SourceOperations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SourceAudit",
                columns: table => new
                {
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    Ciphertext = table.Column<string>(type: "character varying(40000)", maxLength: 40000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourceAudit", x => x.OperationId);
                    table.CheckConstraint("CK_SourceAuditRow_Cipher", "length(\"Ciphertext\") BETWEEN 40 AND 40000");
                    table.ForeignKey(
                        name: "FK_SourceAudit_SourceOperations_OperationId_EventId",
                        columns: x => new { x.OperationId, x.EventId },
                        principalTable: "SourceOperations",
                        principalColumns: new[] { "Id", "EventId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SourceGuards",
                columns: table => new
                {
                    Key = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Generation = table.Column<long>(type: "bigint", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    Epoch = table.Column<long>(type: "bigint", nullable: false),
                    Digest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ValidFrom = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ValidUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Withdrawn = table.Column<bool>(type: "boolean", nullable: false),
                    LockMarker = table.Column<bool>(type: "boolean", nullable: false),
                    OriginOperation = table.Column<Guid>(type: "uuid", nullable: true),
                    Ciphertext = table.Column<string>(type: "character varying(40000)", maxLength: 40000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourceGuards", x => x.Key);
                    table.CheckConstraint("CK_SourceGuard", "\"Kind\" BETWEEN 0 AND 3 AND \"Generation\">0 AND \"Revision\">0 AND \"Epoch\">=0 AND \"ValidFrom\"<\"ValidUntil\" AND ((\"Kind\"<2 AND \"OriginOperation\" IS NULL) OR (\"Kind\">=2 AND \"OriginOperation\" IS NOT NULL))");
                    table.CheckConstraint("CK_SourceGuardRow_Cipher", "length(\"Ciphertext\") BETWEEN 40 AND 40000");
                    table.CheckConstraint("CK_SourceGuardRow_Digest", "\"Digest\" ~ '^[a-f0-9]{64}$'");
                    table.ForeignKey(
                        name: "FK_SourceGuards_SourceOperations_OriginOperation",
                        column: x => x.OriginOperation,
                        principalTable: "SourceOperations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SourceReceipts",
                columns: table => new
                {
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    Ciphertext = table.Column<string>(type: "character varying(40000)", maxLength: 40000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourceReceipts", x => x.OperationId);
                    table.CheckConstraint("CK_SourceReceiptRow_Cipher", "length(\"Ciphertext\") BETWEEN 40 AND 40000");
                    table.ForeignKey(
                        name: "FK_SourceReceipts_SourceOperations_OperationId_EventId",
                        columns: x => new { x.OperationId, x.EventId },
                        principalTable: "SourceOperations",
                        principalColumns: new[] { "Id", "EventId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SourceDependencies",
                columns: table => new
                {
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: false),
                    RootKey = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourceDependencies", x => new { x.AdmissionId, x.RootKey });
                    table.ForeignKey(
                        name: "FK_SourceDependencies_SourceAdmissions_AdmissionId",
                        column: x => x.AdmissionId,
                        principalTable: "SourceAdmissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SourceDependencies_SourceGuards_RootKey",
                        column: x => x.RootKey,
                        principalTable: "SourceGuards",
                        principalColumn: "Key",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SourceManifests",
                columns: table => new
                {
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    RootKey = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Digest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    MemberCount = table.Column<int>(type: "integer", nullable: false),
                    Cursor = table.Column<int>(type: "integer", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    LocalMaterialized = table.Column<bool>(type: "boolean", nullable: false),
                    RecoveryBlocked = table.Column<bool>(type: "boolean", nullable: false),
                    Ciphertext = table.Column<string>(type: "character varying(40000)", maxLength: 40000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourceManifests", x => x.OperationId);
                    table.CheckConstraint("CK_SourceManifest", "\"MemberCount\" BETWEEN 0 AND 128 AND \"Cursor\" BETWEEN 0 AND \"MemberCount\" AND \"Version\">=0 AND \"RecoveryBlocked\" AND (NOT \"LocalMaterialized\" OR \"Cursor\"=\"MemberCount\")");
                    table.CheckConstraint("CK_SourceManifestRow_Cipher", "length(\"Ciphertext\") BETWEEN 40 AND 40000");
                    table.CheckConstraint("CK_SourceManifestRow_Digest", "\"Digest\" ~ '^[a-f0-9]{64}$'");
                    table.ForeignKey(
                        name: "FK_SourceManifests_SourceGuards_RootKey",
                        column: x => x.RootKey,
                        principalTable: "SourceGuards",
                        principalColumn: "Key",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SourceManifests_SourceOperations_OperationId",
                        column: x => x.OperationId,
                        principalTable: "SourceOperations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SourceManifestMembers",
                columns: table => new
                {
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Ordinal = table.Column<int>(type: "integer", nullable: false),
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourceManifestMembers", x => new { x.OperationId, x.Ordinal });
                    table.UniqueConstraint("AK_SourceManifestMembers_OperationId_AdmissionId", x => new { x.OperationId, x.AdmissionId });
                    table.CheckConstraint("CK_SourceMember", "\"Ordinal\" BETWEEN 0 AND 127");
                    table.ForeignKey(
                        name: "FK_SourceManifestMembers_SourceAdmissions_AdmissionId",
                        column: x => x.AdmissionId,
                        principalTable: "SourceAdmissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SourceManifestMembers_SourceManifests_OperationId",
                        column: x => x.OperationId,
                        principalTable: "SourceManifests",
                        principalColumn: "OperationId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SourceMaterializations",
                columns: table => new
                {
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    AdmissionId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourceMaterializations", x => new { x.OperationId, x.AdmissionId });
                    table.ForeignKey(
                        name: "FK_SourceMaterializations_SourceManifestMembers_OperationId_Ad~",
                        columns: x => new { x.OperationId, x.AdmissionId },
                        principalTable: "SourceManifestMembers",
                        principalColumns: new[] { "OperationId", "AdmissionId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SourceAcquisitions_ConsumedBy",
                table: "SourceAcquisitions",
                column: "ConsumedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SourceAdmissions_OperationId",
                table: "SourceAdmissions",
                column: "OperationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SourceAssertions_OperationId",
                table: "SourceAssertions",
                column: "OperationId");

            migrationBuilder.CreateIndex(
                name: "IX_SourceAudit_OperationId_EventId",
                table: "SourceAudit",
                columns: new[] { "OperationId", "EventId" });

            migrationBuilder.CreateIndex(
                name: "IX_SourceDependencies_RootKey",
                table: "SourceDependencies",
                column: "RootKey");

            migrationBuilder.CreateIndex(
                name: "IX_SourceGuards_Kind_Id_Generation",
                table: "SourceGuards",
                columns: new[] { "Kind", "Id", "Generation" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SourceGuards_OriginOperation",
                table: "SourceGuards",
                column: "OriginOperation");

            migrationBuilder.CreateIndex(
                name: "IX_SourceManifestMembers_AdmissionId",
                table: "SourceManifestMembers",
                column: "AdmissionId");

            migrationBuilder.CreateIndex(
                name: "IX_SourceManifestMembers_OperationId_AdmissionId",
                table: "SourceManifestMembers",
                columns: new[] { "OperationId", "AdmissionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SourceManifests_RootKey",
                table: "SourceManifests",
                column: "RootKey");

            migrationBuilder.CreateIndex(
                name: "IX_SourceOperations_EventId",
                table: "SourceOperations",
                column: "EventId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SourceReceipts_OperationId_EventId",
                table: "SourceReceipts",
                columns: new[] { "OperationId", "EventId" });

            migrationBuilder.DropIndex(
                name: "IX_SourceAcquisitions_ConsumedBy",
                table: "SourceAcquisitions");

            migrationBuilder.AddColumn<Guid>(
                name: "WithdrawalOperation",
                table: "SourceGuards",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SourceGuards_WithdrawalOperation",
                table: "SourceGuards",
                column: "WithdrawalOperation");

            migrationBuilder.AddCheckConstraint(
                name: "CK_SourceWithdrawalParent",
                table: "SourceGuards",
                sql: "\"Withdrawn\"=(\"WithdrawalOperation\" IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_SourceAcquisitions_ConsumedBy",
                table: "SourceAcquisitions",
                column: "ConsumedBy",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_SourceGuards_SourceOperations_WithdrawalOperation",
                table: "SourceGuards",
                column: "WithdrawalOperation",
                principalTable: "SourceOperations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
            migrationBuilder.Sql(SourceGuardsSql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SourceDownSql);
            migrationBuilder.DropTable(
                name: "SourceAcquisitions");

            migrationBuilder.DropTable(
                name: "SourceAssertions");

            migrationBuilder.DropTable(
                name: "SourceAudit");

            migrationBuilder.DropTable(
                name: "SourceDependencies");

            migrationBuilder.DropTable(
                name: "SourceEventHeads");

            migrationBuilder.DropTable(
                name: "SourceMaterializations");

            migrationBuilder.DropTable(
                name: "SourceReceipts");

            migrationBuilder.DropTable(
                name: "SourceTrustRecords");

            migrationBuilder.DropTable(
                name: "SourceManifestMembers");

            migrationBuilder.DropTable(
                name: "SourceAdmissions");

            migrationBuilder.DropTable(
                name: "SourceManifests");

            migrationBuilder.DropTable(
                name: "SourceGuards");

            migrationBuilder.DropTable(
                name: "SourceOperations");
        }
    }
}
