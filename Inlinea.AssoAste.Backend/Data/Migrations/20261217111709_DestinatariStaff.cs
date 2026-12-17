using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inlinea.AssoAste.Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class DestinatariStaff : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DestinatariStaff",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Nome = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Attivo = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DestinatariStaff", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProdottiDestinatariStaff",
                schema: "crm",
                columns: table => new
                {
                    ProdottoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DestinatarioStaffId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProdottiDestinatariStaff", x => new { x.ProdottoId, x.DestinatarioStaffId });
                    table.ForeignKey(
                        name: "FK_ProdottiDestinatariStaff_DestinatariStaff_DestinatarioStaffId",
                        column: x => x.DestinatarioStaffId,
                        principalSchema: "crm",
                        principalTable: "DestinatariStaff",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ProdottiDestinatariStaff_Prodotti_ProdottoId",
                        column: x => x.ProdottoId,
                        principalSchema: "crm",
                        principalTable: "Prodotti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "accessi",
                table: "RuoloPermesso",
                columns: new[] { "Permesso", "RuoloId" },
                values: new object[] { "notifiche.destinatari.gestisci", new Guid("a0000000-0000-0000-0000-000000000001") });

            migrationBuilder.CreateIndex(
                name: "IX_DestinatariStaff_Email",
                schema: "crm",
                table: "DestinatariStaff",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProdottiDestinatariStaff_DestinatarioStaffId",
                schema: "crm",
                table: "ProdottiDestinatariStaff",
                column: "DestinatarioStaffId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProdottiDestinatariStaff",
                schema: "crm");

            migrationBuilder.DropTable(
                name: "DestinatariStaff",
                schema: "crm");

            migrationBuilder.DeleteData(
                schema: "accessi",
                table: "RuoloPermesso",
                keyColumns: new[] { "Permesso", "RuoloId" },
                keyValues: new object[] { "notifiche.destinatari.gestisci", new Guid("a0000000-0000-0000-0000-000000000001") });
        }
    }
}
