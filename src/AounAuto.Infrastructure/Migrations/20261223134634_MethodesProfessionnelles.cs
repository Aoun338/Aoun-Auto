using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AounAuto.Infrastructure.Migrations
{
    /// <summary>
    /// Remplace les étapes de départ par des méthodes professionnelles, une par prestation. Les étapes ajoutées à la main par l'admin
    /// restent. Les voitures déjà commencées gardent leur fiche : c'est une copie.
    /// </summary>
    public partial class MethodesProfessionnelles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Numéros sous 10000 : étapes de départ. Au-dessus : copies faites pour les prestations sans numéro fixe (même libellé), ou ajouts de l'admin.
            migrationBuilder.Sql("""
                DELETE FROM "EtapesTravail" WHERE "Id" < 10000 OR "Libelle" IN (SELECT "Libelle" FROM "EtapesTravail" WHERE "Id" < 10000);
                """);
            migrationBuilder.Sql(DonneesTravail.InsertionEtapes());

            // Contrôle : on ne demande des pneus brillants que si la prestation les prévoit.
            migrationBuilder.Sql("""
                UPDATE "PointsControle" SET "Libelle" = 'Pneus propres (brillants si c''est prévu), sans projection sur la carrosserie'
                WHERE "Id" = 11 AND "Libelle" = 'Pneus nettoyés et lustrés, sans projection sur la carrosserie';

                -- Un nettoyage vapeur ne touche pas l'extérieur ; un detailing complet n'enlève pas les micro-rayures (c'est le polissage).
                UPDATE "PointsControle" p SET "SaufServices" = p."SaufServices" || s."Id"
                FROM "Services" s
                WHERE NOT s."Id" = ANY (p."SaufServices")
                    AND (s."PrestationCle" = 'nettoyage-vapeur' AND (p."Id" BETWEEN 6 AND 13 OR p."Id" BETWEEN 20 AND 23)
                        OR s."PrestationCle" = 'detailing-complet' AND p."Id" = 20);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Rien à défaire dans le schéma ; les anciennes listes ne sont pas remises.
        }
    }
}
