using EmployeeVisaManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EmployeeVisaManagement.Infrastructure.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261201125000_RepairEmployeeIdSequence")]
public partial class RepairEmployeeIdSequence : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            SELECT pg_advisory_xact_lock(2026120101);

            DO $repair$
            DECLARE
                current_value bigint;
                current_is_called boolean;
                highest_employee_id numeric;
            BEGIN
                SELECT last_value, is_called
                INTO current_value, current_is_called
                FROM public."EmployeeIdSequence";

                SELECT MAX(
                    CASE
                        WHEN "EmployeeId" ~ '^HGL[0-9]+$' THEN
                            CASE
                                WHEN SUBSTRING("EmployeeId" FROM 4)::numeric <= 9223372036854775807
                                THEN SUBSTRING("EmployeeId" FROM 4)::numeric
                            END
                    END
                )
                INTO highest_employee_id
                FROM public."Employees";

                IF highest_employee_id IS NOT NULL AND
                   (highest_employee_id > current_value OR
                    (highest_employee_id = current_value AND NOT current_is_called)) THEN
                    PERFORM setval(
                        'public."EmployeeIdSequence"'::regclass,
                        highest_employee_id::bigint,
                        true);
                END IF;
            END
            $repair$;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
    }
}
