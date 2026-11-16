using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Inlinea.AssoAste.Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class Accessi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "accessi");

            migrationBuilder.CreateTable(
                name: "Ruolo",
                schema: "accessi",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Nome = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Descrizione = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Sistema = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Ruolo", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UtenteApp",
                schema: "accessi",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Account = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    NomeVisualizzato = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Attivo = table.Column<bool>(type: "bit", nullable: false),
                    UltimoAccesso = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UtenteApp", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RuoloPermesso",
                schema: "accessi",
                columns: table => new
                {
                    RuoloId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Permesso = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RuoloPermesso", x => new { x.RuoloId, x.Permesso });
                    table.ForeignKey(
                        name: "FK_RuoloPermesso_Ruolo_RuoloId",
                        column: x => x.RuoloId,
                        principalSchema: "accessi",
                        principalTable: "Ruolo",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UtenteRuolo",
                schema: "accessi",
                columns: table => new
                {
                    UtenteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RuoloId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UtenteRuolo", x => new { x.UtenteId, x.RuoloId });
                    table.ForeignKey(
                        name: "FK_UtenteRuolo_Ruolo_RuoloId",
                        column: x => x.RuoloId,
                        principalSchema: "accessi",
                        principalTable: "Ruolo",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UtenteRuolo_UtenteApp_UtenteId",
                        column: x => x.UtenteId,
                        principalSchema: "accessi",
                        principalTable: "UtenteApp",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "accessi",
                table: "Ruolo",
                columns: new[] { "Id", "Descrizione", "Nome", "Sistema" },
                values: new object[,]
                {
                    { new Guid("a0000000-0000-0000-0000-000000000001"), "Accesso completo, compresa la gestione accessi", "Admin", true },
                    { new Guid("a0000000-0000-0000-0000-000000000002"), "Accesso operativo, senza gestione accessi", "User", true }
                });

            migrationBuilder.InsertData(
                schema: "accessi",
                table: "RuoloPermesso",
                columns: new[] { "Permesso", "RuoloId" },
                values: new object[,]
                {
                    { "accessi.gestisci", new Guid("a0000000-0000-0000-0000-000000000001") },
                    { "ricerche.simula", new Guid("a0000000-0000-0000-0000-000000000001") },
                    { "ricerche.visualizza", new Guid("a0000000-0000-0000-0000-000000000001") },
                    { "richieste.gestisci", new Guid("a0000000-0000-0000-0000-000000000001") },
                    { "richieste.visualizza", new Guid("a0000000-0000-0000-0000-000000000001") },
                    { "ricerche.simula", new Guid("a0000000-0000-0000-0000-000000000002") },
                    { "ricerche.visualizza", new Guid("a0000000-0000-0000-0000-000000000002") },
                    { "richieste.gestisci", new Guid("a0000000-0000-0000-0000-000000000002") },
                    { "richieste.visualizza", new Guid("a0000000-0000-0000-0000-000000000002") }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Ruolo_Nome",
                schema: "accessi",
                table: "Ruolo",
                column: "Nome",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UtenteApp_Account",
                schema: "accessi",
                table: "UtenteApp",
                column: "Account",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UtenteRuolo_RuoloId",
                schema: "accessi",
                table: "UtenteRuolo",
                column: "RuoloId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RuoloPermesso",
                schema: "accessi");

            migrationBuilder.DropTable(
                name: "UtenteRuolo",
                schema: "accessi");

            migrationBuilder.DropTable(
                name: "Ruolo",
                schema: "accessi");

            migrationBuilder.DropTable(
                name: "UtenteApp",
                schema: "accessi");
        }
    }
}
