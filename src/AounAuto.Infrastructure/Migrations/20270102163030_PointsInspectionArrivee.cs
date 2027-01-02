using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PointsInspectionArrivee : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Reception",
                table: "PointsControle",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Points",
                table: "Inspections",
                type: "jsonb",
                nullable: true);

            // Inspections déjà enregistrées : liste vide, pas une valeur absente.
            migrationBuilder.Sql("""UPDATE "Inspections" SET "Points" = '[]' WHERE "Points" IS NULL;""");

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 1,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 2,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 3,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 4,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 5,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 6,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 7,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 8,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 9,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 10,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 11,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 12,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 13,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 14,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 15,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 16,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 17,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 18,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 19,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 20,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 21,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 22,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 23,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 24,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 25,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 26,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 27,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 28,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 29,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 30,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 31,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 32,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 33,
                column: "Reception",
                value: false);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 34,
                column: "Reception",
                value: false);

            migrationBuilder.InsertData(
                table: "PointsControle",
                columns: new[] { "Id", "Actif", "Libelle", "Ordre", "Postes", "Reception", "SaufServices", "Section" },
                values: new object[,]
                {
                    { 101, true, "Tour complet de la voiture (360°)", 1010, new[] { 3 }, true, new int[0], "Extérieur" },
                    { 102, true, "Rayures et bosses", 1020, new[] { 3 }, true, new int[0], "Extérieur" },
                    { 103, true, "Éclats de peinture, peinture ou vernis qui se décolle", 1030, new[] { 3 }, true, new int[0], "Extérieur" },
                    { 104, true, "Jantes : rayures et traces de trottoir", 1040, new[] { 3 }, true, new int[0], "Extérieur" },
                    { 105, true, "Vitres et phares : fissures, impacts", 1050, new[] { 3 }, true, new int[0], "Extérieur" },
                    { 106, true, "Plastiques, joints et baguettes extérieurs", 1060, new[] { 3 }, true, new int[0], "Extérieur" },
                    { 107, true, "Écrans et compteur", 1070, new[] { 3 }, true, new int[0], "Intérieur" },
                    { 108, true, "Volant et boutons", 1080, new[] { 3 }, true, new int[0], "Intérieur" },
                    { 109, true, "Sièges et garnitures", 1090, new[] { 3 }, true, new int[0], "Intérieur" },
                    { 110, true, "Ciel de toit et habillages intérieurs", 1100, new[] { 3 }, true, new int[0], "Intérieur" },
                    { 111, true, "Taches, déchirures et brûlures déjà présentes", 1110, new[] { 3 }, true, new int[0], "Intérieur" },
                    { 112, true, "Client informé des défauts avant de commencer", 1120, new[] { 3 }, true, new int[0], "Avec le client" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 101);

            migrationBuilder.DeleteData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 102);

            migrationBuilder.DeleteData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 103);

            migrationBuilder.DeleteData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 104);

            migrationBuilder.DeleteData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 105);

            migrationBuilder.DeleteData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 106);

            migrationBuilder.DeleteData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 107);

            migrationBuilder.DeleteData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 108);

            migrationBuilder.DeleteData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 109);

            migrationBuilder.DeleteData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 110);

            migrationBuilder.DeleteData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 111);

            migrationBuilder.DeleteData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 112);

            migrationBuilder.DropColumn(
                name: "Reception",
                table: "PointsControle");

            migrationBuilder.DropColumn(
                name: "Points",
                table: "Inspections");
        }
    }
}
