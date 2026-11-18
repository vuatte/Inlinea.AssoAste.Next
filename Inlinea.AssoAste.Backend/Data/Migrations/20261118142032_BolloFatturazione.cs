using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inlinea.AssoAste.Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class BolloFatturazione : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "BolloDigitale",
                schema: "crm",
                table: "Prodotti",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RichiedeBollo",
                schema: "crm",
                table: "Prodotti",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Fatturazione_Cap",
                schema: "crm",
                table: "Incidenti",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Fatturazione_CodiceFiscale",
                schema: "crm",
                table: "Incidenti",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Fatturazione_CodiceSdi",
                schema: "crm",
                table: "Incidenti",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Fatturazione_Cognome",
                schema: "crm",
                table: "Incidenti",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Fatturazione_Comune",
                schema: "crm",
                table: "Incidenti",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Fatturazione_Indirizzo",
                schema: "crm",
                table: "Incidenti",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Fatturazione_Nome",
                schema: "crm",
                table: "Incidenti",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Fatturazione_PartitaIva",
                schema: "crm",
                table: "Incidenti",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Fatturazione_Pec",
                schema: "crm",
                table: "Incidenti",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Fatturazione_Provincia",
                schema: "crm",
                table: "Incidenti",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Fatturazione_RagioneSociale",
                schema: "crm",
                table: "Incidenti",
                type: "nvarchar(max)",
                nullable: true);
            // Dati iniziali dai GUID CRM che oggi usa il sito (Helpers/ProductIds.cs): Bollo Digitale e prodotti di assistenza.
            migrationBuilder.Sql(@"EXEC(N'UPDATE [crm].[Prodotti] SET BolloDigitale = 1 WHERE LegacyCrmId = ''018507a9-476a-f111-a826-000d3ab84aaa'';
UPDATE [crm].[Prodotti] SET RichiedeBollo = 1 WHERE LegacyCrmId IN (''1b7d7c8d-1342-f011-877a-7c1e5220dbd0'', ''f194757a-891c-f111-8341-000d3ab84eef'');')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BolloDigitale",
                schema: "crm",
                table: "Prodotti");

            migrationBuilder.DropColumn(
                name: "RichiedeBollo",
                schema: "crm",
                table: "Prodotti");

            migrationBuilder.DropColumn(
                name: "Fatturazione_Cap",
                schema: "crm",
                table: "Incidenti");

            migrationBuilder.DropColumn(
                name: "Fatturazione_CodiceFiscale",
                schema: "crm",
                table: "Incidenti");

            migrationBuilder.DropColumn(
                name: "Fatturazione_CodiceSdi",
                schema: "crm",
                table: "Incidenti");

            migrationBuilder.DropColumn(
                name: "Fatturazione_Cognome",
                schema: "crm",
                table: "Incidenti");

            migrationBuilder.DropColumn(
                name: "Fatturazione_Comune",
                schema: "crm",
                table: "Incidenti");

            migrationBuilder.DropColumn(
                name: "Fatturazione_Indirizzo",
                schema: "crm",
                table: "Incidenti");

            migrationBuilder.DropColumn(
                name: "Fatturazione_Nome",
                schema: "crm",
                table: "Incidenti");

            migrationBuilder.DropColumn(
                name: "Fatturazione_PartitaIva",
                schema: "crm",
                table: "Incidenti");

            migrationBuilder.DropColumn(
                name: "Fatturazione_Pec",
                schema: "crm",
                table: "Incidenti");

            migrationBuilder.DropColumn(
                name: "Fatturazione_Provincia",
                schema: "crm",
                table: "Incidenti");

            migrationBuilder.DropColumn(
                name: "Fatturazione_RagioneSociale",
                schema: "crm",
                table: "Incidenti");
        }
    }
}
