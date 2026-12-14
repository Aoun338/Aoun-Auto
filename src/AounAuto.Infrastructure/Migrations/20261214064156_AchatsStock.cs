using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AchatsStock : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AchatId",
                table: "Depenses",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CategoriesProduit",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Nom = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Ordre = table.Column<int>(type: "integer", nullable: false),
                    ColonneCaisse = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CategoriesProduit", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Fournisseurs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Nom = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    MatriculeFiscal = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    Telephone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    Adresse = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Actif = table.Column<bool>(type: "boolean", nullable: false),
                    CreeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Fournisseurs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Achats",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FournisseurId = table.Column<Guid>(type: "uuid", nullable: true),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    NumeroFacture = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    CategorieId = table.Column<int>(type: "integer", nullable: false),
                    TotalHt = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    TotalTva = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    Timbre = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    TotalTtc = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    TotalFacture = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                    PayePar = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    EmployeId = table.Column<Guid>(type: "uuid", nullable: true),
                    ModePaiement = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Paye = table.Column<bool>(type: "boolean", nullable: false),
                    Statut = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreePar = table.Column<Guid>(type: "uuid", nullable: false),
                    CreeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ValidePar = table.Column<Guid>(type: "uuid", nullable: true),
                    ValideLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    AnnulePar = table.Column<Guid>(type: "uuid", nullable: true),
                    AnnuleLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    MotifAnnulation = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    DepenseId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Achats", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Achats_CategoriesProduit_CategorieId",
                        column: x => x.CategorieId,
                        principalTable: "CategoriesProduit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Achats_Fournisseurs_FournisseurId",
                        column: x => x.FournisseurId,
                        principalTable: "Fournisseurs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Produits",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Nom = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    CategorieId = table.Column<int>(type: "integer", nullable: false),
                    Marque = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Reference = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Compatibilite = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Unite = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Quantite = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    CoutMoyen = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    PrixVente = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                    SeuilMinimum = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                    FournisseurId = table.Column<Guid>(type: "uuid", nullable: true),
                    Emplacement = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    Actif = table.Column<bool>(type: "boolean", nullable: false),
                    CreeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Produits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Produits_CategoriesProduit_CategorieId",
                        column: x => x.CategorieId,
                        principalTable: "CategoriesProduit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Produits_Fournisseurs_FournisseurId",
                        column: x => x.FournisseurId,
                        principalTable: "Fournisseurs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "PiecesJointes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AchatId = table.Column<Guid>(type: "uuid", nullable: false),
                    Fichier = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    TypeContenu = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Octets = table.Column<long>(type: "bigint", nullable: false),
                    Empreinte = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    AjouteePar = table.Column<Guid>(type: "uuid", nullable: false),
                    AjouteeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PiecesJointes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PiecesJointes_Achats_AchatId",
                        column: x => x.AchatId,
                        principalTable: "Achats",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LignesAchat",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AchatId = table.Column<Guid>(type: "uuid", nullable: false),
                    Ordre = table.Column<int>(type: "integer", nullable: false),
                    ProduitId = table.Column<Guid>(type: "uuid", nullable: true),
                    Libelle = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Quantite = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    PrixUnitaireHt = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    TauxTva = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    Remise = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    TotalHt = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    TotalTva = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    TotalTtc = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LignesAchat", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LignesAchat_Achats_AchatId",
                        column: x => x.AchatId,
                        principalTable: "Achats",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LignesAchat_Produits_ProduitId",
                        column: x => x.ProduitId,
                        principalTable: "Produits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MouvementsStock",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProduitId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Quantite = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    CoutUnitaire = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    QuantiteApres = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    AchatId = table.Column<Guid>(type: "uuid", nullable: true),
                    LigneAchatId = table.Column<Guid>(type: "uuid", nullable: true),
                    Motif = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    FaitPar = table.Column<Guid>(type: "uuid", nullable: false),
                    Le = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MouvementsStock", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MouvementsStock_Produits_ProduitId",
                        column: x => x.ProduitId,
                        principalTable: "Produits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "CategoriesProduit",
                columns: new[] { "Id", "Active", "ColonneCaisse", "Nom", "Ordre" },
                values: new object[,]
                {
                    { 1, true, "Mecanique", "Huiles et lubrifiants", 1 },
                    { 2, true, "Mecanique", "Filtres", 2 },
                    { 3, true, "Mecanique", "Pièces mécaniques", 3 },
                    { 4, true, "Lavage", "Produits de lavage et detailing", 4 },
                    { 5, true, "Commun", "Outillage et équipement", 5 },
                    { 6, true, "Commun", "Consommables d'atelier", 6 },
                    { 7, true, "Commun", "Autres dépenses", 7 }
                });

            migrationBuilder.InsertData(
                table: "DroitsProfils",
                columns: new[] { "Module", "Role" },
                values: new object[,]
                {
                    { "achats", "employe" },
                    { "stock", "employe" },
                    { "achats", "gerant" },
                    { "achats-tous", "gerant" },
                    { "produits-fournisseurs", "gerant" },
                    { "stock", "gerant" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Depenses_AchatId",
                table: "Depenses",
                column: "AchatId");

            migrationBuilder.CreateIndex(
                name: "IX_Achats_CategorieId",
                table: "Achats",
                column: "CategorieId");

            migrationBuilder.CreateIndex(
                name: "IX_Achats_CreePar",
                table: "Achats",
                column: "CreePar");

            migrationBuilder.CreateIndex(
                name: "IX_Achats_Date",
                table: "Achats",
                column: "Date");

            migrationBuilder.CreateIndex(
                name: "IX_Achats_FournisseurId_NumeroFacture",
                table: "Achats",
                columns: new[] { "FournisseurId", "NumeroFacture" },
                unique: true,
                filter: "\"NumeroFacture\" IS NOT NULL AND \"Statut\" <> 'Annule'");

            migrationBuilder.CreateIndex(
                name: "IX_Fournisseurs_Nom",
                table: "Fournisseurs",
                column: "Nom");

            migrationBuilder.CreateIndex(
                name: "IX_LignesAchat_AchatId",
                table: "LignesAchat",
                column: "AchatId");

            migrationBuilder.CreateIndex(
                name: "IX_LignesAchat_ProduitId",
                table: "LignesAchat",
                column: "ProduitId");

            migrationBuilder.CreateIndex(
                name: "IX_MouvementsStock_AchatId",
                table: "MouvementsStock",
                column: "AchatId");

            migrationBuilder.CreateIndex(
                name: "IX_MouvementsStock_ProduitId_Le",
                table: "MouvementsStock",
                columns: new[] { "ProduitId", "Le" });

            migrationBuilder.CreateIndex(
                name: "IX_PiecesJointes_AchatId",
                table: "PiecesJointes",
                column: "AchatId");

            migrationBuilder.CreateIndex(
                name: "IX_PiecesJointes_Empreinte",
                table: "PiecesJointes",
                column: "Empreinte",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Produits_CategorieId",
                table: "Produits",
                column: "CategorieId");

            migrationBuilder.CreateIndex(
                name: "IX_Produits_FournisseurId",
                table: "Produits",
                column: "FournisseurId");

            migrationBuilder.CreateIndex(
                name: "IX_Produits_Nom",
                table: "Produits",
                column: "Nom");

            migrationBuilder.CreateIndex(
                name: "IX_Produits_Reference",
                table: "Produits",
                column: "Reference");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LignesAchat");

            migrationBuilder.DropTable(
                name: "MouvementsStock");

            migrationBuilder.DropTable(
                name: "PiecesJointes");

            migrationBuilder.DropTable(
                name: "Produits");

            migrationBuilder.DropTable(
                name: "Achats");

            migrationBuilder.DropTable(
                name: "CategoriesProduit");

            migrationBuilder.DropTable(
                name: "Fournisseurs");

            migrationBuilder.DropIndex(
                name: "IX_Depenses_AchatId",
                table: "Depenses");

            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "achats", "employe" });

            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "stock", "employe" });

            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "achats", "gerant" });

            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "achats-tous", "gerant" });

            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "produits-fournisseurs", "gerant" });

            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "stock", "gerant" });

            migrationBuilder.DropColumn(
                name: "AchatId",
                table: "Depenses");
        }
    }
}
