using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inlinea.AssoAste.Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class ImpostazioniCanaleFirma : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CanaleEmailFirma",
                schema: "crm",
                table: "Incidenti",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Impostazione",
                schema: "crm",
                columns: table => new
                {
                    Chiave = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Valore = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ModificatoDa = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ModificatoIl = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Impostazione", x => x.Chiave);
                });

            migrationBuilder.InsertData(
                schema: "accessi",
                table: "RuoloPermesso",
                columns: new[] { "Permesso", "RuoloId" },
                values: new object[] { "impostazioni.gestisci", new Guid("a0000000-0000-0000-0000-000000000001") });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Impostazione",
                schema: "crm");

            migrationBuilder.DeleteData(
                schema: "accessi",
                table: "RuoloPermesso",
                keyColumns: new[] { "Permesso", "RuoloId" },
                keyValues: new object[] { "impostazioni.gestisci", new Guid("a0000000-0000-0000-0000-000000000001") });

            migrationBuilder.DropColumn(
                name: "CanaleEmailFirma",
                schema: "crm",
                table: "Incidenti");
        }
    }
}
