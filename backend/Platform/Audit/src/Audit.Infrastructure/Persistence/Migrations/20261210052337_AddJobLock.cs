using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Audit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddJobLock : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "JOB_LOCK",
                schema: "AUDITLOG",
                columns: table => new
                {
                    NAME = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    LOCKED_BY = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    LAST_RUN_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JOB_LOCK", x => x.NAME);
                });

            migrationBuilder.InsertData(
                schema: "AUDITLOG",
                table: "JOB_LOCK",
                columns: new[] { "NAME", "LAST_RUN_UTC", "LOCKED_BY" },
                values: new object[] { "audit-retention", null, null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "JOB_LOCK",
                schema: "AUDITLOG");
        }
    }
}
