using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Merchora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReviewV2LifecyclePersistence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_ReviewEnrollments_Id_Generation",
                table: "ReviewEnrollments",
                columns: new[] { "Id", "Generation" });

            migrationBuilder.CreateTable(
                name: "ReviewV2Containments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EnrollmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Generation = table.Column<long>(type: "bigint", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    RecoveryBlocked = table.Column<bool>(type: "boolean", nullable: false),
                    PlanDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    PlanPayload = table.Column<string>(type: "jsonb", nullable: false),
                    LockMarker = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewV2Containments", x => x.Id);
                    table.CheckConstraint("CK_ReviewV2Containments_Generation", "\"Generation\">0");
                    table.CheckConstraint("CK_ReviewV2Containments_PlanDigest", "\"PlanDigest\" ~ '^[a-f0-9]{64}$'");
                    table.CheckConstraint("CK_V2Containment_Version", "\"Version\">0");
                    table.ForeignKey(
                        name: "FK_ReviewV2Containments_ReviewEnrollments_EnrollmentId_Generat~",
                        columns: x => new { x.EnrollmentId, x.Generation },
                        principalTable: "ReviewEnrollments",
                        principalColumns: new[] { "Id", "Generation" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewV2LifecycleReceipts",
                columns: table => new
                {
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    ScopeId = table.Column<Guid>(type: "uuid", nullable: false),
                    EnrollmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Generation = table.Column<long>(type: "bigint", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    Action = table.Column<int>(type: "integer", nullable: false),
                    CommandDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    AuthorityDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ProspectiveDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    SessionDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ReviewPinPayload = table.Column<string>(type: "jsonb", nullable: true),
                    Format = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewV2LifecycleReceipts", x => x.OperationId);
                    table.CheckConstraint("CK_ReviewV2LifecycleReceipts_AuthorityDigest", "\"AuthorityDigest\" ~ '^[a-f0-9]{64}$'");
                    table.CheckConstraint("CK_ReviewV2LifecycleReceipts_CommandDigest", "\"CommandDigest\" ~ '^[a-f0-9]{64}$'");
                    table.CheckConstraint("CK_ReviewV2LifecycleReceipts_Generation", "\"Generation\">0");
                    table.CheckConstraint("CK_ReviewV2LifecycleReceipts_ProspectiveDigest", "\"ProspectiveDigest\" ~ '^[a-f0-9]{64}$'");
                    table.CheckConstraint("CK_ReviewV2LifecycleReceipts_SessionDigest", "\"SessionDigest\" ~ '^[a-f0-9]{64}$'");
                    table.CheckConstraint("CK_V2Lifecycle_Format", "\"Format\"=2 AND \"Revision\">0 AND \"Action\" BETWEEN 0 AND 5");
                    table.ForeignKey(
                        name: "FK_ReviewV2LifecycleReceipts_ReviewAudit_EventId",
                        column: x => x.EventId,
                        principalTable: "ReviewAudit",
                        principalColumn: "EventId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewV2LifecycleReceipts_ReviewEnrollments_EnrollmentId_Ge~",
                        columns: x => new { x.EnrollmentId, x.Generation },
                        principalTable: "ReviewEnrollments",
                        principalColumns: new[] { "Id", "Generation" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewV2LifecycleReceipts_ReviewOperations_OperationId_Even~",
                        columns: x => new { x.OperationId, x.EventId },
                        principalTable: "ReviewOperations",
                        principalColumns: new[] { "OperationId", "EventId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewV2LifecycleReceipts_ReviewScopes_ScopeId",
                        column: x => x.ScopeId,
                        principalTable: "ReviewScopes",
                        principalColumn: "ScopeId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewV2LifecycleSources",
                columns: table => new
                {
                    EnrollmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Generation = table.Column<long>(type: "bigint", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    WithdrawalEpoch = table.Column<long>(type: "bigint", nullable: false),
                    Withdrawn = table.Column<bool>(type: "boolean", nullable: false),
                    PinPayload = table.Column<string>(type: "jsonb", nullable: false),
                    LockMarker = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewV2LifecycleSources", x => x.EnrollmentId);
                    table.CheckConstraint("CK_ReviewV2LifecycleSources_Generation", "\"Generation\">0");
                    table.CheckConstraint("CK_V2Source_Version", "\"Version\">0 AND \"WithdrawalEpoch\">=0");
                    table.ForeignKey(
                        name: "FK_ReviewV2LifecycleSources_ReviewEnrollments_EnrollmentId_Gen~",
                        columns: x => new { x.EnrollmentId, x.Generation },
                        principalTable: "ReviewEnrollments",
                        principalColumns: new[] { "Id", "Generation" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewV2LifecycleStates",
                columns: table => new
                {
                    EnrollmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Generation = table.Column<long>(type: "bigint", nullable: false),
                    ReviewPinPayload = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewV2LifecycleStates", x => x.EnrollmentId);
                    table.CheckConstraint("CK_ReviewV2LifecycleStates_Generation", "\"Generation\">0");
                    table.ForeignKey(
                        name: "FK_ReviewV2LifecycleStates_ReviewEnrollments_EnrollmentId_Gene~",
                        columns: x => new { x.EnrollmentId, x.Generation },
                        principalTable: "ReviewEnrollments",
                        principalColumns: new[] { "Id", "Generation" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewV2Sessions",
                columns: table => new
                {
                    SessionHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    EnrollmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Generation = table.Column<long>(type: "bigint", nullable: false),
                    Epoch = table.Column<long>(type: "bigint", nullable: false),
                    Revoked = table.Column<bool>(type: "boolean", nullable: false),
                    ValidUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PinPayload = table.Column<string>(type: "jsonb", nullable: false),
                    LockMarker = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewV2Sessions", x => x.SessionHash);
                    table.CheckConstraint("CK_ReviewV2Sessions_Generation", "\"Generation\">0");
                    table.CheckConstraint("CK_ReviewV2Sessions_SessionHash", "\"SessionHash\" ~ '^[a-f0-9]{64}$'");
                    table.CheckConstraint("CK_V2Session_Epoch", "\"Epoch\">0");
                    table.ForeignKey(
                        name: "FK_ReviewV2Sessions_ReviewEnrollments_EnrollmentId_Generation",
                        columns: x => new { x.EnrollmentId, x.Generation },
                        principalTable: "ReviewEnrollments",
                        principalColumns: new[] { "Id", "Generation" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewV2SubjectFences",
                columns: table => new
                {
                    Issuer = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "C"),
                    Subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "C"),
                    Epoch = table.Column<long>(type: "bigint", nullable: false),
                    RecoveryBlocked = table.Column<bool>(type: "boolean", nullable: false),
                    LockMarker = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewV2SubjectFences", x => new { x.Issuer, x.Subject });
                    table.CheckConstraint("CK_V2Fence_Epoch", "\"Epoch\">=0");
                });

            migrationBuilder.CreateTable(
                name: "ReviewV2DenialEffects",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    EnrollmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Generation = table.Column<long>(type: "bigint", nullable: false),
                    DenialRevision = table.Column<long>(type: "bigint", nullable: false),
                    Effect = table.Column<int>(type: "integer", nullable: false),
                    DestinationCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    IdempotencyDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    TargetPayload = table.Column<string>(type: "jsonb", nullable: false),
                    StatePayload = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewV2DenialEffects", x => x.Id);
                    table.CheckConstraint("CK_ReviewV2DenialEffects_Generation", "\"Generation\">0");
                    table.CheckConstraint("CK_ReviewV2DenialEffects_IdempotencyDigest", "\"IdempotencyDigest\" ~ '^[a-f0-9]{64}$'");
                    table.CheckConstraint("CK_V2Effect_Values", "\"Version\">=0 AND \"DenialRevision\">0 AND \"Effect\" BETWEEN 0 AND 2");
                    table.ForeignKey(
                        name: "FK_ReviewV2DenialEffects_ReviewEnrollments_EnrollmentId_Genera~",
                        columns: x => new { x.EnrollmentId, x.Generation },
                        principalTable: "ReviewEnrollments",
                        principalColumns: new[] { "Id", "Generation" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewV2DenialEffects_ReviewV2LifecycleReceipts_OperationId",
                        column: x => x.OperationId,
                        principalTable: "ReviewV2LifecycleReceipts",
                        principalColumn: "OperationId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewV2Challenges",
                columns: table => new
                {
                    ChallengeHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    EnrollmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Generation = table.Column<long>(type: "bigint", nullable: false),
                    OperatorSessionHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    BindingDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    Withdrawn = table.Column<bool>(type: "boolean", nullable: false),
                    ValidUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Ciphertext = table.Column<string>(type: "character varying(40000)", maxLength: 40000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewV2Challenges", x => x.ChallengeHash);
                    table.CheckConstraint("CK_ReviewV2Challenges_BindingDigest", "\"BindingDigest\" ~ '^[a-f0-9]{64}$'");
                    table.CheckConstraint("CK_ReviewV2Challenges_ChallengeHash", "\"ChallengeHash\" ~ '^[a-f0-9]{64}$'");
                    table.CheckConstraint("CK_ReviewV2Challenges_Cipher", "length(\"Ciphertext\") BETWEEN 40 AND 40000");
                    table.CheckConstraint("CK_ReviewV2Challenges_Generation", "\"Generation\">0");
                    table.CheckConstraint("CK_ReviewV2Challenges_OperatorSessionHash", "\"OperatorSessionHash\" ~ '^[a-f0-9]{64}$'");
                    table.CheckConstraint("CK_V2Challenge_Attempts", "\"Attempts\" BETWEEN 0 AND 3");
                    table.ForeignKey(
                        name: "FK_ReviewV2Challenges_ReviewEnrollments_EnrollmentId_Generation",
                        columns: x => new { x.EnrollmentId, x.Generation },
                        principalTable: "ReviewEnrollments",
                        principalColumns: new[] { "Id", "Generation" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewV2Challenges_ReviewV2Sessions_OperatorSessionHash",
                        column: x => x.OperatorSessionHash,
                        principalTable: "ReviewV2Sessions",
                        principalColumn: "SessionHash",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewV2SessionSecrets",
                columns: table => new
                {
                    SessionHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Ciphertext = table.Column<string>(type: "character varying(40000)", maxLength: 40000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewV2SessionSecrets", x => x.SessionHash);
                    table.CheckConstraint("CK_ReviewV2SessionSecrets_Cipher", "length(\"Ciphertext\") BETWEEN 40 AND 40000");
                    table.CheckConstraint("CK_ReviewV2SessionSecrets_SessionHash", "\"SessionHash\" ~ '^[a-f0-9]{64}$'");
                    table.ForeignKey(
                        name: "FK_ReviewV2SessionSecrets_ReviewV2Sessions_SessionHash",
                        column: x => x.SessionHash,
                        principalTable: "ReviewV2Sessions",
                        principalColumn: "SessionHash",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewV2ProofRoots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ChallengeHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    EnrollmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Generation = table.Column<long>(type: "bigint", nullable: false),
                    CandidateSessionHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    SourceDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ValidUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Withdrawn = table.Column<bool>(type: "boolean", nullable: false),
                    Ciphertext = table.Column<string>(type: "character varying(40000)", maxLength: 40000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewV2ProofRoots", x => x.Id);
                    table.CheckConstraint("CK_ReviewV2ProofRoots_CandidateSessionHash", "\"CandidateSessionHash\" ~ '^[a-f0-9]{64}$'");
                    table.CheckConstraint("CK_ReviewV2ProofRoots_ChallengeHash", "\"ChallengeHash\" ~ '^[a-f0-9]{64}$'");
                    table.CheckConstraint("CK_ReviewV2ProofRoots_Cipher", "length(\"Ciphertext\") BETWEEN 40 AND 40000");
                    table.CheckConstraint("CK_ReviewV2ProofRoots_Generation", "\"Generation\">0");
                    table.CheckConstraint("CK_ReviewV2ProofRoots_SourceDigest", "\"SourceDigest\" ~ '^[a-f0-9]{64}$'");
                    table.ForeignKey(
                        name: "FK_ReviewV2ProofRoots_ReviewEnrollments_EnrollmentId_Generation",
                        columns: x => new { x.EnrollmentId, x.Generation },
                        principalTable: "ReviewEnrollments",
                        principalColumns: new[] { "Id", "Generation" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewV2ProofRoots_ReviewV2Challenges_ChallengeHash",
                        column: x => x.ChallengeHash,
                        principalTable: "ReviewV2Challenges",
                        principalColumn: "ChallengeHash",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewV2ProofRoots_ReviewV2Sessions_CandidateSessionHash",
                        column: x => x.CandidateSessionHash,
                        principalTable: "ReviewV2Sessions",
                        principalColumn: "SessionHash",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewV2ProofSteps",
                columns: table => new
                {
                    ReferenceDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    EnrollmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Generation = table.Column<long>(type: "bigint", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    RootId = table.Column<Guid>(type: "uuid", nullable: true),
                    OperatorSessionHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    SourceDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ValidUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Withdrawn = table.Column<bool>(type: "boolean", nullable: false),
                    Ciphertext = table.Column<string>(type: "character varying(40000)", maxLength: 40000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewV2ProofSteps", x => x.ReferenceDigest);
                    table.CheckConstraint("CK_ReviewV2ProofSteps_Cipher", "length(\"Ciphertext\") BETWEEN 40 AND 40000");
                    table.CheckConstraint("CK_ReviewV2ProofSteps_Generation", "\"Generation\">0");
                    table.CheckConstraint("CK_ReviewV2ProofSteps_OperatorSessionHash", "\"OperatorSessionHash\" ~ '^[a-f0-9]{64}$'");
                    table.CheckConstraint("CK_ReviewV2ProofSteps_ReferenceDigest", "\"ReferenceDigest\" ~ '^[a-f0-9]{64}$'");
                    table.CheckConstraint("CK_ReviewV2ProofSteps_SourceDigest", "\"SourceDigest\" ~ '^[a-f0-9]{64}$'");
                    table.CheckConstraint("CK_V2Step_Kind", "(\"Kind\"=0 AND \"RootId\" IS NULL) OR (\"Kind\"=1 AND \"RootId\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_ReviewV2ProofSteps_ReviewEnrollments_EnrollmentId_Generation",
                        columns: x => new { x.EnrollmentId, x.Generation },
                        principalTable: "ReviewEnrollments",
                        principalColumns: new[] { "Id", "Generation" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewV2ProofSteps_ReviewV2ProofRoots_RootId",
                        column: x => x.RootId,
                        principalTable: "ReviewV2ProofRoots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewV2ProofSteps_ReviewV2Sessions_OperatorSessionHash",
                        column: x => x.OperatorSessionHash,
                        principalTable: "ReviewV2Sessions",
                        principalColumn: "SessionHash",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewV2Consumptions",
                columns: table => new
                {
                    ReferenceDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Payload = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewV2Consumptions", x => x.ReferenceDigest);
                    table.CheckConstraint("CK_ReviewV2Consumptions_ReferenceDigest", "\"ReferenceDigest\" ~ '^[a-f0-9]{64}$'");
                    table.ForeignKey(
                        name: "FK_ReviewV2Consumptions_ReviewV2LifecycleReceipts_OperationId",
                        column: x => x.OperationId,
                        principalTable: "ReviewV2LifecycleReceipts",
                        principalColumn: "OperationId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewV2Consumptions_ReviewV2ProofSteps_ReferenceDigest",
                        column: x => x.ReferenceDigest,
                        principalTable: "ReviewV2ProofSteps",
                        principalColumn: "ReferenceDigest",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2Challenges_EnrollmentId_Generation",
                table: "ReviewV2Challenges",
                columns: new[] { "EnrollmentId", "Generation" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2Challenges_OperatorSessionHash",
                table: "ReviewV2Challenges",
                column: "OperatorSessionHash");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2Consumptions_OperationId",
                table: "ReviewV2Consumptions",
                column: "OperationId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2Containments_EnrollmentId",
                table: "ReviewV2Containments",
                column: "EnrollmentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2Containments_EnrollmentId_Generation",
                table: "ReviewV2Containments",
                columns: new[] { "EnrollmentId", "Generation" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2DenialEffects_EnrollmentId_Generation",
                table: "ReviewV2DenialEffects",
                columns: new[] { "EnrollmentId", "Generation" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2DenialEffects_IdempotencyDigest",
                table: "ReviewV2DenialEffects",
                column: "IdempotencyDigest",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2DenialEffects_OperationId_Effect_DestinationCode",
                table: "ReviewV2DenialEffects",
                columns: new[] { "OperationId", "Effect", "DestinationCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2LifecycleReceipts_EnrollmentId_Generation_Revision",
                table: "ReviewV2LifecycleReceipts",
                columns: new[] { "EnrollmentId", "Generation", "Revision" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2LifecycleReceipts_EventId",
                table: "ReviewV2LifecycleReceipts",
                column: "EventId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2LifecycleReceipts_OperationId_EventId",
                table: "ReviewV2LifecycleReceipts",
                columns: new[] { "OperationId", "EventId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2LifecycleReceipts_ScopeId",
                table: "ReviewV2LifecycleReceipts",
                column: "ScopeId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2LifecycleSources_EnrollmentId_Generation",
                table: "ReviewV2LifecycleSources",
                columns: new[] { "EnrollmentId", "Generation" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2LifecycleStates_EnrollmentId_Generation",
                table: "ReviewV2LifecycleStates",
                columns: new[] { "EnrollmentId", "Generation" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2ProofRoots_CandidateSessionHash",
                table: "ReviewV2ProofRoots",
                column: "CandidateSessionHash");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2ProofRoots_ChallengeHash",
                table: "ReviewV2ProofRoots",
                column: "ChallengeHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2ProofRoots_EnrollmentId_Generation",
                table: "ReviewV2ProofRoots",
                columns: new[] { "EnrollmentId", "Generation" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2ProofSteps_EnrollmentId_Generation",
                table: "ReviewV2ProofSteps",
                columns: new[] { "EnrollmentId", "Generation" });

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2ProofSteps_OperatorSessionHash",
                table: "ReviewV2ProofSteps",
                column: "OperatorSessionHash");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2ProofSteps_RootId",
                table: "ReviewV2ProofSteps",
                column: "RootId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewV2Sessions_EnrollmentId_Generation",
                table: "ReviewV2Sessions",
                columns: new[] { "EnrollmentId", "Generation" });
            migrationBuilder.Sql(SchemaGuards);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN IF EXISTS (SELECT 1 FROM "ReviewV2Sessions") OR EXISTS (SELECT 1 FROM "ReviewV2SessionSecrets") OR EXISTS (SELECT 1 FROM "ReviewV2LifecycleSources") OR EXISTS (SELECT 1 FROM "ReviewV2Containments") OR EXISTS (SELECT 1 FROM "ReviewV2SubjectFences") OR EXISTS (SELECT 1 FROM "ReviewV2LifecycleStates") OR EXISTS (SELECT 1 FROM "ReviewV2Challenges") OR EXISTS (SELECT 1 FROM "ReviewV2ProofRoots") OR EXISTS (SELECT 1 FROM "ReviewV2ProofSteps") OR EXISTS (SELECT 1 FROM "ReviewV2LifecycleReceipts") OR EXISTS (SELECT 1 FROM "ReviewV2Consumptions") OR EXISTS (SELECT 1 FROM "ReviewV2DenialEffects") THEN
                  RAISE EXCEPTION 'Populated lifecycle history requires reviewed forward retention' USING ERRCODE='23514'; END IF; END $$;
                DROP TRIGGER "FenceV2LifecycleEnrollment" ON "ReviewEnrollments";
                """);

            migrationBuilder.DropTable(
                name: "ReviewV2Consumptions");

            migrationBuilder.DropTable(
                name: "ReviewV2Containments");

            migrationBuilder.DropTable(
                name: "ReviewV2DenialEffects");

            migrationBuilder.DropTable(
                name: "ReviewV2LifecycleSources");

            migrationBuilder.DropTable(
                name: "ReviewV2LifecycleStates");

            migrationBuilder.DropTable(
                name: "ReviewV2SessionSecrets");

            migrationBuilder.DropTable(
                name: "ReviewV2SubjectFences");

            migrationBuilder.DropTable(
                name: "ReviewV2ProofSteps");

            migrationBuilder.DropTable(
                name: "ReviewV2LifecycleReceipts");

            migrationBuilder.DropTable(
                name: "ReviewV2ProofRoots");

            migrationBuilder.DropTable(
                name: "ReviewV2Challenges");

            migrationBuilder.DropTable(
                name: "ReviewV2Sessions");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_ReviewEnrollments_Id_Generation",
                table: "ReviewEnrollments");
            migrationBuilder.Sql("DROP FUNCTION \"GuardReviewV2Private\"(); DROP FUNCTION \"GuardReviewV2Effect\"(); DROP FUNCTION \"ValidateReviewV2Lifecycle\"(); DROP FUNCTION \"GuardReviewV2Recovery\"(); DROP FUNCTION \"GuardReviewV2PrivateInsert\"();");
        }
    }
}
