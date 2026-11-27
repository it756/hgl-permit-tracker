using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EmployeeVisaManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddArchiveOnMissingSheetApproval : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ArchivedAt",
                schema: "public",
                table: "Employees",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ArchivedByUserId",
                schema: "public",
                table: "Employees",
                type: "character varying(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Employees_ArchivedByUserId",
                schema: "public",
                table: "Employees",
                column: "ArchivedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_Employees_AspNetUsers_ArchivedByUserId",
                schema: "public",
                table: "Employees",
                column: "ArchivedByUserId",
                principalSchema: "identity",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Employees_AspNetUsers_ArchivedByUserId",
                schema: "public",
                table: "Employees");

            migrationBuilder.DropIndex(
                name: "IX_Employees_ArchivedByUserId",
                schema: "public",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "ArchivedAt",
                schema: "public",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "ArchivedByUserId",
                schema: "public",
                table: "Employees");
        }
    }
}
