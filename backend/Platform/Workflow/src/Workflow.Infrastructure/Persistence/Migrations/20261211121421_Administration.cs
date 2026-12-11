using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Workflow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Administration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "BUSINESS_TIME",
                schema: "WORKFLOW",
                table: "TIMERS",
                type: "BOOLEAN",
                nullable: false,
                defaultValue: false);

            ToLongText(migrationBuilder, "TASKS", "INPUTS", required: false);

            ToLongText(migrationBuilder, "KEPT_MESSAGES", "PAYLOAD", required: true);

            ToLongText(migrationBuilder, "JOBS", "RESULT", required: false);

            ToLongText(migrationBuilder, "JOBS", "INPUT", required: true);

            ToLongText(migrationBuilder, "HISTORY", "INPUTS", required: false);

            ToLongText(migrationBuilder, "HISTORY", "DETAILS", required: false);

            ToLongText(migrationBuilder, "DEFINITIONS", "DOCUMENT", required: true);

            ToLongText(migrationBuilder, "CASES", "STEP_ACTORS", required: true);

            ToLongText(migrationBuilder, "CASES", "PARTICIPANTS", required: true);

            ToLongText(migrationBuilder, "CASES", "DATA", required: true);

            ToLongText(migrationBuilder, "CASES", "ARRIVALS", required: true);

            migrationBuilder.CreateTable(
                name: "CALENDARS",
                schema: "WORKFLOW",
                columns: table => new
                {
                    OWNER = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    CODE = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    TIME_ZONE = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    WORK_WEEK = table.Column<string>(type: "NCLOB", nullable: false),
                    WORK_DAYS = table.Column<string>(type: "NCLOB", nullable: false),
                    UPDATED_AT = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false),
                    UPDATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ROW_VERSION = table.Column<long>(type: "NUMBER(19)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CALENDARS", x => new { x.OWNER, x.CODE });
                });

            migrationBuilder.CreateTable(
                name: "SETTINGS",
                schema: "WORKFLOW",
                columns: table => new
                {
                    OWNER = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    SETTING_KEY = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    SCOPE = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    SETTING_VALUE = table.Column<string>(type: "NVARCHAR2(2000)", maxLength: 2000, nullable: false),
                    UPDATED_AT = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false),
                    UPDATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ROW_VERSION = table.Column<long>(type: "NUMBER(19)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SETTINGS", x => new { x.OWNER, x.SETTING_KEY, x.SCOPE });
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CALENDARS",
                schema: "WORKFLOW");

            migrationBuilder.DropTable(
                name: "SETTINGS",
                schema: "WORKFLOW");

            migrationBuilder.DropColumn(
                name: "BUSINESS_TIME",
                schema: "WORKFLOW",
                table: "TIMERS");

            ToShortText(migrationBuilder, "TASKS", "INPUTS", required: false);

            ToShortText(migrationBuilder, "KEPT_MESSAGES", "PAYLOAD", required: true);

            ToShortText(migrationBuilder, "JOBS", "RESULT", required: false);

            ToShortText(migrationBuilder, "JOBS", "INPUT", required: true);

            ToShortText(migrationBuilder, "HISTORY", "INPUTS", required: false);

            ToShortText(migrationBuilder, "HISTORY", "DETAILS", required: false);

            ToShortText(migrationBuilder, "DEFINITIONS", "DOCUMENT", required: true);

            ToShortText(migrationBuilder, "CASES", "STEP_ACTORS", required: true);

            ToShortText(migrationBuilder, "CASES", "PARTICIPANTS", required: true);

            ToShortText(migrationBuilder, "CASES", "DATA", required: true);

            ToShortText(migrationBuilder, "CASES", "ARRIVALS", required: true);
        }

        /// <summary>
        /// Oracle does not change a column from NVARCHAR2 to NCLOB in place: a new column takes the values and then
        /// the name. Texts with no length of their own (a document, the variables of a case, a payload) were cut at
        /// 2000 characters before this.
        /// </summary>
        private static void ToLongText(MigrationBuilder migrationBuilder, string table, string column, bool required)
        {
            var name = $"\"WORKFLOW\".\"{table}\"";
            migrationBuilder.Sql($"ALTER TABLE {name} ADD (\"{column}_L\" NCLOB)");
            migrationBuilder.Sql($"UPDATE {name} SET \"{column}_L\" = \"{column}\"");
            migrationBuilder.Sql($"ALTER TABLE {name} DROP COLUMN \"{column}\"");
            migrationBuilder.Sql($"ALTER TABLE {name} RENAME COLUMN \"{column}_L\" TO \"{column}\"");
            if (required)
            {
                migrationBuilder.Sql($"ALTER TABLE {name} MODIFY (\"{column}\" NOT NULL)");
            }
        }

        /// <summary>The way back; what is longer than 2000 characters is cut.</summary>
        private static void ToShortText(MigrationBuilder migrationBuilder, string table, string column, bool required)
        {
            var name = $"\"WORKFLOW\".\"{table}\"";
            migrationBuilder.Sql($"ALTER TABLE {name} ADD (\"{column}_S\" NVARCHAR2(2000))");
            migrationBuilder.Sql($"UPDATE {name} SET \"{column}_S\" = TO_NCHAR(DBMS_LOB.SUBSTR(\"{column}\", 2000, 1))");
            migrationBuilder.Sql($"ALTER TABLE {name} DROP COLUMN \"{column}\"");
            migrationBuilder.Sql($"ALTER TABLE {name} RENAME COLUMN \"{column}_S\" TO \"{column}\"");
            if (required)
            {
                migrationBuilder.Sql($"ALTER TABLE {name} MODIFY (\"{column}\" NOT NULL)");
            }
        }
    }
}
