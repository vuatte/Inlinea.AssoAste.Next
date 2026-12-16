using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inlinea.AssoAste.Backend.Data.Migrations
{
    /// <summary>Più assegnatari per pratica: Incidenti.AssegnatoA/AssegnatoIl passano nella tabella IncidentAssegnatari (copia prima di eliminare).</summary>
    public partial class AssegnatariMultipli : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "IncidentAssegnatari",
                schema: "crm",
                columns: table => new
                {
                    IncidentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Account = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    AssegnatoIl = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IncidentAssegnatari", x => new { x.IncidentId, x.Account });
                    table.ForeignKey(
                        name: "FK_IncidentAssegnatari_Incidenti_IncidentId",
                        column: x => x.IncidentId,
                        principalSchema: "crm",
                        principalTable: "Incidenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_IncidentAssegnatari_Account",
                schema: "crm",
                table: "IncidentAssegnatari",
                column: "Account");

            // EXEC: nello script idempotente il batch non deve riferire colonne che dopo la migration non esistono più (errore 207 in compilazione).
            migrationBuilder.Sql(
                "EXEC(N'INSERT INTO [crm].[IncidentAssegnatari] ([IncidentId], [Account], [AssegnatoIl]) " +
                "SELECT [Id], [AssegnatoA], COALESCE([AssegnatoIl], SYSUTCDATETIME()) FROM [crm].[Incidenti] WHERE [AssegnatoA] IS NOT NULL')");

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

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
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

            // Un solo assegnatario per pratica: si tiene il primo account in ordine alfabetico.
            // EXEC: nello script idempotente il batch non deve riferire colonne che dopo la migration non esistono più (errore 207 in compilazione).
            migrationBuilder.Sql(
                "EXEC(N'UPDATE i SET [AssegnatoA] = a.[Account], [AssegnatoIl] = a.[AssegnatoIl] FROM [crm].[Incidenti] i " +
                "CROSS APPLY (SELECT TOP 1 [Account], [AssegnatoIl] FROM [crm].[IncidentAssegnatari] x WHERE x.[IncidentId] = i.[Id] ORDER BY x.[Account]) a')");

            migrationBuilder.DropTable(
                name: "IncidentAssegnatari",
                schema: "crm");
        }
    }
}
