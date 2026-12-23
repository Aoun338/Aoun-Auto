using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class DevisReparations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence<int>(
                name: "NumerosDevis");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "TarifsDevisConfirmesLe",
                table: "Reglages",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Devis",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Numero = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "nextval('\"NumerosDevis\"')"),
                    PassageId = table.Column<Guid>(type: "uuid", nullable: false),
                    Diagnostic = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Total = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    Statut = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreePar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CreeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SoumisLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ValidePar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ValideLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ARevoir = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Jeton = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    ValableJusquau = table.Column<DateOnly>(type: "date", nullable: true),
                    EnvoiWhatsApp = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ReponduLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ReponseNoteePar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Motif = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Devis", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Devis_Passages_PassageId",
                        column: x => x.PassageId,
                        principalTable: "Passages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LignesDevis",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DevisId = table.Column<Guid>(type: "uuid", nullable: false),
                    Ordre = table.Column<int>(type: "integer", nullable: false),
                    Type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ProduitId = table.Column<Guid>(type: "uuid", nullable: true),
                    Libelle = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Quantite = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    PrixUnitaire = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LignesDevis", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LignesDevis_Devis_DevisId",
                        column: x => x.DevisId,
                        principalTable: "Devis",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LignesDevis_Produits_ProduitId",
                        column: x => x.ProduitId,
                        principalTable: "Produits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.InsertData(
                table: "DroitsProfils",
                columns: new[] { "Module", "Role" },
                values: new object[,]
                {
                    { "devis", "employe" },
                    { "devis", "gerant" },
                    { "devis-demander", "gerant" },
                    { "devis-demander", "mecanicien" }
                });

            migrationBuilder.UpdateData(
                table: "Reglages",
                keyColumn: "Id",
                keyValue: 1,
                column: "TarifsDevisConfirmesLe",
                value: null);

            migrationBuilder.CreateIndex(
                name: "IX_Devis_Jeton",
                table: "Devis",
                column: "Jeton",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Devis_Numero",
                table: "Devis",
                column: "Numero",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Devis_PassageId",
                table: "Devis",
                column: "PassageId");

            migrationBuilder.CreateIndex(
                name: "IX_Devis_Statut",
                table: "Devis",
                column: "Statut");

            migrationBuilder.CreateIndex(
                name: "IX_LignesDevis_DevisId",
                table: "LignesDevis",
                column: "DevisId");

            migrationBuilder.CreateIndex(
                name: "IX_LignesDevis_ProduitId",
                table: "LignesDevis",
                column: "ProduitId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LignesDevis");

            migrationBuilder.DropTable(
                name: "Devis");

            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "devis", "employe" });

            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "devis", "gerant" });

            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "devis-demander", "gerant" });

            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "devis-demander", "mecanicien" });

            migrationBuilder.DropColumn(
                name: "TarifsDevisConfirmesLe",
                table: "Reglages");

            migrationBuilder.DropSequence(
                name: "NumerosDevis");
        }
    }
}
