using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inventory.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRowVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "ROW_VERSION",
                schema: "INVENTORY",
                table: "WAREHOUSES",
                type: "NUMBER(19)",
                nullable: false,
                // Existing rows start at version 1, like new ones (round-2 B-01).
                defaultValue: 1L);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ROW_VERSION",
                schema: "INVENTORY",
                table: "WAREHOUSES");
        }
    }
}
