using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CouleurEtDegats3D : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Couleur",
                table: "Vehicules",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "X",
                table: "DegatsInspection",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Y",
                table: "DegatsInspection",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Z",
                table: "DegatsInspection",
                type: "double precision",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "Couleur", table: "Vehicules");
            migrationBuilder.DropColumn(name: "X", table: "DegatsInspection");
            migrationBuilder.DropColumn(name: "Y", table: "DegatsInspection");
            migrationBuilder.DropColumn(name: "Z", table: "DegatsInspection");
        }
    }
}
