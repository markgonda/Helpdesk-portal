using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PublicTicketSystem.Migrations
{
    public partial class CleanupTicketDescriptions : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Remove a single outer <p>...</p> wrapper from ticket descriptions where present.
            // Uses Postgres regexp_replace with the singleline flag.
            migrationBuilder.Sql(
                "UPDATE ticket_system.\"Tickets\" SET \"Description\" = regexp_replace(\"Description\", '^\\\\s*<p>(.*?)</p>\\\\s*$', '\\\\1', 's') WHERE \"Description\" ~ '^\\\\s*<p>.*</p>\\\\s*$';");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // no-op (cannot reliably restore original HTML)
        }
    }
}
