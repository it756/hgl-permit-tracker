using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EmployeeVisaManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class EnforceSingleActiveRefreshTokenPerUser : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                UPDATE identity."RefreshToken"
                SET "UpdatedAt" = NULL
                WHERE "UpdatedAt" = '-infinity'::timestamp with time zone;

                UPDATE identity."RefreshToken"
                SET "RevokedAt" = now(), "UpdatedAt" = now()
                WHERE "RevokedAt" IS NULL
                  AND "ExpiresAt" <= now();

                WITH ranked_active_tokens AS (
                    SELECT "Id",
                           ROW_NUMBER() OVER (
                               PARTITION BY "UserId"
                               ORDER BY "CreatedAt" DESC, "Id" DESC
                           ) AS token_rank
                    FROM identity."RefreshToken"
                    WHERE "RevokedAt" IS NULL
                )
                UPDATE identity."RefreshToken" AS token
                SET "RevokedAt" = now(), "UpdatedAt" = now()
                FROM ranked_active_tokens
                WHERE token."Id" = ranked_active_tokens."Id"
                  AND ranked_active_tokens.token_rank > 1;
                """);

            migrationBuilder.DropIndex(
                name: "IX_RefreshToken_UserId",
                schema: "identity",
                table: "RefreshToken");

            migrationBuilder.CreateIndex(
                name: "IX_RefreshToken_UserId_Active",
                schema: "identity",
                table: "RefreshToken",
                column: "UserId",
                unique: true,
                filter: "\"RevokedAt\" IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RefreshToken_UserId_Active",
                schema: "identity",
                table: "RefreshToken");

            migrationBuilder.CreateIndex(
                name: "IX_RefreshToken_UserId",
                schema: "identity",
                table: "RefreshToken",
                column: "UserId");
        }
    }
}
