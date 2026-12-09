using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PostesParType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "NombrePostes",
                table: "Reglages",
                newName: "PostesMecanique");

            migrationBuilder.AddColumn<int>(
                name: "PostesLavage",
                table: "Reglages",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FinPrevueLe",
                table: "Passages",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<string>(
                name: "Poste",
                table: "Passages",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Lavage");

            // Voitures existantes : poste de lavage, une heure de travail ; le gérant peut corriger la durée dans Atelier.
            migrationBuilder.Sql("UPDATE \"Passages\" SET \"FinPrevueLe\" = \"RecueLe\" + interval '1 hour';");

            migrationBuilder.UpdateData(
                table: "Reglages",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "PostesLavage", "PostesMecanique" },
                values: new object[] { 1, 1 });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PostesLavage",
                table: "Reglages");

            migrationBuilder.DropColumn(
                name: "FinPrevueLe",
                table: "Passages");

            migrationBuilder.DropColumn(
                name: "Poste",
                table: "Passages");

            migrationBuilder.RenameColumn(
                name: "PostesMecanique",
                table: "Reglages",
                newName: "NombrePostes");

            migrationBuilder.UpdateData(
                table: "Reglages",
                keyColumn: "Id",
                keyValue: 1,
                column: "NombrePostes",
                value: 4);
        }
    }
}
