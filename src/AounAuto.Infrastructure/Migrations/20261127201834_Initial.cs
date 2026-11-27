using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Options",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Nom = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    PrixFixe = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                    PourcentageSupplement = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                    Actif = table.Column<bool>(type: "boolean", nullable: false),
                    Ordre = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Options", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Reglages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    Nom = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Adresse = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    LienGoogleMaps = table.Column<string>(type: "text", nullable: true),
                    Telephone = table.Column<string>(type: "text", nullable: true),
                    Ouverture = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    Fermeture = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    JoursFermeture = table.Column<int[]>(type: "integer[]", nullable: false),
                    NombrePostes = table.Column<int>(type: "integer", nullable: false),
                    TauxTva = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    TauxMainOeuvreHoraire = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    MargePieces = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    DelaiRelanceMinutes = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reglages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Services",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Categorie = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Nom = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    DureeMinutes = table.Column<int>(type: "integer", nullable: true),
                    PrixTtc = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                    EstForfait = table.Column<bool>(type: "boolean", nullable: false),
                    Actif = table.Column<bool>(type: "boolean", nullable: false),
                    Ordre = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Services", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "Options",
                columns: new[] { "Id", "Actif", "Nom", "Ordre", "PourcentageSupplement", "PrixFixe" },
                values: new object[,]
                {
                    { 1, true, "Désodorisation", 1, null, 10.000m },
                    { 2, true, "Lavage moteur", 2, null, 25.000m },
                    { 3, true, "Rénovation des phares", 3, null, 60.000m },
                    { 4, true, "Traitement céramique", 4, null, null },
                    { 5, true, "Cire de protection", 5, null, 20.000m },
                    { 6, true, "Nettoyage siège bébé", 6, null, 15.000m },
                    { 7, true, "Supplément SUV / 4x4", 7, 20m, null },
                    { 8, true, "Prise et retour du véhicule à domicile", 8, null, null }
                });

            migrationBuilder.InsertData(
                table: "Reglages",
                columns: new[] { "Id", "Adresse", "DelaiRelanceMinutes", "Fermeture", "JoursFermeture", "LienGoogleMaps", "MargePieces", "Nom", "NombrePostes", "Ouverture", "TauxMainOeuvreHoraire", "TauxTva", "Telephone" },
                values: new object[] { 1, "À compléter", 60, new TimeOnly(18, 0, 0), new[] { 0 }, null, 30m, "Aoun Auto", 4, new TimeOnly(8, 0, 0), 35.000m, 19m, null });

            migrationBuilder.InsertData(
                table: "Services",
                columns: new[] { "Id", "Actif", "Categorie", "DureeMinutes", "EstForfait", "Nom", "Ordre", "PrixTtc" },
                values: new object[,]
                {
                    { 1, true, "Lavage", 30, true, "Lavage simple extérieur", 1, 20.000m },
                    { 2, true, "Lavage", 60, true, "Lavage complet (intérieur + extérieur)", 2, 35.000m },
                    { 3, true, "Lavage", 90, true, "Lavage premium (complet + cire + pneus brillants)", 3, 60.000m },
                    { 4, true, "Detailing", 120, true, "Nettoyage intérieur approfondi", 1, 120.000m },
                    { 5, true, "Detailing", 180, true, "Detailing intérieur complet (shampoing sièges, tapis, plastiques)", 2, 180.000m },
                    { 6, true, "Detailing", 240, true, "Polissage 1 étape (brillance)", 3, 300.000m },
                    { 7, true, "Detailing", 600, true, "Polissage complet (correction multi-étapes + protection)", 4, 500.000m },
                    { 8, true, "Mecanique", null, true, "Diagnostic", 1, 30.000m },
                    { 9, true, "Mecanique", null, true, "Vidange + filtres (main d'œuvre, hors pièces)", 2, 40.000m },
                    { 10, true, "Mecanique", null, true, "Plaquettes de frein (main d'œuvre)", 3, 60.000m },
                    { 11, true, "Mecanique", null, false, "Autres travaux", 4, null }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Options");

            migrationBuilder.DropTable(
                name: "Reglages");

            migrationBuilder.DropTable(
                name: "Services");
        }
    }
}
