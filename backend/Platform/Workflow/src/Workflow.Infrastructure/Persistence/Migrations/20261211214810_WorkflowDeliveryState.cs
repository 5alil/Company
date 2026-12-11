using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Workflow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WorkflowDeliveryState : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DEFERRED_FOR_CASE_ID",
                schema: "WORKFLOW",
                table: "KEPT_MESSAGES",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "JOB_EVENT_SEQ",
                schema: "WORKFLOW",
                table: "CASES",
                type: "NUMBER(19)",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "TASK_EVENT_SEQ",
                schema: "WORKFLOW",
                table: "CASES",
                type: "NUMBER(19)",
                nullable: false,
                defaultValue: 0L);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DEFERRED_FOR_CASE_ID",
                schema: "WORKFLOW",
                table: "KEPT_MESSAGES");

            migrationBuilder.DropColumn(
                name: "JOB_EVENT_SEQ",
                schema: "WORKFLOW",
                table: "CASES");

            migrationBuilder.DropColumn(
                name: "TASK_EVENT_SEQ",
                schema: "WORKFLOW",
                table: "CASES");
        }
    }
}
