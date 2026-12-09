using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOutboxLock : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OUTBOX_LOCK",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LOCKED_BY = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    LOCKED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OUTBOX_LOCK", x => x.ID);
                });

            migrationBuilder.InsertData(
                schema: "IDENTITY",
                table: "OUTBOX_LOCK",
                columns: new[] { "ID", "LOCKED_AT_UTC", "LOCKED_BY" },
                values: new object[] { 1, null, null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OUTBOX_LOCK",
                schema: "IDENTITY");
        }
    }
}
