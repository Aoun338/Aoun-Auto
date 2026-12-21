using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PrestationRenovationPhares : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Écrit à la main : une base de développement peut déjà avoir un service n° 12 créé dans l'appli.
            migrationBuilder.Sql("""
                INSERT INTO "Services" ("Id", "Actif", "Categorie", "DureeMinutes", "EstForfait", "Nom", "Ordre", "PrestationCle", "PrixTtc")
                VALUES (12, false, 'Detailing', NULL, true, 'Rénovation des phares', 5, 'renovation-phares', 60.000)
                ON CONFLICT ("Id") DO NOTHING;
                SELECT setval(pg_get_serial_sequence('"Services"', 'Id'), GREATEST((SELECT MAX("Id") FROM "Services"), 1));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "Services" WHERE "Id" = 12 AND "PrestationCle" = 'renovation-phares';""");
        }
    }
}
