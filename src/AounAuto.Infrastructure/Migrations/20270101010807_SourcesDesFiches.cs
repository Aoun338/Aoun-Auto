using System;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SourcesDesFiches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Valeurs_NiveauLitres",
                table: "Vidanges",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "VidangeControleeParUnAutre",
                table: "Reglages",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Valeurs_NiveauLitres",
                table: "FichesMoteur",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RecherchesFiches",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Marque = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Modele = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Moteur = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Carburant = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Annee = table.Column<int>(type: "integer", nullable: true),
                    Le = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Par = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Etat = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    FicheMoteurId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecherchesFiches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecherchesFiches_FichesMoteur_FicheMoteurId",
                        column: x => x.FicheMoteurId,
                        principalTable: "FichesMoteur",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "SourcesFiches",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FicheMoteurId = table.Column<int>(type: "integer", nullable: false),
                    Donnee = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Valeur = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Nom = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Lien = table.Column<string>(type: "character varying(600)", maxLength: 600, nullable: true),
                    Niveau = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourcesFiches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SourcesFiches_FichesMoteur_FicheMoteurId",
                        column: x => x.FicheMoteurId,
                        principalTable: "FichesMoteur",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                table: "Reglages",
                keyColumn: "Id",
                keyValue: 1,
                column: "VidangeControleeParUnAutre",
                value: false);

            migrationBuilder.CreateIndex(
                name: "IX_RecherchesFiches_FicheMoteurId",
                table: "RecherchesFiches",
                column: "FicheMoteurId");

            migrationBuilder.CreateIndex(
                name: "IX_RecherchesFiches_Le",
                table: "RecherchesFiches",
                column: "Le");

            migrationBuilder.CreateIndex(
                name: "IX_SourcesFiches_FicheMoteurId",
                table: "SourcesFiches",
                column: "FicheMoteurId");

            migrationBuilder.Sql(DonneesFichesSourcees.Insertion());
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RecherchesFiches");

            migrationBuilder.DropTable(
                name: "SourcesFiches");

            migrationBuilder.DropColumn(
                name: "Valeurs_NiveauLitres",
                table: "Vidanges");

            migrationBuilder.DropColumn(
                name: "VidangeControleeParUnAutre",
                table: "Reglages");

            migrationBuilder.DropColumn(
                name: "Valeurs_NiveauLitres",
                table: "FichesMoteur");
        }
    }
}
