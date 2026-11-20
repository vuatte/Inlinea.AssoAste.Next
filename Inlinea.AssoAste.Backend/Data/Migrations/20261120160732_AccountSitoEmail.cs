using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inlinea.AssoAste.Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class AccountSitoEmail : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Le email di accesso non vanno in Ccn generale (contengono link monouso); il seed non tocca i modelli gia' presenti.
            migrationBuilder.Sql("UPDATE crm.ModelloEmail SET CcnGenerale = 0 WHERE Codice IN ('account-attivazione','password-reset')");

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Le email di accesso non vanno in Ccn generale (contengono link monouso); il seed non tocca i modelli gia' presenti.
            migrationBuilder.Sql("UPDATE crm.ModelloEmail SET CcnGenerale = 0 WHERE Codice IN ('account-attivazione','password-reset')");

        }
    }
}
