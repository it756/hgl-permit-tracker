using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EmployeeVisaManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddEmployeeSheetProposals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EmployeeSheetProposals",
                schema: "public",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ProposalKey = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    EmployeeId = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    EmployeeRecordId = table.Column<Guid>(type: "uuid", nullable: true),
                    SheetRowNumber = table.Column<int>(type: "integer", nullable: true),
                    DatabaseValuesJson = table.Column<string>(type: "jsonb", nullable: true),
                    ProposedValuesJson = table.Column<string>(type: "jsonb", nullable: true),
                    LatestDatabaseValuesJson = table.Column<string>(type: "jsonb", nullable: true),
                    LatestProposedValuesJson = table.Column<string>(type: "jsonb", nullable: true),
                    DatabaseFingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    ProposedFingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    LatestDatabaseFingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    LatestProposedFingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    SnapshotHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    LatestSnapshotHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    DetectedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastDetectedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReviewedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ReviewNote = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmployeeSheetProposals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EmployeeSheetProposals_AspNetUsers_ReviewedByUserId",
                        column: x => x.ReviewedByUserId,
                        principalSchema: "identity",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EmployeeSheetProposals_Employees_EmployeeRecordId",
                        column: x => x.EmployeeRecordId,
                        principalSchema: "public",
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeSheetProposals_EmployeeId_Type_Status",
                schema: "public",
                table: "EmployeeSheetProposals",
                columns: new[] { "EmployeeId", "Type", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeSheetProposals_EmployeeRecordId",
                schema: "public",
                table: "EmployeeSheetProposals",
                column: "EmployeeRecordId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeSheetProposals_ProposalKey",
                schema: "public",
                table: "EmployeeSheetProposals",
                column: "ProposalKey",
                unique: true,
                filter: "\"Status\" IN ('PendingReview', 'NeedsReview')");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeSheetProposals_ReviewedByUserId",
                schema: "public",
                table: "EmployeeSheetProposals",
                column: "ReviewedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeSheetProposals_Status_DetectedAt",
                schema: "public",
                table: "EmployeeSheetProposals",
                columns: new[] { "Status", "DetectedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EmployeeSheetProposals",
                schema: "public");
        }
    }
}
