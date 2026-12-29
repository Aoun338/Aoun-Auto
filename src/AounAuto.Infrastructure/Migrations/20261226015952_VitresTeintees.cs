using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AounAuto.Infrastructure.Migrations
{
    /// <summary>
    /// Nouvelle prestation « Vitres teintées », avec sa fiche de travail. Masquée au départ : ni prix ni durée ne sont connus, et la règle
    /// tunisienne reste à confirmer. L'admin saisit la durée et les prix, puis l'active dans le catalogue.
    /// </summary>
    public partial class VitresTeintees : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Pas d'Id fixe : le numéro suivant est peut-être déjà pris par un service créé dans l'appli.
            migrationBuilder.Sql("""
                INSERT INTO "Services" ("Categorie", "Nom", "DureeMinutes", "PrixTtc", "EstForfait", "Actif", "Ordre", "PrestationCle")
                SELECT 'Detailing', 'Vitres teintées arrière (vitres latérales arrière et lunette)', NULL, NULL, true, false,
                    COALESCE((SELECT MAX("Ordre") FROM "Services" WHERE "Categorie" = 'Detailing'), 0) + 1, 'vitres-teintees'
                WHERE NOT EXISTS (SELECT 1 FROM "Services" WHERE "PrestationCle" = 'vitres-teintees');
                """);
            migrationBuilder.Sql(DonneesTravail.InsertionVitresTeintees());

            // La pose ne lave pas la voiture : on garde les points de remise, les vitres (8) et l'absence d'odeur et d'humidité (19).
            // Le point 17 (« sans buée ») est retiré, car un léger voile est normal tant que le film sèche.
            migrationBuilder.Sql("""
                UPDATE "PointsControle" p SET "SaufServices" = p."SaufServices" || s."Id"
                FROM "Services" s
                WHERE s."PrestationCle" = 'vitres-teintees' AND NOT s."Id" = ANY (p."SaufServices")
                    AND (p."Id" IN (6, 7) OR p."Id" BETWEEN 9 AND 18 OR p."Id" BETWEEN 20 AND 24);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Rien à défaire dans le schéma. La prestation reste : des voitures ou des rendez-vous peuvent déjà l'utiliser.
        }
    }
}
