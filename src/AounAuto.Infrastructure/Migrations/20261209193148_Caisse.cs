using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Caisse : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CloturesCaisse",
                columns: table => new
                {
                    Jour = table.Column<DateOnly>(type: "date", nullable: false),
                    FermeeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    FermeePar = table.Column<Guid>(type: "uuid", nullable: false),
                    RecettesLavage = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    RecettesDetailing = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    RecettesMecanique = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    NombreVoitures = table.Column<int>(type: "integer", nullable: false),
                    DepensesLavage = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    DepensesDetailing = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    DepensesMecanique = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    DepensesCommunes = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CloturesCaisse", x => x.Jour);
                });

            migrationBuilder.CreateTable(
                name: "DemandesCorrection",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Jour = table.Column<DateOnly>(type: "date", nullable: false),
                    Type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    DepenseId = table.Column<Guid>(type: "uuid", nullable: true),
                    PassageId = table.Column<Guid>(type: "uuid", nullable: true),
                    Libelle = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Montant = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                    Colonne = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    MontantTtc = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                    Poste = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Motif = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    DemandeePar = table.Column<Guid>(type: "uuid", nullable: false),
                    DemandeeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Statut = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    TraiteePar = table.Column<Guid>(type: "uuid", nullable: true),
                    TraiteeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DemandesCorrection", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Depenses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Jour = table.Column<DateOnly>(type: "date", nullable: false),
                    Libelle = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Montant = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    Colonne = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreeePar = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Depenses", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Passages_Etape_PayeeLe",
                table: "Passages",
                columns: new[] { "Etape", "PayeeLe" });

            migrationBuilder.CreateIndex(
                name: "IX_DemandesCorrection_Statut",
                table: "DemandesCorrection",
                column: "Statut");

            migrationBuilder.CreateIndex(
                name: "IX_Depenses_Jour",
                table: "Depenses",
                column: "Jour");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CloturesCaisse");

            migrationBuilder.DropTable(
                name: "DemandesCorrection");

            migrationBuilder.DropTable(
                name: "Depenses");

            migrationBuilder.DropIndex(
                name: "IX_Passages_Etape_PayeeLe",
                table: "Passages");
        }
    }
}
