using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Remboursements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ReglementId",
                table: "Depenses",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DemandesRemboursement",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AchatId = table.Column<Guid>(type: "uuid", nullable: false),
                    Beneficiaire = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    EmployeId = table.Column<Guid>(type: "uuid", nullable: true),
                    MontantDemande = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    MontantApprouve = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                    TotalVerse = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    Statut = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    MotifRefus = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    AutoApprouvee = table.Column<bool>(type: "boolean", nullable: false),
                    CreePar = table.Column<Guid>(type: "uuid", nullable: false),
                    CreeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SoumisePar = table.Column<Guid>(type: "uuid", nullable: true),
                    SoumiseLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DecidePar = table.Column<Guid>(type: "uuid", nullable: true),
                    DecideLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DemandesRemboursement", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DemandesRemboursement_Achats_AchatId",
                        column: x => x.AchatId,
                        principalTable: "Achats",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "JournalFinancier",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Objet = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ObjetId = table.Column<Guid>(type: "uuid", nullable: false),
                    Action = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Details = table.Column<string>(type: "jsonb", nullable: true),
                    Motif = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    FaitPar = table.Column<Guid>(type: "uuid", nullable: false),
                    Le = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    AchatId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JournalFinancier", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Reglements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    AchatId = table.Column<Guid>(type: "uuid", nullable: false),
                    DemandeRemboursementId = table.Column<Guid>(type: "uuid", nullable: true),
                    Montant = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    Jour = table.Column<DateOnly>(type: "date", nullable: false),
                    Mode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DepenseId = table.Column<Guid>(type: "uuid", nullable: true),
                    AnnuleReglementId = table.Column<Guid>(type: "uuid", nullable: true),
                    AnnulationId = table.Column<Guid>(type: "uuid", nullable: true),
                    Note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    FaitPar = table.Column<Guid>(type: "uuid", nullable: false),
                    FaitLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reglements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Reglements_Achats_AchatId",
                        column: x => x.AchatId,
                        principalTable: "Achats",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reglements_DemandesRemboursement_DemandeRemboursementId",
                        column: x => x.DemandeRemboursementId,
                        principalTable: "DemandesRemboursement",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Depenses_ReglementId",
                table: "Depenses",
                column: "ReglementId");

            migrationBuilder.CreateIndex(
                name: "IX_DemandesRemboursement_AchatId",
                table: "DemandesRemboursement",
                column: "AchatId",
                unique: true,
                filter: "\"Statut\" <> 'Refusee'");

            migrationBuilder.CreateIndex(
                name: "IX_DemandesRemboursement_Statut",
                table: "DemandesRemboursement",
                column: "Statut");

            migrationBuilder.CreateIndex(
                name: "IX_JournalFinancier_AchatId",
                table: "JournalFinancier",
                column: "AchatId");

            migrationBuilder.CreateIndex(
                name: "IX_JournalFinancier_Le",
                table: "JournalFinancier",
                column: "Le");

            migrationBuilder.CreateIndex(
                name: "IX_JournalFinancier_Objet_ObjetId",
                table: "JournalFinancier",
                columns: new[] { "Objet", "ObjetId" });

            migrationBuilder.CreateIndex(
                name: "IX_Reglements_AchatId",
                table: "Reglements",
                column: "AchatId");

            migrationBuilder.CreateIndex(
                name: "IX_Reglements_AnnuleReglementId",
                table: "Reglements",
                column: "AnnuleReglementId",
                unique: true,
                filter: "\"AnnuleReglementId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Reglements_DemandeRemboursementId",
                table: "Reglements",
                column: "DemandeRemboursementId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "JournalFinancier");

            migrationBuilder.DropTable(
                name: "Reglements");

            migrationBuilder.DropTable(
                name: "DemandesRemboursement");

            migrationBuilder.DropIndex(
                name: "IX_Depenses_ReglementId",
                table: "Depenses");

            migrationBuilder.DropColumn(
                name: "ReglementId",
                table: "Depenses");
        }
    }
}
