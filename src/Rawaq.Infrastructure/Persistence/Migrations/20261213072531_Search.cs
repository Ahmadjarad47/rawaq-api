using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rawaq.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Part 14 (global search): the search normalisation also removes the tashkeel, the dagger alef and the tatweel (spec 14 section 2.1), so the four
    /// generated <c>name_search</c> columns get the new expression (PostgreSQL 17 <c>SET EXPRESSION</c> rewrites the rows and rebuilds their indexes),
    /// and the trigram indexes of the search (section 2.2). The translation is written out here so this migration never changes with the code.
    /// </summary>
    public partial class Search : Migration
    {
        private const string Letters = "أإآٱىة";
        private const string Marks = "ًٌٍَُِّْٰـ";
        private const string Plain = "اااايه";

        private static readonly (string Table, string Column)[] Generated =
        [
            ("crm.customers", "name"),
            ("crm.contacts", "name"),
            ("inventory.stock_items", "name"),
            ("sales.contract_projects", "name"),
        ];

        private static string Key(string expression) => $"translate(lower({expression}), '{Letters}{Marks}', '{Plain}')";

        private static string OldKey(string expression) => $"translate(lower({expression}), '{Letters}', '{Plain}')";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var (table, column) in Generated)
            {
                migrationBuilder.Sql($"ALTER TABLE {table} ALTER COLUMN name_search SET EXPRESSION AS ({Key(column)})");
            }

            migrationBuilder.Sql("CREATE INDEX ix_quotes_no_trgm ON sales.quotes USING gin (lower(no) gin_trgm_ops)");
            migrationBuilder.Sql($"CREATE INDEX ix_quotes_name_trgm ON sales.quotes USING gin (({Key("customer_name")}) gin_trgm_ops)");
            migrationBuilder.Sql("CREATE INDEX ix_quotes_phone_trgm ON sales.quotes USING gin (phone_digits gin_trgm_ops)");
            migrationBuilder.Sql("CREATE INDEX ix_customers_email_trgm ON crm.customers USING gin (lower(email) gin_trgm_ops)");
            // One row per door (millions): the code is searched by its start only, in code order (spec 14 section 4.2).
            migrationBuilder.Sql("CREATE INDEX ix_door_units_code_prefix ON aftersales.door_units ((lower(code) COLLATE \"C\"))");
            migrationBuilder.Sql($"CREATE INDEX ix_service_tickets_search_trgm ON aftersales.service_tickets USING gin ((lower(no) || ' ' || {Key("contact_name")}) gin_trgm_ops)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP INDEX aftersales.ix_service_tickets_search_trgm;
                DROP INDEX aftersales.ix_door_units_code_prefix;
                DROP INDEX crm.ix_customers_email_trgm;
                DROP INDEX sales.ix_quotes_phone_trgm;
                DROP INDEX sales.ix_quotes_name_trgm;
                DROP INDEX sales.ix_quotes_no_trgm;
                """);

            foreach (var (table, column) in Generated)
            {
                migrationBuilder.Sql($"ALTER TABLE {table} ALTER COLUMN name_search SET EXPRESSION AS ({OldKey(column)})");
            }
        }
    }
}
