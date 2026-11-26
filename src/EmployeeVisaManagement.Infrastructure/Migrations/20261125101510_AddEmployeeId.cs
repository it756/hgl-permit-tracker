using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EmployeeVisaManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddEmployeeId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "EmployeeIdSequence",
                schema: "public");

            migrationBuilder.AddColumn<string>(
                name: "EmployeeId",
                schema: "public",
                table: "Employees",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.Sql(
                """
                WITH ranked_employees AS (
                    SELECT "Id", ROW_NUMBER() OVER (ORDER BY "CreatedAt", "Id") AS sequence_number
                    FROM public."Employees"
                )
                UPDATE public."Employees" AS employee
                SET "EmployeeId" = 'HGL' || ranked_employees.sequence_number::text
                FROM ranked_employees
                WHERE employee."Id" = ranked_employees."Id";

                SELECT setval(
                    'public."EmployeeIdSequence"'::regclass,
                    GREATEST((SELECT COUNT(*) FROM public."Employees"), 1),
                    EXISTS (SELECT 1 FROM public."Employees")
                );
                """);

            migrationBuilder.AlterColumn<string>(
                name: "EmployeeId",
                schema: "public",
                table: "Employees",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Employees_EmployeeId",
                schema: "public",
                table: "Employees",
                column: "EmployeeId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Employees_EmployeeId",
                schema: "public",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "EmployeeId",
                schema: "public",
                table: "Employees");

            migrationBuilder.DropSequence(
                name: "EmployeeIdSequence",
                schema: "public");
        }
    }
}
