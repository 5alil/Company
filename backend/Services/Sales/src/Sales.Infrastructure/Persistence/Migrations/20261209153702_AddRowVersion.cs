using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sales.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRowVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "ROW_VERSION",
                schema: "SALES",
                table: "CUSTOMERS",
                type: "NUMBER(19)",
                nullable: false,
                // Existing rows start at version 1, like new ones (round-2 B-01).
                defaultValue: 1L);

            // Round-2 B-01: two pods could both pass "email not taken" and save the same email; the index refuses the
            // second (409 Conflict.Duplicate). Emails are stored lower-case. Not in the model (EMAIL is a complex
            // property), so later migrations leave it alone.
            migrationBuilder.CreateIndex(
                name: "UX_CUSTOMERS_EMAIL",
                schema: "SALES",
                table: "CUSTOMERS",
                column: "EMAIL",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_CUSTOMERS_EMAIL",
                schema: "SALES",
                table: "CUSTOMERS");

            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                schema: "SALES",
                table: "CUSTOMERS");
        }
    }
}
