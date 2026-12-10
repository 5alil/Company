using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inventory.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddIdempotencyKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "IDEMPOTENCY_KEYS",
                schema: "INVENTORY",
                columns: table => new
                {
                    KEY_HASH = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    FINGERPRINT = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CREATED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false),
                    RESPONSE_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    CONTENT_TYPE = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    LOCATION = table.Column<string>(type: "NVARCHAR2(2000)", maxLength: 2000, nullable: true),
                    BODY = table.Column<byte[]>(type: "BLOB", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IDEMPOTENCY_KEYS", x => x.KEY_HASH);
                });

            migrationBuilder.CreateIndex(
                name: "IX_IDEMPOTENCY_KEYS_EXPIRES",
                schema: "INVENTORY",
                table: "IDEMPOTENCY_KEYS",
                column: "EXPIRES_AT_UTC");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IDEMPOTENCY_KEYS",
                schema: "INVENTORY");
        }
    }
}
