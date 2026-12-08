using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "IDENTITY");

            migrationBuilder.CreateTable(
                name: "OIDC_APPLICATIONS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<string>(type: "NVARCHAR2(450)", nullable: false),
                    APPLICATION_TYPE = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    CLIENT_ID = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    CLIENT_SECRET = table.Column<string>(type: "NCLOB", nullable: true),
                    CLIENT_TYPE = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    CONCURRENCY_TOKEN = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    CONSENT_TYPE = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    DISPLAY_NAME = table.Column<string>(type: "NCLOB", nullable: true),
                    DISPLAY_NAMES = table.Column<string>(type: "NCLOB", nullable: true),
                    JSON_WEB_KEY_SET = table.Column<string>(type: "NCLOB", nullable: true),
                    PERMISSIONS = table.Column<string>(type: "NCLOB", nullable: true),
                    POST_LOGOUT_REDIRECT_URIS = table.Column<string>(type: "NCLOB", nullable: true),
                    PROPERTIES = table.Column<string>(type: "NCLOB", nullable: true),
                    REDIRECT_URIS = table.Column<string>(type: "NCLOB", nullable: true),
                    REQUIREMENTS = table.Column<string>(type: "NCLOB", nullable: true),
                    SETTINGS = table.Column<string>(type: "NCLOB", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OIDC_APPLICATIONS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "OIDC_SCOPES",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<string>(type: "NVARCHAR2(450)", nullable: false),
                    CONCURRENCY_TOKEN = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    DESCRIPTION = table.Column<string>(type: "NCLOB", nullable: true),
                    DESCRIPTIONS = table.Column<string>(type: "NCLOB", nullable: true),
                    DISPLAY_NAME = table.Column<string>(type: "NCLOB", nullable: true),
                    DISPLAY_NAMES = table.Column<string>(type: "NCLOB", nullable: true),
                    NAME = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    PROPERTIES = table.Column<string>(type: "NCLOB", nullable: true),
                    RESOURCES = table.Column<string>(type: "NCLOB", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OIDC_SCOPES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "OUTBOX_MESSAGES",
                schema: "IDENTITY",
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
                name: "USERS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_NAME = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    EMAIL = table.Column<string>(type: "NVARCHAR2(254)", maxLength: 254, nullable: false),
                    DISPLAY_NAME = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    STATUS = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    SOURCE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    CREATED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false),
                    UPDATED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true),
                    LAST_SIGN_IN_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USERS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "OIDC_AUTHORIZATIONS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<string>(type: "NVARCHAR2(450)", nullable: false),
                    APPLICATION_ID = table.Column<string>(type: "NVARCHAR2(450)", nullable: true),
                    CONCURRENCY_TOKEN = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    CREATION_DATE = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true),
                    PROPERTIES = table.Column<string>(type: "NCLOB", nullable: true),
                    SCOPES = table.Column<string>(type: "NCLOB", nullable: true),
                    STATUS = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    SUBJECT = table.Column<string>(type: "NVARCHAR2(400)", maxLength: 400, nullable: true),
                    TYPE = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OIDC_AUTHORIZATIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_OIDC_AUTHORIZATIONS_OIDC_APPLICATIONS_APPLICATION_ID",
                        column: x => x.APPLICATION_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "OIDC_APPLICATIONS",
                        principalColumn: "ID");
                });

            migrationBuilder.CreateTable(
                name: "EXTERNAL_LOGINS",
                schema: "IDENTITY",
                columns: table => new
                {
                    PROVIDER = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    SUBJECT = table.Column<string>(type: "NVARCHAR2(400)", maxLength: 400, nullable: false),
                    LINKED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EXTERNAL_LOGINS", x => new { x.PROVIDER, x.SUBJECT });
                    table.ForeignKey(
                        name: "FK_EXTERNAL_LOGINS_USER",
                        column: x => x.USER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LOCAL_CREDENTIALS",
                schema: "IDENTITY",
                columns: table => new
                {
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PASSWORD_HASH = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: false),
                    MUST_CHANGE_PASSWORD = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    FAILED_ATTEMPTS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LOCKOUT_END_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true),
                    PASSWORD_CHANGED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LOCAL_CREDENTIALS", x => x.USER_ID);
                    table.ForeignKey(
                        name: "FK_LOCAL_CREDENTIALS_USER",
                        column: x => x.USER_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OIDC_TOKENS",
                schema: "IDENTITY",
                columns: table => new
                {
                    ID = table.Column<string>(type: "NVARCHAR2(450)", nullable: false),
                    APPLICATION_ID = table.Column<string>(type: "NVARCHAR2(450)", nullable: true),
                    AUTHORIZATION_ID = table.Column<string>(type: "NVARCHAR2(450)", nullable: true),
                    CONCURRENCY_TOKEN = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    CREATION_DATE = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true),
                    EXPIRATION_DATE = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true),
                    PAYLOAD = table.Column<string>(type: "NCLOB", nullable: true),
                    PROPERTIES = table.Column<string>(type: "NCLOB", nullable: true),
                    REDEMPTION_DATE = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true),
                    REFERENCE_ID = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    STATUS = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    SUBJECT = table.Column<string>(type: "NVARCHAR2(400)", maxLength: 400, nullable: true),
                    TYPE = table.Column<string>(type: "NVARCHAR2(150)", maxLength: 150, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OIDC_TOKENS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_OIDC_TOKENS_OIDC_APPLICATIONS_APPLICATION_ID",
                        column: x => x.APPLICATION_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "OIDC_APPLICATIONS",
                        principalColumn: "ID");
                    table.ForeignKey(
                        name: "FK_OIDC_TOKENS_OIDC_AUTHORIZATIONS_AUTHORIZATION_ID",
                        column: x => x.AUTHORIZATION_ID,
                        principalSchema: "IDENTITY",
                        principalTable: "OIDC_AUTHORIZATIONS",
                        principalColumn: "ID");
                });

            migrationBuilder.CreateIndex(
                name: "IX_EXTERNAL_LOGINS_USER_ID",
                schema: "IDENTITY",
                table: "EXTERNAL_LOGINS",
                column: "USER_ID");

            migrationBuilder.CreateIndex(
                name: "IX_OIDC_APPLICATIONS_CLIENT_ID",
                schema: "IDENTITY",
                table: "OIDC_APPLICATIONS",
                column: "CLIENT_ID",
                unique: true,
                filter: "\"CLIENT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OIDC_AUTHORIZATIONS_APPLICATION_ID_STATUS_SUBJECT_TYPE",
                schema: "IDENTITY",
                table: "OIDC_AUTHORIZATIONS",
                columns: new[] { "APPLICATION_ID", "STATUS", "SUBJECT", "TYPE" });

            migrationBuilder.CreateIndex(
                name: "IX_OIDC_SCOPES_NAME",
                schema: "IDENTITY",
                table: "OIDC_SCOPES",
                column: "NAME",
                unique: true,
                filter: "\"NAME\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OIDC_TOKENS_APPLICATION_ID_STATUS_SUBJECT_TYPE",
                schema: "IDENTITY",
                table: "OIDC_TOKENS",
                columns: new[] { "APPLICATION_ID", "STATUS", "SUBJECT", "TYPE" });

            migrationBuilder.CreateIndex(
                name: "IX_OIDC_TOKENS_AUTHORIZATION_ID",
                schema: "IDENTITY",
                table: "OIDC_TOKENS",
                column: "AUTHORIZATION_ID");

            migrationBuilder.CreateIndex(
                name: "IX_OIDC_TOKENS_REFERENCE_ID",
                schema: "IDENTITY",
                table: "OIDC_TOKENS",
                column: "REFERENCE_ID",
                unique: true,
                filter: "\"REFERENCE_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OUTBOX_MESSAGES_PENDING",
                schema: "IDENTITY",
                table: "OUTBOX_MESSAGES",
                columns: new[] { "PROCESSED_AT_UTC", "ID" });

            migrationBuilder.CreateIndex(
                name: "UX_OUTBOX_MESSAGES_MESSAGE_ID",
                schema: "IDENTITY",
                table: "OUTBOX_MESSAGES",
                column: "MESSAGE_ID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_USERS_EMAIL",
                schema: "IDENTITY",
                table: "USERS",
                column: "EMAIL",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_USERS_USER_NAME",
                schema: "IDENTITY",
                table: "USERS",
                column: "USER_NAME",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EXTERNAL_LOGINS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "LOCAL_CREDENTIALS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "OIDC_SCOPES",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "OIDC_TOKENS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "OUTBOX_MESSAGES",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "USERS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "OIDC_AUTHORIZATIONS",
                schema: "IDENTITY");

            migrationBuilder.DropTable(
                name: "OIDC_APPLICATIONS",
                schema: "IDENTITY");
        }
    }
}
