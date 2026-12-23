using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CommandesFournisseurs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence<int>(
                name: "NumerosCommande");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CommandeEcarteeLe",
                table: "Produits",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "QuantiteCommande",
                table: "Produits",
                type: "numeric(10,3)",
                precision: 10,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LigneCommandeId",
                table: "LignesAchat",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CommandesFournisseur",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Numero = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "nextval('\"NumerosCommande\"')"),
                    FournisseurId = table.Column<Guid>(type: "uuid", nullable: true),
                    Statut = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CreePar = table.Column<Guid>(type: "uuid", nullable: true),
                    CreeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ValideePar = table.Column<Guid>(type: "uuid", nullable: true),
                    ValideeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    EnvoyeePar = table.Column<Guid>(type: "uuid", nullable: true),
                    EnvoyeeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LivraisonPrevue = table.Column<DateOnly>(type: "date", nullable: true),
                    TermineeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Motif = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommandesFournisseur", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CommandesFournisseur_Fournisseurs_FournisseurId",
                        column: x => x.FournisseurId,
                        principalTable: "Fournisseurs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LignesCommande",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CommandeId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProduitId = table.Column<Guid>(type: "uuid", nullable: true),
                    Libelle = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Quantite = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    QuantiteRecue = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    PrixEstime = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                    Automatique = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LignesCommande", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LignesCommande_CommandesFournisseur_CommandeId",
                        column: x => x.CommandeId,
                        principalTable: "CommandesFournisseur",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LignesCommande_Produits_ProduitId",
                        column: x => x.ProduitId,
                        principalTable: "Produits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "DroitsProfils",
                columns: new[] { "Module", "Role" },
                values: new object[] { "commandes", "gerant" });

            migrationBuilder.CreateIndex(
                name: "IX_LignesAchat_LigneCommandeId",
                table: "LignesAchat",
                column: "LigneCommandeId");

            migrationBuilder.CreateIndex(
                name: "IX_CommandesFournisseur_FournisseurId",
                table: "CommandesFournisseur",
                column: "FournisseurId",
                unique: true,
                filter: "\"Statut\" = 'AValider'")
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "IX_CommandesFournisseur_Numero",
                table: "CommandesFournisseur",
                column: "Numero",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommandesFournisseur_Statut",
                table: "CommandesFournisseur",
                column: "Statut");

            migrationBuilder.CreateIndex(
                name: "IX_LignesCommande_CommandeId",
                table: "LignesCommande",
                column: "CommandeId");

            migrationBuilder.CreateIndex(
                name: "IX_LignesCommande_ProduitId",
                table: "LignesCommande",
                column: "ProduitId");

            migrationBuilder.AddForeignKey(
                name: "FK_LignesAchat_LignesCommande_LigneCommandeId",
                table: "LignesAchat",
                column: "LigneCommandeId",
                principalTable: "LignesCommande",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_LignesAchat_LignesCommande_LigneCommandeId",
                table: "LignesAchat");

            migrationBuilder.DropTable(
                name: "LignesCommande");

            migrationBuilder.DropTable(
                name: "CommandesFournisseur");

            migrationBuilder.DropIndex(
                name: "IX_LignesAchat_LigneCommandeId",
                table: "LignesAchat");

            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "commandes", "gerant" });

            migrationBuilder.DropColumn(
                name: "CommandeEcarteeLe",
                table: "Produits");

            migrationBuilder.DropColumn(
                name: "QuantiteCommande",
                table: "Produits");

            migrationBuilder.DropColumn(
                name: "LigneCommandeId",
                table: "LignesAchat");

            migrationBuilder.DropSequence(
                name: "NumerosCommande");
        }
    }
}
