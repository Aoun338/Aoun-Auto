using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ModuleDiagnostic : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "DroitsProfils",
                columns: new[] { "Module", "Role" },
                values: new object[,]
                {
                    { "diagnostic", "gerant" },
                    { "diagnostic", "mecanicien" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "diagnostic", "gerant" });

            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "diagnostic", "mecanicien" });
        }
    }
}
