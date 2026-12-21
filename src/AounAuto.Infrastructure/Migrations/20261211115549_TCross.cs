using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class TCross : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "ModelesVehicule",
                columns: new[] { "Id", "CategorieVehiculeId", "Marque", "Modele", "Photo" },
                values: new object[] { 115, 4, "Volkswagen", "T-Cross", null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "ModelesVehicule",
                keyColumn: "Id",
                keyValue: 115);
        }
    }
}
