using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReservationEnLigne : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PrestationCle",
                table: "Services",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CategorieVehiculeId",
                table: "RendezVous",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Options",
                table: "RendezVous",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Origine",
                table: "RendezVous",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "WhatsApp");

            migrationBuilder.AddColumn<decimal>(
                name: "PrixAnnonceTtc",
                table: "RendezVous",
                type: "numeric(10,3)",
                precision: 10,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StatutPrixAnnonce",
                table: "RendezVous",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VehiculeDescription",
                table: "RendezVous",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "VehiculeId",
                table: "RendezVous",
                type: "uuid",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "Services",
                keyColumn: "Id",
                keyValue: 1,
                column: "PrestationCle",
                value: "lavage-exterieur");

            migrationBuilder.UpdateData(
                table: "Services",
                keyColumn: "Id",
                keyValue: 2,
                column: "PrestationCle",
                value: "lavage-complet");

            migrationBuilder.UpdateData(
                table: "Services",
                keyColumn: "Id",
                keyValue: 3,
                column: "PrestationCle",
                value: "lavage-complet");

            migrationBuilder.UpdateData(
                table: "Services",
                keyColumn: "Id",
                keyValue: 4,
                column: "PrestationCle",
                value: "detailing-interieur");

            migrationBuilder.UpdateData(
                table: "Services",
                keyColumn: "Id",
                keyValue: 5,
                column: "PrestationCle",
                value: "detailing-interieur");

            migrationBuilder.UpdateData(
                table: "Services",
                keyColumn: "Id",
                keyValue: 6,
                column: "PrestationCle",
                value: "polissage");

            migrationBuilder.UpdateData(
                table: "Services",
                keyColumn: "Id",
                keyValue: 7,
                column: "PrestationCle",
                value: "polissage");

            migrationBuilder.UpdateData(
                table: "Services",
                keyColumn: "Id",
                keyValue: 8,
                column: "PrestationCle",
                value: "mecanique-rapide");

            migrationBuilder.UpdateData(
                table: "Services",
                keyColumn: "Id",
                keyValue: 9,
                column: "PrestationCle",
                value: "mecanique-rapide");

            migrationBuilder.UpdateData(
                table: "Services",
                keyColumn: "Id",
                keyValue: 10,
                column: "PrestationCle",
                value: "mecanique-rapide");

            migrationBuilder.UpdateData(
                table: "Services",
                keyColumn: "Id",
                keyValue: 11,
                column: "PrestationCle",
                value: "mecanique-rapide");

            migrationBuilder.CreateIndex(
                name: "IX_RendezVous_CategorieVehiculeId",
                table: "RendezVous",
                column: "CategorieVehiculeId");

            migrationBuilder.CreateIndex(
                name: "IX_RendezVous_VehiculeId",
                table: "RendezVous",
                column: "VehiculeId");

            migrationBuilder.AddForeignKey(
                name: "FK_RendezVous_CategoriesVehicule_CategorieVehiculeId",
                table: "RendezVous",
                column: "CategorieVehiculeId",
                principalTable: "CategoriesVehicule",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_RendezVous_Vehicules_VehiculeId",
                table: "RendezVous",
                column: "VehiculeId",
                principalTable: "Vehicules",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            // Prestations de la réservation en ligne absentes du catalogue : ajoutées sans prix ni durée et inactives
            // (l'agent WhatsApp ne les propose pas) jusqu'à ce que le gérant les complète. Pas d'Id imposé :
            // le gérant a pu créer d'autres services entre-temps.
            migrationBuilder.Sql("""
                INSERT INTO "Services" ("Categorie", "Nom", "DureeMinutes", "PrixTtc", "EstForfait", "Actif", "Ordre", "PrestationCle")
                SELECT 'Lavage', 'Lavage intérieur', NULL, NULL, TRUE, FALSE, 4, 'lavage-interieur'
                WHERE NOT EXISTS (SELECT 1 FROM "Services" WHERE "PrestationCle" = 'lavage-interieur');
                """);
            migrationBuilder.Sql("""
                INSERT INTO "Services" ("Categorie", "Nom", "DureeMinutes", "PrixTtc", "EstForfait", "Actif", "Ordre", "PrestationCle")
                SELECT 'Detailing', 'Nettoyage vapeur', NULL, NULL, TRUE, FALSE, 5, 'nettoyage-vapeur'
                WHERE NOT EXISTS (SELECT 1 FROM "Services" WHERE "PrestationCle" = 'nettoyage-vapeur');
                """);
            migrationBuilder.Sql("""
                INSERT INTO "Services" ("Categorie", "Nom", "DureeMinutes", "PrixTtc", "EstForfait", "Actif", "Ordre", "PrestationCle")
                SELECT 'Detailing', 'Detailing complet (intérieur + extérieur)', NULL, NULL, TRUE, FALSE, 6, 'detailing-complet'
                WHERE NOT EXISTS (SELECT 1 FROM "Services" WHERE "PrestationCle" = 'detailing-complet');
                """);
            migrationBuilder.Sql("""
                INSERT INTO "Services" ("Categorie", "Nom", "DureeMinutes", "PrixTtc", "EstForfait", "Actif", "Ordre", "PrestationCle")
                SELECT 'Detailing', 'Protection carrosserie', NULL, NULL, TRUE, FALSE, 7, 'protection-carrosserie'
                WHERE NOT EXISTS (SELECT 1 FROM "Services" WHERE "PrestationCle" = 'protection-carrosserie');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM "Services" s WHERE s."PrestationCle" IN ('lavage-interieur', 'nettoyage-vapeur', 'detailing-complet', 'protection-carrosserie')
                  AND s."PrixTtc" IS NULL AND NOT EXISTS (SELECT 1 FROM "RendezVous" r WHERE r."ServiceId" = s."Id");
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_RendezVous_CategoriesVehicule_CategorieVehiculeId",
                table: "RendezVous");

            migrationBuilder.DropForeignKey(
                name: "FK_RendezVous_Vehicules_VehiculeId",
                table: "RendezVous");

            migrationBuilder.DropIndex(
                name: "IX_RendezVous_CategorieVehiculeId",
                table: "RendezVous");

            migrationBuilder.DropIndex(
                name: "IX_RendezVous_VehiculeId",
                table: "RendezVous");

            migrationBuilder.DropColumn(
                name: "PrestationCle",
                table: "Services");

            migrationBuilder.DropColumn(
                name: "CategorieVehiculeId",
                table: "RendezVous");

            migrationBuilder.DropColumn(
                name: "Options",
                table: "RendezVous");

            migrationBuilder.DropColumn(
                name: "Origine",
                table: "RendezVous");

            migrationBuilder.DropColumn(
                name: "PrixAnnonceTtc",
                table: "RendezVous");

            migrationBuilder.DropColumn(
                name: "StatutPrixAnnonce",
                table: "RendezVous");

            migrationBuilder.DropColumn(
                name: "VehiculeDescription",
                table: "RendezVous");

            migrationBuilder.DropColumn(
                name: "VehiculeId",
                table: "RendezVous");
        }
    }
}
