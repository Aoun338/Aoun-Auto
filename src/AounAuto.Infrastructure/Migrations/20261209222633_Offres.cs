using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Offres : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CoutMessageMarketingUsd",
                table: "Reglages",
                type: "numeric(10,3)",
                precision: 10,
                scale: 3,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "LimiteCodesNouveauxParHeure",
                table: "Reglages",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "BonId",
                table: "Passages",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MontantAvantRemise",
                table: "Passages",
                type: "numeric(10,3)",
                precision: 10,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "AccepteOffres",
                table: "Clients",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AccepteOffresLe",
                table: "Clients",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "DateNaissance",
                table: "Clients",
                type: "date",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EnvoisOffres",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OffreId = table.Column<int>(type: "integer", nullable: false),
                    ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Annee = table.Column<int>(type: "integer", nullable: false),
                    Le = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Resultat = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EnvoisOffres", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Offres",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Nom = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Description = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Etat = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DebutLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    FinLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Declencheur = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    PosteDeclencheur = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    NombrePassages = table.Column<int>(type: "integer", nullable: true),
                    Cadeau = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    PosteCadeau = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Quantite = table.Column<int>(type: "integer", nullable: false),
                    Pourcentage = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                    MaxClients = table.Column<int>(type: "integer", nullable: true),
                    ValiditeJours = table.Column<int>(type: "integer", nullable: true),
                    CreeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Offres", x => x.Id);
                    table.CheckConstraint("CK_Offres_Pourcentage", "\"Pourcentage\" IS NULL OR (\"Pourcentage\" > 0 AND \"Pourcentage\" <= 100)");
                });

            migrationBuilder.CreateTable(
                name: "Bons",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OffreId = table.Column<int>(type: "integer", nullable: false),
                    ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpireLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    PassageOrigineId = table.Column<Guid>(type: "uuid", nullable: true),
                    PassageUtiliseId = table.Column<Guid>(type: "uuid", nullable: true),
                    UtiliseLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    AnneeAnniversaire = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bons", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Bons_Offres_OffreId",
                        column: x => x.OffreId,
                        principalTable: "Offres",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Participations",
                columns: table => new
                {
                    OffreId = table.Column<int>(type: "integer", nullable: false),
                    ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                    InscritLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Participations", x => new { x.OffreId, x.ClientId });
                    table.ForeignKey(
                        name: "FK_Participations_Offres_OffreId",
                        column: x => x.OffreId,
                        principalTable: "Offres",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Offres",
                columns: new[] { "Id", "Cadeau", "CreeLe", "DebutLe", "Declencheur", "Description", "Etat", "FinLe", "MaxClients", "Nom", "NombrePassages", "PosteCadeau", "PosteDeclencheur", "Pourcentage", "Quantite", "ValiditeJours" },
                values: new object[,]
                {
                    { 1, "PassageOffert", new DateTimeOffset(new DateTime(2026, 12, 9, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "CumulPassages", "5 lavages payés, le 6e est offert.", "Active", null, 50, "Carte fidélité", 5, "Lavage", "Lavage", null, 1, null },
                    { 2, "Remise", new DateTimeOffset(new DateTime(2026, 12, 9, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "PremierPassage", null, "Brouillon", null, null, "−20 % sur le premier detailing", null, "Detailing", "Detailing", 20m, 1, null },
                    { 3, "PassageOffert", new DateTimeOffset(new DateTime(2026, 12, 9, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Anniversaire", null, "Brouillon", null, null, "Lavage d'anniversaire", null, "Lavage", null, null, 1, null },
                    { 4, "PassageOffert", new DateTimeOffset(new DateTime(2026, 12, 9, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "ApresPassage", null, "Brouillon", null, null, "3 lavages offerts après un detailing", null, "Lavage", "Detailing", null, 3, 90 },
                    { 5, "Remise", new DateTimeOffset(new DateTime(2026, 12, 9, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Campagne", "−15 % sur tous les services", "Brouillon", null, null, "Promo Aïd", null, null, null, 15m, 1, null }
                });

            migrationBuilder.UpdateData(
                table: "Reglages",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "CoutMessageMarketingUsd", "LimiteCodesNouveauxParHeure" },
                values: new object[] { 0.0225m, 30 });

            migrationBuilder.CreateIndex(
                name: "IX_Bons_ClientId",
                table: "Bons",
                column: "ClientId");

            migrationBuilder.CreateIndex(
                name: "IX_Bons_OffreId_ClientId_AnneeAnniversaire",
                table: "Bons",
                columns: new[] { "OffreId", "ClientId", "AnneeAnniversaire" },
                unique: true,
                filter: "\"AnneeAnniversaire\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Bons_PassageOrigineId",
                table: "Bons",
                column: "PassageOrigineId");

            migrationBuilder.CreateIndex(
                name: "IX_Bons_PassageUtiliseId",
                table: "Bons",
                column: "PassageUtiliseId",
                unique: true,
                filter: "\"PassageUtiliseId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_EnvoisOffres_OffreId_ClientId_Annee",
                table: "EnvoisOffres",
                columns: new[] { "OffreId", "ClientId", "Annee" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Bons");

            migrationBuilder.DropTable(
                name: "EnvoisOffres");

            migrationBuilder.DropTable(
                name: "Participations");

            migrationBuilder.DropTable(
                name: "Offres");

            migrationBuilder.DropColumn(
                name: "CoutMessageMarketingUsd",
                table: "Reglages");

            migrationBuilder.DropColumn(
                name: "LimiteCodesNouveauxParHeure",
                table: "Reglages");

            migrationBuilder.DropColumn(
                name: "BonId",
                table: "Passages");

            migrationBuilder.DropColumn(
                name: "MontantAvantRemise",
                table: "Passages");

            migrationBuilder.DropColumn(
                name: "AccepteOffres",
                table: "Clients");

            migrationBuilder.DropColumn(
                name: "AccepteOffresLe",
                table: "Clients");

            migrationBuilder.DropColumn(
                name: "DateNaissance",
                table: "Clients");
        }
    }
}
