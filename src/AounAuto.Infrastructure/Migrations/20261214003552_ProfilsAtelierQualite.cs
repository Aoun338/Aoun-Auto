using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ProfilsAtelierQualite : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ControleQualiteObligatoire",
                table: "Reglages",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ControlesQualite",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PassageId = table.Column<Guid>(type: "uuid", nullable: false),
                    Statut = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Tour = table.Column<int>(type: "integer", nullable: false),
                    DemandeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DemandePar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ControleLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ControlePar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Remarque = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Reponses = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ControlesQualite", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ControlesQualite_Passages_PassageId",
                        column: x => x.PassageId,
                        principalTable: "Passages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DemandesAccesMecanique",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CompteId = table.Column<Guid>(type: "uuid", nullable: false),
                    NomCompte = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Jour = table.Column<DateOnly>(type: "date", nullable: false),
                    Motif = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Statut = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DemandeeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DecideeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DecideePar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DemandesAccesMecanique", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PointsControle",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:IdentitySequenceOptions", "'1000', '1', '', '', 'False', '1'")
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Section = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Libelle = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Postes = table.Column<int[]>(type: "integer[]", nullable: false),
                    Ordre = table.Column<int>(type: "integer", nullable: false),
                    Actif = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PointsControle", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "PointsControle",
                columns: new[] { "Id", "Actif", "Libelle", "Ordre", "Postes", "Section" },
                values: new object[,]
                {
                    { 1, true, "Kilométrage et carburant identiques à l'état des lieux", 10, new int[0], "Remise au client" },
                    { 2, true, "Aucun nouveau dégât par rapport à l'état des lieux (rayure, bosse, éclat)", 20, new int[0], "Remise au client" },
                    { 3, true, "Objets personnels du client présents et remis à leur place", 30, new int[0], "Remise au client" },
                    { 4, true, "Siège, rétroviseurs et radio réglés comme à l'arrivée", 40, new int[0], "Remise au client" },
                    { 5, true, "Protections retirées (housses, tapis papier, protège-volant)", 50, new int[0], "Remise au client" },
                    { 6, true, "Carrosserie propre, sans trace de shampooing ni coulure", 60, new[] { 1, 3 }, "Extérieur" },
                    { 7, true, "Carrosserie séchée : aucune goutte ni trace d'eau", 70, new[] { 1, 3 }, "Extérieur" },
                    { 8, true, "Vitres, pare-brise et rétroviseurs sans trace ni voile", 80, new[] { 1, 3 }, "Extérieur" },
                    { 9, true, "Optiques avant et arrière propres", 90, new[] { 1, 3 }, "Extérieur" },
                    { 10, true, "Jantes et étriers propres, sans poussière de frein", 100, new[] { 1, 3 }, "Extérieur" },
                    { 11, true, "Pneus nettoyés et lustrés, sans projection sur la carrosserie", 110, new[] { 1, 3 }, "Extérieur" },
                    { 12, true, "Passages de roue et bas de caisse rincés", 120, new[] { 1, 3 }, "Extérieur" },
                    { 13, true, "Encadrements, seuils de porte et trappe à carburant essuyés", 130, new[] { 1, 3 }, "Extérieur" },
                    { 14, true, "Sols, tapis et coffre aspirés", 140, new[] { 1, 3 }, "Intérieur" },
                    { 15, true, "Sièges propres, sans tache ni miette (rails compris)", 150, new[] { 1, 3 }, "Intérieur" },
                    { 16, true, "Tableau de bord, console et contre-portes dépoussiérés", 160, new[] { 1, 3 }, "Intérieur" },
                    { 17, true, "Vitres intérieures sans buée ni trace", 170, new[] { 1, 3 }, "Intérieur" },
                    { 18, true, "Volant, poignées et ceintures propres", 180, new[] { 1, 3 }, "Intérieur" },
                    { 19, true, "Aucune odeur forte de produit, aucune humidité", 190, new[] { 1, 3 }, "Intérieur" },
                    { 20, true, "Peinture vérifiée à la lampe : ni hologramme ni micro-rayure", 200, new[] { 3 }, "Detailing" },
                    { 21, true, "Aucun résidu de polish ou de cire (joints, logos, plastiques)", 210, new[] { 3 }, "Detailing" },
                    { 22, true, "Plastiques extérieurs rénovés de façon uniforme", 220, new[] { 3 }, "Detailing" },
                    { 23, true, "Protection (cire ou céramique) appliquée sur toute la surface", 230, new[] { 3 }, "Detailing" },
                    { 24, true, "Cuirs et tissus nettoyés, sans auréole", 240, new[] { 3 }, "Detailing" },
                    { 25, true, "Niveaux contrôlés : huile, refroidissement, frein, lave-glace", 250, new[] { 2 }, "Mécanique" },
                    { 26, true, "Bouchons, jauge et capot bien fermés", 260, new[] { 2 }, "Mécanique" },
                    { 27, true, "Aucune fuite sous le véhicule", 270, new[] { 2 }, "Mécanique" },
                    { 28, true, "Roues serrées au couple (si elles ont été démontées)", 280, new[] { 2 }, "Mécanique" },
                    { 29, true, "Aucun voyant allumé au tableau de bord, moteur tournant", 290, new[] { 2 }, "Mécanique" },
                    { 30, true, "Essai routier fait : freinage, direction, aucun bruit anormal", 300, new[] { 2 }, "Mécanique" },
                    { 31, true, "Pièces remplacées mises de côté pour le client", 310, new[] { 2 }, "Mécanique" },
                    { 32, true, "Prochaine vidange notée (étiquette ou carnet)", 320, new[] { 2 }, "Mécanique" },
                    { 33, true, "Aucune trace de graisse (volant, levier, sièges, poignées, carrosserie)", 330, new[] { 2 }, "Mécanique" },
                    { 34, true, "Outils, chiffons et bouchons retirés du véhicule", 340, new[] { 2 }, "Mécanique" }
                });

            migrationBuilder.UpdateData(
                table: "Reglages",
                keyColumn: "Id",
                keyValue: 1,
                column: "ControleQualiteObligatoire",
                value: false);

            migrationBuilder.CreateIndex(
                name: "IX_ControlesQualite_PassageId",
                table: "ControlesQualite",
                column: "PassageId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DemandesAccesMecanique_CompteId_Jour",
                table: "DemandesAccesMecanique",
                columns: new[] { "CompteId", "Jour" });

            migrationBuilder.CreateIndex(
                name: "IX_DemandesAccesMecanique_Jour",
                table: "DemandesAccesMecanique",
                column: "Jour");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ControlesQualite");

            migrationBuilder.DropTable(
                name: "DemandesAccesMecanique");

            migrationBuilder.DropTable(
                name: "PointsControle");

            migrationBuilder.DropColumn(
                name: "ControleQualiteObligatoire",
                table: "Reglages");
        }
    }
}
