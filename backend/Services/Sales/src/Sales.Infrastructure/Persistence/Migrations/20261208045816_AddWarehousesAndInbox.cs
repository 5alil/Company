using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sales.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWarehousesAndInbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DEFAULT_WAREHOUSE_ID",
                schema: "SALES",
                table: "CUSTOMERS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "INBOX_MESSAGES",
                schema: "SALES",
                columns: table => new
                {
                    MESSAGE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TOPIC = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    EVENT_TYPE = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    HANDLED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_INBOX_MESSAGES", x => x.MESSAGE_ID);
                });

            migrationBuilder.CreateTable(
                name: "WAREHOUSES",
                schema: "SALES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CODE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    NAME = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    LOCATION = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    LAST_EVENT_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false),
                    SYNCED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WAREHOUSES", x => x.ID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMERS_DEFAULT_WAREHOUSE_ID",
                schema: "SALES",
                table: "CUSTOMERS",
                column: "DEFAULT_WAREHOUSE_ID");

            migrationBuilder.AddForeignKey(
                name: "FK_CUSTOMERS_DEFAULT_WAREHOUSE",
                schema: "SALES",
                table: "CUSTOMERS",
                column: "DEFAULT_WAREHOUSE_ID",
                principalSchema: "SALES",
                principalTable: "WAREHOUSES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CUSTOMERS_DEFAULT_WAREHOUSE",
                schema: "SALES",
                table: "CUSTOMERS");

            migrationBuilder.DropTable(
                name: "INBOX_MESSAGES",
                schema: "SALES");

            migrationBuilder.DropTable(
                name: "WAREHOUSES",
                schema: "SALES");

            migrationBuilder.DropIndex(
                name: "IX_CUSTOMERS_DEFAULT_WAREHOUSE_ID",
                schema: "SALES",
                table: "CUSTOMERS");

            migrationBuilder.DropColumn(
                name: "DEFAULT_WAREHOUSE_ID",
                schema: "SALES",
                table: "CUSTOMERS");
        }
    }
}
