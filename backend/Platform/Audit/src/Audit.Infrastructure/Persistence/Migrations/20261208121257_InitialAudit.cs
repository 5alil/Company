using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Audit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "AUDITLOG");

            migrationBuilder.CreateTable(
                name: "AUDIT_RECORDS",
                schema: "AUDITLOG",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CATEGORY = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    SERVICE = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    ACTION = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    CORRELATION_ID = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    CHANGES = table.Column<string>(type: "CLOB", nullable: false),
                    DETAILS = table.Column<string>(type: "CLOB", nullable: false),
                    OCCURRED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false),
                    RECEIVED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false),
                    SEQ = table.Column<long>(type: "NUMBER(19)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    ACTOR_NAME = table.Column<string>(type: "NVARCHAR2(300)", maxLength: 300, nullable: true),
                    ACTOR_TYPE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    ACTOR_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ENTITY_ID = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    ENTITY_LABEL = table.Column<string>(type: "NVARCHAR2(300)", maxLength: 300, nullable: true),
                    ENTITY_TYPE = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AUDIT_RECORDS", x => x.ID);
                    table.CheckConstraint("CK_AUDIT_RECORDS_CHANGES_JSON", "\"CHANGES\" IS JSON");
                    table.CheckConstraint("CK_AUDIT_RECORDS_DETAILS_JSON", "\"DETAILS\" IS JSON");
                });

            migrationBuilder.CreateTable(
                name: "INBOX_MESSAGES",
                schema: "AUDITLOG",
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
                name: "USERS",
                schema: "AUDITLOG",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_NAME = table.Column<string>(type: "NVARCHAR2(256)", maxLength: 256, nullable: false),
                    EMAIL = table.Column<string>(type: "NVARCHAR2(256)", maxLength: 256, nullable: false),
                    DISPLAY_NAME = table.Column<string>(type: "NVARCHAR2(256)", maxLength: 256, nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    LAST_EVENT_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USERS", x => x.ID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_RECORDS_ACTION",
                schema: "AUDITLOG",
                table: "AUDIT_RECORDS",
                columns: new[] { "CATEGORY", "ACTION", "OCCURRED_AT_UTC" });

            // Not in the model: EF Core cannot declare indexes on complex-property columns (see AuditRecordConfiguration).
            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_RECORDS_ACTOR",
                schema: "AUDITLOG",
                table: "AUDIT_RECORDS",
                columns: new[] { "ACTOR_ID", "OCCURRED_AT_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_RECORDS_ENTITY",
                schema: "AUDITLOG",
                table: "AUDIT_RECORDS",
                columns: new[] { "SERVICE", "ENTITY_TYPE", "ENTITY_ID", "OCCURRED_AT_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_RECORDS_CORRELATION",
                schema: "AUDITLOG",
                table: "AUDIT_RECORDS",
                column: "CORRELATION_ID");

            migrationBuilder.CreateIndex(
                name: "IX_AUDIT_RECORDS_OCCURRED",
                schema: "AUDITLOG",
                table: "AUDIT_RECORDS",
                columns: new[] { "OCCURRED_AT_UTC", "SEQ" },
                unique: true,
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_USERS_USER_NAME",
                schema: "AUDITLOG",
                table: "USERS",
                column: "USER_NAME");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AUDIT_RECORDS",
                schema: "AUDITLOG");

            migrationBuilder.DropTable(
                name: "INBOX_MESSAGES",
                schema: "AUDITLOG");

            migrationBuilder.DropTable(
                name: "USERS",
                schema: "AUDITLOG");
        }
    }
}
