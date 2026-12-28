using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class IdentiteGarage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CouleurAction",
                table: "Reglages",
                type: "character varying(7)",
                maxLength: 7,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CouleurBarre",
                table: "Reglages",
                type: "character varying(7)",
                maxLength: 7,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ImagesGarage",
                columns: table => new
                {
                    Cle = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Fichier = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    TypeContenu = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ModifieeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ImagesGarage", x => x.Cle);
                });

            migrationBuilder.UpdateData(
                table: "Reglages",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "CouleurAction", "CouleurBarre" },
                values: new object[] { null, null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ImagesGarage");

            migrationBuilder.DropColumn(
                name: "CouleurAction",
                table: "Reglages");

            migrationBuilder.DropColumn(
                name: "CouleurBarre",
                table: "Reglages");
        }
    }
}
