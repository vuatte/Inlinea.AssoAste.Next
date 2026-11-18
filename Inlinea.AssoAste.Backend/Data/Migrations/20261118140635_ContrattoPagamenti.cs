using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inlinea.AssoAste.Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class ContrattoPagamenti : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Pagamento",
                schema: "crm",
                table: "Incidenti",
                newName: "PreferenzaPagamento");

            migrationBuilder.AddColumn<int>(
                name: "MetodoPagamento",
                schema: "crm",
                table: "Incidenti",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "StatoPagamento",
                schema: "crm",
                table: "Incidenti",
                type: "int",
                nullable: false,
                defaultValue: 0);
            // Conversione dai valori CRM (spec contratto-pagamenti, par. 5). In SQL Server le espressioni del SET leggono i valori precedenti.
            migrationBuilder.Sql(@"EXEC(N'UPDATE [crm].[Incidenti] SET
  MetodoPagamento = CASE PreferenzaPagamento WHEN 806350000 THEN 0 WHEN 806350001 THEN 1 END,
  StatoPagamento = CASE WHEN PreferenzaPagamento = 806350002 THEN 2 ELSE 0 END,
  Contratto = CASE WHEN PreferenzaPagamento = 806350003 THEN 806350003 ELSE Contratto END,
  PreferenzaPagamento = CASE PreferenzaPagamento WHEN 806350000 THEN 0 WHEN 806350001 THEN 1 END;')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"EXEC(N'UPDATE [crm].[Incidenti] SET
  PreferenzaPagamento = CASE
    WHEN StatoPagamento = 2 THEN 806350002
    WHEN Contratto = 806350003 THEN 806350003
    WHEN COALESCE(MetodoPagamento, PreferenzaPagamento) = 0 THEN 806350000
    WHEN COALESCE(MetodoPagamento, PreferenzaPagamento) = 1 THEN 806350001 END,
  Contratto = CASE WHEN Contratto = 806350003 THEN 806350001 ELSE Contratto END;')");
            migrationBuilder.DropColumn(
                name: "MetodoPagamento",
                schema: "crm",
                table: "Incidenti");

            migrationBuilder.DropColumn(
                name: "StatoPagamento",
                schema: "crm",
                table: "Incidenti");

            migrationBuilder.RenameColumn(
                name: "PreferenzaPagamento",
                schema: "crm",
                table: "Incidenti",
                newName: "Pagamento");
        }
    }
}
