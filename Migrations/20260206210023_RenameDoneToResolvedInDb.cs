using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PublicTicketSystem.Migrations
{
    /// <inheritdoc />
    public partial class RenameDoneToResolvedInDb : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Older versions of the app stored the resolved status as the string literal "Done".
            // The app now uses "Resolved". Normalize the persisted data so filters and counts
            // behave correctly.
            migrationBuilder.Sql(@"
                UPDATE ticket_system.""Tickets""
                SET ""Status"" = 'Resolved'
                WHERE ""Status"" IN ('Done', 'done', 'DONE');
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Revert the normalization (best-effort) for downgrade scenarios.
            migrationBuilder.Sql(@"
                UPDATE ticket_system.""Tickets""
                SET ""Status"" = 'Done'
                WHERE ""Status"" = 'Resolved';
            ");
        }
    }
}
