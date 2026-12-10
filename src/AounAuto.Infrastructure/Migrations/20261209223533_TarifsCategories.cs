using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class TarifsCategories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CategorieVehiculeId",
                table: "Vehicules",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ModeleVehiculeId",
                table: "Vehicules",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CategoriesVehicule",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Nom = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Silhouette = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Ordre = table.Column<int>(type: "integer", nullable: false),
                    Actif = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CategoriesVehicule", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ModelesVehicule",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Marque = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Modele = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    CategorieVehiculeId = table.Column<int>(type: "integer", nullable: false),
                    Photo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModelesVehicule", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ModelesVehicule_CategoriesVehicule_CategorieVehiculeId",
                        column: x => x.CategorieVehiculeId,
                        principalTable: "CategoriesVehicule",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TarifsServices",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ServiceId = table.Column<int>(type: "integer", nullable: false),
                    CategorieVehiculeId = table.Column<int>(type: "integer", nullable: false),
                    PrixTtc = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                    SurDevis = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TarifsServices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TarifsServices_CategoriesVehicule_CategorieVehiculeId",
                        column: x => x.CategorieVehiculeId,
                        principalTable: "CategoriesVehicule",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TarifsServices_Services_ServiceId",
                        column: x => x.ServiceId,
                        principalTable: "Services",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "CategoriesVehicule",
                columns: new[] { "Id", "Actif", "Nom", "Ordre", "Silhouette" },
                values: new object[,]
                {
                    { 1, true, "Petite citadine", 1, "citadine" },
                    { 2, true, "Compacte", 2, "compacte" },
                    { 3, true, "Berline", 3, "berline" },
                    { 4, true, "SUV", 4, "suv" },
                    { 5, true, "Grand SUV / 4x4", 5, "grand-suv" },
                    { 6, true, "Utilitaire", 6, "utilitaire" }
                });

            migrationBuilder.InsertData(
                table: "ModelesVehicule",
                columns: new[] { "Id", "CategorieVehiculeId", "Marque", "Modele", "Photo" },
                values: new object[,]
                {
                    { 1, 2, "Volkswagen", "Golf 8", "img/vehicules/vw-golf-8" },
                    { 2, 3, "BMW", "Série 3", "img/vehicules/bmw-serie-3" },
                    { 3, 3, "Mercedes-Benz", "Classe C", "img/vehicules/mercedes-classe-c" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Vehicules_CategorieVehiculeId",
                table: "Vehicules",
                column: "CategorieVehiculeId");

            migrationBuilder.CreateIndex(
                name: "IX_Vehicules_ModeleVehiculeId",
                table: "Vehicules",
                column: "ModeleVehiculeId");

            migrationBuilder.CreateIndex(
                name: "IX_ModelesVehicule_CategorieVehiculeId",
                table: "ModelesVehicule",
                column: "CategorieVehiculeId");

            migrationBuilder.CreateIndex(
                name: "IX_ModelesVehicule_Marque_Modele",
                table: "ModelesVehicule",
                columns: new[] { "Marque", "Modele" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TarifsServices_CategorieVehiculeId",
                table: "TarifsServices",
                column: "CategorieVehiculeId");

            migrationBuilder.CreateIndex(
                name: "IX_TarifsServices_ServiceId_CategorieVehiculeId",
                table: "TarifsServices",
                columns: new[] { "ServiceId", "CategorieVehiculeId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Vehicules_CategoriesVehicule_CategorieVehiculeId",
                table: "Vehicules",
                column: "CategorieVehiculeId",
                principalTable: "CategoriesVehicule",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Vehicules_ModelesVehicule_ModeleVehiculeId",
                table: "Vehicules",
                column: "ModeleVehiculeId",
                principalTable: "ModelesVehicule",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Vehicules_CategoriesVehicule_CategorieVehiculeId",
                table: "Vehicules");

            migrationBuilder.DropForeignKey(
                name: "FK_Vehicules_ModelesVehicule_ModeleVehiculeId",
                table: "Vehicules");

            migrationBuilder.DropTable(
                name: "ModelesVehicule");

            migrationBuilder.DropTable(
                name: "TarifsServices");

            migrationBuilder.DropTable(
                name: "CategoriesVehicule");

            migrationBuilder.DropIndex(
                name: "IX_Vehicules_CategorieVehiculeId",
                table: "Vehicules");

            migrationBuilder.DropIndex(
                name: "IX_Vehicules_ModeleVehiculeId",
                table: "Vehicules");

            migrationBuilder.DropColumn(
                name: "CategorieVehiculeId",
                table: "Vehicules");

            migrationBuilder.DropColumn(
                name: "ModeleVehiculeId",
                table: "Vehicules");
        }
    }
}
