using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inlinea.AssoAste.Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class ImpersonaPermesso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                schema: "accessi",
                table: "RuoloPermesso",
                columns: new[] { "Permesso", "RuoloId" },
                values: new object[] { "accessi.impersona", new Guid("a0000000-0000-0000-0000-000000000001") });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "accessi",
                table: "RuoloPermesso",
                keyColumns: new[] { "Permesso", "RuoloId" },
                keyValues: new object[] { "accessi.impersona", new Guid("a0000000-0000-0000-0000-000000000001") });
        }
    }
}
