using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Inlinea.AssoAste.Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class ClientiPermessi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                schema: "accessi",
                table: "RuoloPermesso",
                columns: new[] { "Permesso", "RuoloId" },
                values: new object[,]
                {
                    { "clienti.modifica", new Guid("a0000000-0000-0000-0000-000000000001") },
                    { "clienti.visualizza", new Guid("a0000000-0000-0000-0000-000000000001") },
                    { "clienti.modifica", new Guid("a0000000-0000-0000-0000-000000000002") },
                    { "clienti.visualizza", new Guid("a0000000-0000-0000-0000-000000000002") }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "accessi",
                table: "RuoloPermesso",
                keyColumns: new[] { "Permesso", "RuoloId" },
                keyValues: new object[] { "clienti.modifica", new Guid("a0000000-0000-0000-0000-000000000001") });

            migrationBuilder.DeleteData(
                schema: "accessi",
                table: "RuoloPermesso",
                keyColumns: new[] { "Permesso", "RuoloId" },
                keyValues: new object[] { "clienti.visualizza", new Guid("a0000000-0000-0000-0000-000000000001") });

            migrationBuilder.DeleteData(
                schema: "accessi",
                table: "RuoloPermesso",
                keyColumns: new[] { "Permesso", "RuoloId" },
                keyValues: new object[] { "clienti.modifica", new Guid("a0000000-0000-0000-0000-000000000002") });

            migrationBuilder.DeleteData(
                schema: "accessi",
                table: "RuoloPermesso",
                keyColumns: new[] { "Permesso", "RuoloId" },
                keyValues: new object[] { "clienti.visualizza", new Guid("a0000000-0000-0000-0000-000000000002") });
        }
    }
}
