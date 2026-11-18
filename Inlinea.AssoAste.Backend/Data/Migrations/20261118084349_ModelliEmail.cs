using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inlinea.AssoAste.Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class ModelliEmail : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ModelloEmail",
                schema: "crm",
                columns: table => new
                {
                    Codice = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    MittenteIndirizzo = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    MittenteNome = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    RispondiA = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    A = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Cc = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Ccn = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CcnGenerale = table.Column<bool>(type: "bit", nullable: false),
                    UnaPerDestinatario = table.Column<bool>(type: "bit", nullable: false),
                    Oggetto = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Corpo = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Attivo = table.Column<bool>(type: "bit", nullable: false),
                    ModificatoDa = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ModificatoIl = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModelloEmail", x => x.Codice);
                });

            migrationBuilder.CreateTable(
                name: "ModelloEmailAllegato",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModelloCodice = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    NomeFile = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    Mime = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Dimensione = table.Column<long>(type: "bigint", nullable: false),
                    Percorso = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CaricatoIl = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CaricatoDa = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModelloEmailAllegato", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ModelloEmailAllegato_ModelloEmail_ModelloCodice",
                        column: x => x.ModelloCodice,
                        principalSchema: "crm",
                        principalTable: "ModelloEmail",
                        principalColumn: "Codice",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "accessi",
                table: "RuoloPermesso",
                columns: new[] { "Permesso", "RuoloId" },
                values: new object[] { "email.modelli.gestisci", new Guid("a0000000-0000-0000-0000-000000000001") });

            migrationBuilder.CreateIndex(
                name: "IX_ModelloEmailAllegato_ModelloCodice",
                schema: "crm",
                table: "ModelloEmailAllegato",
                column: "ModelloCodice");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ModelloEmailAllegato",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "ModelloEmail",
                schema: "crm");

            migrationBuilder.DeleteData(
                schema: "accessi",
                table: "RuoloPermesso",
                keyColumns: new[] { "Permesso", "RuoloId" },
                keyValues: new object[] { "email.modelli.gestisci", new Guid("a0000000-0000-0000-0000-000000000001") });
        }
    }
}
