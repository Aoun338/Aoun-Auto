using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ConsommationStock : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ConsommationAutomatique",
                table: "Reglages",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "ServiceId",
                table: "Passages",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MouvementAnnuleId",
                table: "MouvementsStock",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PassageId",
                table: "MouvementsStock",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ConsommationsService",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ServiceId = table.Column<int>(type: "integer", nullable: false),
                    ProduitId = table.Column<Guid>(type: "uuid", nullable: false),
                    CategorieVehiculeId = table.Column<int>(type: "integer", nullable: true),
                    QuantiteParVoiture = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    Note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConsommationsService", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConsommationsService_CategoriesVehicule_CategorieVehiculeId",
                        column: x => x.CategorieVehiculeId,
                        principalTable: "CategoriesVehicule",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ConsommationsService_Produits_ProduitId",
                        column: x => x.ProduitId,
                        principalTable: "Produits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ConsommationsService_Services_ServiceId",
                        column: x => x.ServiceId,
                        principalTable: "Services",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "DroitsProfils",
                columns: new[] { "Module", "Role" },
                values: new object[,]
                {
                    { "stock-sortir", "employe" },
                    { "stock-sortir", "gerant" }
                });

            migrationBuilder.UpdateData(
                table: "Reglages",
                keyColumn: "Id",
                keyValue: 1,
                column: "ConsommationAutomatique",
                value: true);

            migrationBuilder.CreateIndex(
                name: "IX_Passages_ServiceId",
                table: "Passages",
                column: "ServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_MouvementsStock_MouvementAnnuleId",
                table: "MouvementsStock",
                column: "MouvementAnnuleId",
                unique: true,
                filter: "\"MouvementAnnuleId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MouvementsStock_PassageId",
                table: "MouvementsStock",
                column: "PassageId");

            migrationBuilder.CreateIndex(
                name: "IX_ConsommationsService_CategorieVehiculeId",
                table: "ConsommationsService",
                column: "CategorieVehiculeId");

            migrationBuilder.CreateIndex(
                name: "IX_ConsommationsService_ProduitId",
                table: "ConsommationsService",
                column: "ProduitId");

            migrationBuilder.CreateIndex(
                name: "IX_ConsommationsService_ServiceId_ProduitId_CategorieVehiculeId",
                table: "ConsommationsService",
                columns: new[] { "ServiceId", "ProduitId", "CategorieVehiculeId" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.AddForeignKey(
                name: "FK_Passages_Services_ServiceId",
                table: "Passages",
                column: "ServiceId",
                principalTable: "Services",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Passages_Services_ServiceId",
                table: "Passages");

            migrationBuilder.DropTable(
                name: "ConsommationsService");

            migrationBuilder.DropIndex(
                name: "IX_Passages_ServiceId",
                table: "Passages");

            migrationBuilder.DropIndex(
                name: "IX_MouvementsStock_MouvementAnnuleId",
                table: "MouvementsStock");

            migrationBuilder.DropIndex(
                name: "IX_MouvementsStock_PassageId",
                table: "MouvementsStock");

            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "stock-sortir", "employe" });

            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "stock-sortir", "gerant" });

            migrationBuilder.DropColumn(
                name: "ConsommationAutomatique",
                table: "Reglages");

            migrationBuilder.DropColumn(
                name: "ServiceId",
                table: "Passages");

            migrationBuilder.DropColumn(
                name: "MouvementAnnuleId",
                table: "MouvementsStock");

            migrationBuilder.DropColumn(
                name: "PassageId",
                table: "MouvementsStock");
        }
    }
}
