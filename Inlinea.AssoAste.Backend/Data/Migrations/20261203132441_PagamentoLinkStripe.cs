using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inlinea.AssoAste.Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class PagamentoLinkStripe : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CodicePagamento",
                schema: "crm",
                table: "Incidenti",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StripeSessionId",
                schema: "crm",
                table: "Incidenti",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Incidenti_CodicePagamento",
                schema: "crm",
                table: "Incidenti",
                column: "CodicePagamento",
                unique: true,
                filter: "[CodicePagamento] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Incidenti_CodicePagamento",
                schema: "crm",
                table: "Incidenti");

            migrationBuilder.DropColumn(
                name: "CodicePagamento",
                schema: "crm",
                table: "Incidenti");

            migrationBuilder.DropColumn(
                name: "StripeSessionId",
                schema: "crm",
                table: "Incidenti");
        }
    }
}
