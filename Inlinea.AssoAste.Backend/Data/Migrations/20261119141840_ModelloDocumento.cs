using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inlinea.AssoAste.Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class ModelloDocumento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ModelloDocumento",
                schema: "crm",
                columns: table => new
                {
                    Codice = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Corpo = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ModificatoDa = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ModificatoIl = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModelloDocumento", x => x.Codice);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ModelloDocumento",
                schema: "crm");
        }
    }
}
