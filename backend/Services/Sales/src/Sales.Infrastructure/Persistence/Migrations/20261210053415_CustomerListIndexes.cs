using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sales.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Round-3 item 4: indexes that serve the customer list (CustomerReadStore), so a page costs the same however large
    /// the table is. The list is ordered by UPPER(NAME), EMAIL; each index starts with what it searches and carries that
    /// order, so a search branch reads only its first rows. Raw SQL and not in the model: they are function-based, and
    /// EMAIL is a complex property (like UX_CUSTOMERS_EMAIL).
    /// <list type="bullet">
    /// <item>IX_CUSTOMERS_NAME_UPPER (UPPER(NAME), EMAIL): the list, its keyset cursor, and the name prefix search.</item>
    /// <item>IX_CUSTOMERS_EMAIL_NAME (EMAIL, UPPER(NAME)): the email prefix search (emails are stored lower-case).</item>
    /// <item>IX_CUSTOMERS_PHONE_NAME (PHONE, UPPER(NAME), EMAIL): the phone prefix search.</item>
    /// </list>
    /// </summary>
    public partial class CustomerListIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE INDEX \"SALES\".\"IX_CUSTOMERS_NAME_UPPER\" ON \"SALES\".\"CUSTOMERS\" (UPPER(\"NAME\"), \"EMAIL\")");
            migrationBuilder.Sql("CREATE INDEX \"SALES\".\"IX_CUSTOMERS_EMAIL_NAME\" ON \"SALES\".\"CUSTOMERS\" (\"EMAIL\", UPPER(\"NAME\"))");
            migrationBuilder.Sql("CREATE INDEX \"SALES\".\"IX_CUSTOMERS_PHONE_NAME\" ON \"SALES\".\"CUSTOMERS\" (\"PHONE\", UPPER(\"NAME\"), \"EMAIL\")");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX \"SALES\".\"IX_CUSTOMERS_PHONE_NAME\"");
            migrationBuilder.Sql("DROP INDEX \"SALES\".\"IX_CUSTOMERS_EMAIL_NAME\"");
            migrationBuilder.Sql("DROP INDEX \"SALES\".\"IX_CUSTOMERS_NAME_UPPER\"");
        }
    }
}
