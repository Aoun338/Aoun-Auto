using System;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace AounAuto.Infrastructure.Migrations
{
    /// <summary>
    /// Vidange guidée : fiches moteur (à vérifier), étapes avec les valeurs du moteur, points de contrôle réservés aux vidanges.
    /// </summary>
    public partial class VidangeGuidee : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FicheMoteurId",
                table: "Vehicules",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Vidange",
                table: "Services",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "VidangeSeulement",
                table: "PointsControle",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "Vital",
                table: "PointsControle",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "FichesMoteur",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Marque = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Modele = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Moteur = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    CodeMoteur = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Carburant = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    AnneeDebut = table.Column<int>(type: "integer", nullable: true),
                    AnneeFin = table.Column<int>(type: "integer", nullable: true),
                    Sources = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Actif = table.Column<bool>(type: "boolean", nullable: false),
                    VerifieePar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    VerifieeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Valeurs_Attention = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Valeurs_AutresOutils = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Valeurs_CoupleBouchon = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: true),
                    Valeurs_CoupleFiltre = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: true),
                    Valeurs_FiltreAir = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Valeurs_FiltreCarburant = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Valeurs_FiltreHabitacle = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Valeurs_FiltreHuile = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Valeurs_JointBouchon = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Valeurs_Litres = table.Column<decimal>(type: "numeric(4,2)", precision: 4, scale: 2, nullable: true),
                    Valeurs_Norme = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Valeurs_NoteLitres = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Valeurs_OutilBouchon = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Valeurs_OutilFiltre = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Valeurs_TypeFiltre = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Valeurs_Viscosite = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FichesMoteur", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Vidanges",
                columns: table => new
                {
                    PassageId = table.Column<Guid>(type: "uuid", nullable: false),
                    FicheMoteurId = table.Column<int>(type: "integer", nullable: true),
                    Moteur = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: false),
                    Carburant = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    FicheVerifiee = table.Column<bool>(type: "boolean", nullable: false),
                    AvecFiltreAir = table.Column<bool>(type: "boolean", nullable: false),
                    AvecFiltreHabitacle = table.Column<bool>(type: "boolean", nullable: false),
                    AvecFiltreCarburant = table.Column<bool>(type: "boolean", nullable: false),
                    LitresVerses = table.Column<decimal>(type: "numeric(4,2)", precision: 4, scale: 2, nullable: true),
                    HuileUtilisee = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    FiltresPoses = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    ParId = table.Column<Guid>(type: "uuid", nullable: true),
                    Par = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Le = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Valeurs_Attention = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Valeurs_AutresOutils = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Valeurs_CoupleBouchon = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: true),
                    Valeurs_CoupleFiltre = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: true),
                    Valeurs_FiltreAir = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Valeurs_FiltreCarburant = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Valeurs_FiltreHabitacle = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Valeurs_FiltreHuile = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Valeurs_JointBouchon = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Valeurs_Litres = table.Column<decimal>(type: "numeric(4,2)", precision: 4, scale: 2, nullable: true),
                    Valeurs_Norme = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Valeurs_NoteLitres = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Valeurs_OutilBouchon = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Valeurs_OutilFiltre = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Valeurs_TypeFiltre = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Valeurs_Viscosite = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Vidanges", x => x.PassageId);
                    table.ForeignKey(
                        name: "FK_Vidanges_FichesMoteur_FicheMoteurId",
                        column: x => x.FicheMoteurId,
                        principalTable: "FichesMoteur",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Vidanges_Passages_PassageId",
                        column: x => x.PassageId,
                        principalTable: "Passages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "PointsControle",
                columns: new[] { "Id", "Actif", "Libelle", "Ordre", "Postes", "SaufServices", "Section", "VidangeSeulement", "Vital" },
                values: new object[,]
                {
                    { 60, true, "Sous la voiture : bouchon de carter en place et serré, trait de peinture visible", 0, new[] { 2 }, new int[0], "Vidange : avant de démarrer", true, true },
                    { 61, true, "Joint du bouchon neuf : le technicien montre l'ancien joint", 1, new[] { 2 }, new int[0], "Vidange : avant de démarrer", true, true },
                    { 62, true, "Filtre à huile serré, bonne référence, aucun joint qui dépasse", 2, new[] { 2 }, new int[0], "Vidange : avant de démarrer", true, true },
                    { 63, true, "Bidon regardé : viscosité et norme identiques à la fiche", 3, new[] { 2 }, new int[0], "Vidange : avant de démarrer", true, true },
                    { 64, true, "Jauge lue par vous : l'huile est là, entre le mini et le maxi", 4, new[] { 2 }, new int[0], "Vidange : avant de démarrer", true, true },
                    { 65, true, "Bouchon de remplissage et jauge bien remis", 5, new[] { 2 }, new int[0], "Vidange : avant de démarrer", true, true },
                    { 66, true, "Voyant d'huile éteint en quelques secondes, sinon moteur coupé tout de suite", 6, new[] { 2 }, new int[0], "Vidange : moteur démarré par vous", true, true },
                    { 67, true, "Moteur tournant : aucune goutte au bouchon ni au filtre", 7, new[] { 2 }, new int[0], "Vidange : moteur démarré par vous", true, true },
                    { 68, true, "Moteur arrêté 5 minutes : niveau remis entre le mini et le maxi", 8, new[] { 2 }, new int[0], "Vidange : moteur démarré par vous", true, true },
                    { 69, true, "Compteur d'entretien remis à zéro", 325, new[] { 2 }, new int[0], "Mécanique", true, false }
                });

            migrationBuilder.UpdateData(
                table: "Services",
                keyColumn: "Id",
                keyValue: 9,
                column: "Vidange",
                value: true);

            migrationBuilder.CreateIndex(
                name: "IX_Vehicules_FicheMoteurId",
                table: "Vehicules",
                column: "FicheMoteurId");

            migrationBuilder.CreateIndex(
                name: "IX_FichesMoteur_Marque_Modele",
                table: "FichesMoteur",
                columns: new[] { "Marque", "Modele" });

            migrationBuilder.CreateIndex(
                name: "IX_Vidanges_FicheMoteurId",
                table: "Vidanges",
                column: "FicheMoteurId");

            migrationBuilder.AddForeignKey(
                name: "FK_Vehicules_FichesMoteur_FicheMoteurId",
                table: "Vehicules",
                column: "FicheMoteurId",
                principalTable: "FichesMoteur",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.Sql(DonneesVidange.InsertionFiches());
            migrationBuilder.Sql(DonneesVidange.RemplacementEtapes());

            // Les points propres à la vidange remplacent ces points généraux : bouchons et jauge, fuite, voyant, roues.
            migrationBuilder.Sql("""
                UPDATE "PointsControle" SET "SaufServices" = "SaufServices" || 9 WHERE "Id" IN (26, 27, 28, 29) AND NOT 9 = ANY ("SaufServices");
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Vehicules_FichesMoteur_FicheMoteurId",
                table: "Vehicules");

            migrationBuilder.DropTable(
                name: "Vidanges");

            migrationBuilder.DropTable(
                name: "FichesMoteur");

            migrationBuilder.DropIndex(
                name: "IX_Vehicules_FicheMoteurId",
                table: "Vehicules");

            migrationBuilder.DeleteData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 60);

            migrationBuilder.DeleteData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 61);

            migrationBuilder.DeleteData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 62);

            migrationBuilder.DeleteData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 63);

            migrationBuilder.DeleteData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 64);

            migrationBuilder.DeleteData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 65);

            migrationBuilder.DeleteData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 66);

            migrationBuilder.DeleteData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 67);

            migrationBuilder.DeleteData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 68);

            migrationBuilder.DeleteData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 69);

            migrationBuilder.DropColumn(
                name: "FicheMoteurId",
                table: "Vehicules");

            migrationBuilder.DropColumn(
                name: "Vidange",
                table: "Services");

            migrationBuilder.DropColumn(
                name: "VidangeSeulement",
                table: "PointsControle");

            migrationBuilder.DropColumn(
                name: "Vital",
                table: "PointsControle");
        }
    }
}
