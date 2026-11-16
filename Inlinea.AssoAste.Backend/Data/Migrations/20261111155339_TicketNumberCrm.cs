using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inlinea.AssoAste.Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class TicketNumberCrm : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TicketNumberCrm",
                schema: "crm",
                table: "Incidenti",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TicketNumberCrm",
                schema: "crm",
                table: "Incidenti");
        }
    }
}
