using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PublicTicketSystem.Migrations
{
    /// <inheritdoc />
    public partial class UseTicketSystemSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "ticket_system");

            migrationBuilder.RenameTable(
                name: "TicketViews",
                schema: "admin",
                newName: "TicketViews",
                newSchema: "ticket_system");

            migrationBuilder.RenameTable(
                name: "TicketStars",
                schema: "admin",
                newName: "TicketStars",
                newSchema: "ticket_system");

            migrationBuilder.RenameTable(
                name: "Tickets",
                schema: "admin",
                newName: "Tickets",
                newSchema: "ticket_system");

            migrationBuilder.RenameTable(
                name: "TicketComments",
                schema: "admin",
                newName: "TicketComments",
                newSchema: "ticket_system");

            migrationBuilder.RenameTable(
                name: "TicketAttachments",
                schema: "admin",
                newName: "TicketAttachments",
                newSchema: "ticket_system");

            migrationBuilder.RenameTable(
                name: "tbl_help_desk",
                schema: "admin",
                newName: "tbl_help_desk",
                newSchema: "ticket_system");

            migrationBuilder.RenameTable(
                name: "Sprints",
                schema: "admin",
                newName: "Sprints",
                newSchema: "ticket_system");

            migrationBuilder.RenameTable(
                name: "Projects",
                schema: "admin",
                newName: "Projects",
                newSchema: "ticket_system");

            migrationBuilder.RenameTable(
                name: "KnowledgeArticles",
                schema: "admin",
                newName: "KnowledgeArticles",
                newSchema: "ticket_system");

            migrationBuilder.RenameTable(
                name: "AuditLogs",
                schema: "admin",
                newName: "AuditLogs",
                newSchema: "ticket_system");

            migrationBuilder.RenameTable(
                name: "AspNetUserTokens",
                schema: "admin",
                newName: "AspNetUserTokens",
                newSchema: "ticket_system");

            migrationBuilder.RenameTable(
                name: "AspNetUsers",
                schema: "admin",
                newName: "AspNetUsers",
                newSchema: "ticket_system");

            migrationBuilder.RenameTable(
                name: "AspNetUserRoles",
                schema: "admin",
                newName: "AspNetUserRoles",
                newSchema: "ticket_system");

            migrationBuilder.RenameTable(
                name: "AspNetUserLogins",
                schema: "admin",
                newName: "AspNetUserLogins",
                newSchema: "ticket_system");

            migrationBuilder.RenameTable(
                name: "AspNetUserClaims",
                schema: "admin",
                newName: "AspNetUserClaims",
                newSchema: "ticket_system");

            migrationBuilder.RenameTable(
                name: "AspNetRoles",
                schema: "admin",
                newName: "AspNetRoles",
                newSchema: "ticket_system");

            migrationBuilder.RenameTable(
                name: "AspNetRoleClaims",
                schema: "admin",
                newName: "AspNetRoleClaims",
                newSchema: "ticket_system");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "admin");

            migrationBuilder.RenameTable(
                name: "TicketViews",
                schema: "ticket_system",
                newName: "TicketViews",
                newSchema: "admin");

            migrationBuilder.RenameTable(
                name: "TicketStars",
                schema: "ticket_system",
                newName: "TicketStars",
                newSchema: "admin");

            migrationBuilder.RenameTable(
                name: "Tickets",
                schema: "ticket_system",
                newName: "Tickets",
                newSchema: "admin");

            migrationBuilder.RenameTable(
                name: "TicketComments",
                schema: "ticket_system",
                newName: "TicketComments",
                newSchema: "admin");

            migrationBuilder.RenameTable(
                name: "TicketAttachments",
                schema: "ticket_system",
                newName: "TicketAttachments",
                newSchema: "admin");

            migrationBuilder.RenameTable(
                name: "tbl_help_desk",
                schema: "ticket_system",
                newName: "tbl_help_desk",
                newSchema: "admin");

            migrationBuilder.RenameTable(
                name: "Sprints",
                schema: "ticket_system",
                newName: "Sprints",
                newSchema: "admin");

            migrationBuilder.RenameTable(
                name: "Projects",
                schema: "ticket_system",
                newName: "Projects",
                newSchema: "admin");

            migrationBuilder.RenameTable(
                name: "KnowledgeArticles",
                schema: "ticket_system",
                newName: "KnowledgeArticles",
                newSchema: "admin");

            migrationBuilder.RenameTable(
                name: "AuditLogs",
                schema: "ticket_system",
                newName: "AuditLogs",
                newSchema: "admin");

            migrationBuilder.RenameTable(
                name: "AspNetUserTokens",
                schema: "ticket_system",
                newName: "AspNetUserTokens",
                newSchema: "admin");

            migrationBuilder.RenameTable(
                name: "AspNetUsers",
                schema: "ticket_system",
                newName: "AspNetUsers",
                newSchema: "admin");

            migrationBuilder.RenameTable(
                name: "AspNetUserRoles",
                schema: "ticket_system",
                newName: "AspNetUserRoles",
                newSchema: "admin");

            migrationBuilder.RenameTable(
                name: "AspNetUserLogins",
                schema: "ticket_system",
                newName: "AspNetUserLogins",
                newSchema: "admin");

            migrationBuilder.RenameTable(
                name: "AspNetUserClaims",
                schema: "ticket_system",
                newName: "AspNetUserClaims",
                newSchema: "admin");

            migrationBuilder.RenameTable(
                name: "AspNetRoles",
                schema: "ticket_system",
                newName: "AspNetRoles",
                newSchema: "admin");

            migrationBuilder.RenameTable(
                name: "AspNetRoleClaims",
                schema: "ticket_system",
                newName: "AspNetRoleClaims",
                newSchema: "admin");
        }
    }
}
