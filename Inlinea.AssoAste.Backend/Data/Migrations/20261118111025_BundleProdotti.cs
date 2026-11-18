using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inlinea.AssoAste.Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class BundleProdotti : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProdottiComponenti",
                schema: "crm",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LegacyCrmId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BundleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ComponenteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Quantita = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProdottiComponenti", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProdottiComponenti_Prodotti_BundleId",
                        column: x => x.BundleId,
                        principalSchema: "crm",
                        principalTable: "Prodotti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProdottiComponenti_Prodotti_ComponenteId",
                        column: x => x.ComponenteId,
                        principalSchema: "crm",
                        principalTable: "Prodotti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProdottiComponenti_BundleId_ComponenteId",
                schema: "crm",
                table: "ProdottiComponenti",
                columns: new[] { "BundleId", "ComponenteId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProdottiComponenti_ComponenteId",
                schema: "crm",
                table: "ProdottiComponenti",
                column: "ComponenteId");

            migrationBuilder.CreateIndex(
                name: "IX_ProdottiComponenti_LegacyCrmId",
                schema: "crm",
                table: "ProdottiComponenti",
                column: "LegacyCrmId",
                unique: true,
                filter: "[LegacyCrmId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProdottiComponenti",
                schema: "crm");
        }
    }
}
