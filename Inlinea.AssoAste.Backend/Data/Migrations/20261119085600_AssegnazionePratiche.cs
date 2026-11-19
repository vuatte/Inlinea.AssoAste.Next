using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inlinea.AssoAste.Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class AssegnazionePratiche : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AssegnatoA",
                schema: "crm",
                table: "Incidenti",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AssegnatoIl",
                schema: "crm",
                table: "Incidenti",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Incidenti_AssegnatoA",
                schema: "crm",
                table: "Incidenti",
                column: "AssegnatoA");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Incidenti_AssegnatoA",
                schema: "crm",
                table: "Incidenti");

            migrationBuilder.DropColumn(
                name: "AssegnatoA",
                schema: "crm",
                table: "Incidenti");

            migrationBuilder.DropColumn(
                name: "AssegnatoIl",
                schema: "crm",
                table: "Incidenti");
        }
    }
}
