using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuthZ.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialAuthZ : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "AUTHZ");

            migrationBuilder.CreateTable(
                name: "INBOX_MESSAGES",
                schema: "AUTHZ",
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
                name: "OUTBOX_MESSAGES",
                schema: "AUTHZ",
                columns: table => new
                {
                    ID = table.Column<long>(type: "NUMBER(19)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    MESSAGE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TOPIC = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    MESSAGE_KEY = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    EVENT_TYPE = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    PAYLOAD = table.Column<string>(type: "NCLOB", nullable: false),
                    OCCURRED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false),
                    PROCESSED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true),
                    ATTEMPTS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LAST_ERROR = table.Column<string>(type: "NVARCHAR2(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OUTBOX_MESSAGES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "PERMISSION_SERVICES",
                schema: "AUTHZ",
                columns: table => new
                {
                    SERVICE = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    MANIFEST_VERSION = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    MANIFEST_PUBLISHED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false),
                    LAST_MANIFEST_RECEIVED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PERMISSION_SERVICES", x => x.SERVICE);
                });

            migrationBuilder.CreateTable(
                name: "ROLES",
                schema: "AUTHZ",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    NORMALIZED_NAME = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
                    IS_SYSTEM = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    CREATED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false),
                    UPDATED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ROLES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "USERS",
                schema: "AUTHZ",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_NAME = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    EMAIL = table.Column<string>(type: "NVARCHAR2(254)", maxLength: 254, nullable: false),
                    DISPLAY_NAME = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    IS_EXTERNAL = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    REGISTERED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false),
                    LAST_EVENT_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false),
                    PERMISSIONS_VERSION = table.Column<long>(type: "NUMBER(19)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USERS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "PERMISSIONS",
                schema: "AUTHZ",
                columns: table => new
                {
                    CODE = table.Column<string>(type: "NVARCHAR2(150)", maxLength: 150, nullable: false),
                    DISPLAY_NAME_EN = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    DISPLAY_NAME_AR = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    DESCRIPTION_EN = table.Column<string>(type: "NVARCHAR2(1000)", maxLength: 1000, nullable: true),
                    DESCRIPTION_AR = table.Column<string>(type: "NVARCHAR2(1000)", maxLength: 1000, nullable: true),
                    IS_DEPRECATED = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    DEPRECATED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true),
                    LAST_SEEN_VERSION = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    SERVICE = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PERMISSIONS", x => x.CODE);
                    table.ForeignKey(
                        name: "FK_PERMISSIONS_SERVICE",
                        column: x => x.SERVICE,
                        principalSchema: "AUTHZ",
                        principalTable: "PERMISSION_SERVICES",
                        principalColumn: "SERVICE",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ROLE_PERMISSIONS",
                schema: "AUTHZ",
                columns: table => new
                {
                    PERMISSION_CODE = table.Column<string>(type: "NVARCHAR2(150)", maxLength: 150, nullable: false),
                    ROLE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ROLE_PERMISSIONS", x => new { x.ROLE_ID, x.PERMISSION_CODE });
                    table.ForeignKey(
                        name: "FK_ROLE_PERMISSIONS_ROLE",
                        column: x => x.ROLE_ID,
                        principalSchema: "AUTHZ",
                        principalTable: "ROLES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "USER_ROLES",
                schema: "AUTHZ",
                columns: table => new
                {
                    ROLE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ASSIGNED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ASSIGNED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USER_ROLES", x => new { x.USER_ID, x.ROLE_ID });
                    table.ForeignKey(
                        name: "FK_USER_ROLES_ROLE",
                        column: x => x.ROLE_ID,
                        principalSchema: "AUTHZ",
                        principalTable: "ROLES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_USER_ROLES_USER",
                        column: x => x.USER_ID,
                        principalSchema: "AUTHZ",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OUTBOX_MESSAGES_PENDING",
                schema: "AUTHZ",
                table: "OUTBOX_MESSAGES",
                columns: new[] { "PROCESSED_AT_UTC", "ID" });

            migrationBuilder.CreateIndex(
                name: "UX_OUTBOX_MESSAGES_MESSAGE_ID",
                schema: "AUTHZ",
                table: "OUTBOX_MESSAGES",
                column: "MESSAGE_ID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PERMISSIONS_SERVICE",
                schema: "AUTHZ",
                table: "PERMISSIONS",
                column: "SERVICE");

            migrationBuilder.CreateIndex(
                name: "UX_ROLES_NORMALIZED_NAME",
                schema: "AUTHZ",
                table: "ROLES",
                column: "NORMALIZED_NAME",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_USER_ROLES_ROLE_ID",
                schema: "AUTHZ",
                table: "USER_ROLES",
                column: "ROLE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USERS_USER_NAME",
                schema: "AUTHZ",
                table: "USERS",
                column: "USER_NAME");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "INBOX_MESSAGES",
                schema: "AUTHZ");

            migrationBuilder.DropTable(
                name: "OUTBOX_MESSAGES",
                schema: "AUTHZ");

            migrationBuilder.DropTable(
                name: "PERMISSIONS",
                schema: "AUTHZ");

            migrationBuilder.DropTable(
                name: "ROLE_PERMISSIONS",
                schema: "AUTHZ");

            migrationBuilder.DropTable(
                name: "USER_ROLES",
                schema: "AUTHZ");

            migrationBuilder.DropTable(
                name: "PERMISSION_SERVICES",
                schema: "AUTHZ");

            migrationBuilder.DropTable(
                name: "ROLES",
                schema: "AUTHZ");

            migrationBuilder.DropTable(
                name: "USERS",
                schema: "AUTHZ");
        }
    }
}
