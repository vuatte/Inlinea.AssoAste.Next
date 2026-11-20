using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inlinea.AssoAste.Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class AccountSito : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CredenzialeSito",
                schema: "crm",
                columns: table => new
                {
                    AnagraficaId = table.Column<int>(type: "int", nullable: false),
                    Hash = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CambioLegacyIl = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TentativiFalliti = table.Column<int>(type: "int", nullable: false),
                    BloccatoFino = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Stamp = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AggiornatoIl = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CredenzialeSito", x => x.AnagraficaId);
                });

            migrationBuilder.CreateTable(
                name: "TokenAccesso",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AnagraficaId = table.Column<int>(type: "int", nullable: false),
                    Scopo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    HashToken = table.Column<byte[]>(type: "varbinary(32)", maxLength: 32, nullable: false),
                    CreatoIl = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ScadeIl = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UsatoIl = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TokenAccesso", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TokenAccesso_AnagraficaId_Scopo",
                schema: "crm",
                table: "TokenAccesso",
                columns: new[] { "AnagraficaId", "Scopo" });

            migrationBuilder.CreateIndex(
                name: "IX_TokenAccesso_HashToken",
                schema: "crm",
                table: "TokenAccesso",
                column: "HashToken",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CredenzialeSito",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "TokenAccesso",
                schema: "crm");
        }
    }
}
