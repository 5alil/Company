using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuthZ.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOutboxTraceParent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TRACE_PARENT",
                schema: "AUTHZ",
                table: "OUTBOX_MESSAGES",
                type: "VARCHAR2(55)",
                unicode: false,
                maxLength: 55,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TRACE_PARENT",
                schema: "AUTHZ",
                table: "OUTBOX_MESSAGES");
        }
    }
}
