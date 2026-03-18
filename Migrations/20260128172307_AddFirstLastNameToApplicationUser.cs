using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PublicTicketSystem.Migrations
{
    /// <inheritdoc />
    public partial class AddFirstLastNameToApplicationUser : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Tickets_Projects_ProjectId",
                schema: "ticket_system",
                table: "Tickets");

            migrationBuilder.DropIndex(
                name: "EmailIndex",
                schema: "ticket_system",
                table: "AspNetUsers");

            migrationBuilder.AlterColumn<int>(
                name: "ProjectId",
                schema: "ticket_system",
                table: "Tickets",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AddColumn<string>(
                name: "FirstName",
                schema: "ticket_system",
                table: "AspNetUsers",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastName",
                schema: "ticket_system",
                table: "AspNetUsers",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                schema: "ticket_system",
                table: "AspNetUsers",
                column: "NormalizedEmail",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Tickets_Projects_ProjectId",
                schema: "ticket_system",
                table: "Tickets",
                column: "ProjectId",
                principalSchema: "ticket_system",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Tickets_Projects_ProjectId",
                schema: "ticket_system",
                table: "Tickets");

            migrationBuilder.DropIndex(
                name: "EmailIndex",
                schema: "ticket_system",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "FirstName",
                schema: "ticket_system",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "LastName",
                schema: "ticket_system",
                table: "AspNetUsers");

            migrationBuilder.AlterColumn<int>(
                name: "ProjectId",
                schema: "ticket_system",
                table: "Tickets",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                schema: "ticket_system",
                table: "AspNetUsers",
                column: "NormalizedEmail");

            migrationBuilder.AddForeignKey(
                name: "FK_Tickets_Projects_ProjectId",
                schema: "ticket_system",
                table: "Tickets",
                column: "ProjectId",
                principalSchema: "ticket_system",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
