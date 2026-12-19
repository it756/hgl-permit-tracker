using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EmployeeVisaManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddVisaExpiryNotificationDeliveryTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ClaimId",
                schema: "public",
                table: "Notifications",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ClaimedAt",
                schema: "public",
                table: "Notifications",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeliveryStatus",
                schema: "public",
                table: "Notifications",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Pending");

            migrationBuilder.AddColumn<int>(
                name: "FailureCount",
                schema: "public",
                table: "Notifications",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastAttemptAt",
                schema: "public",
                table: "Notifications",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastFailure",
                schema: "public",
                table: "Notifications",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LeaseUntil",
                schema: "public",
                table: "Notifications",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE public."Notifications"
                SET "DeliveryStatus" = CASE
                    WHEN "EmailSentAt" IS NOT NULL THEN 'Sent'
                    ELSE 'Pending'
                END;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_UserId_Type_DeliveryStatus_LeaseUntil",
                schema: "public",
                table: "Notifications",
                columns: new[] { "UserId", "Type", "DeliveryStatus", "LeaseUntil" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Notifications_UserId_Type_DeliveryStatus_LeaseUntil",
                schema: "public",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "ClaimId",
                schema: "public",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "ClaimedAt",
                schema: "public",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "DeliveryStatus",
                schema: "public",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "FailureCount",
                schema: "public",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "LastAttemptAt",
                schema: "public",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "LastFailure",
                schema: "public",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "LeaseUntil",
                schema: "public",
                table: "Notifications");
        }
    }
}
