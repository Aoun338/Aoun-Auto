using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RelancesEtPlanning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RelanceJoursAvant",
                table: "Reglages",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "RelancesAutomatiques",
                table: "Reglages",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "Affectations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RdvId = table.Column<Guid>(type: "uuid", nullable: true),
                    PassageId = table.Column<Guid>(type: "uuid", nullable: true),
                    EmployeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Manuelle = table.Column<bool>(type: "boolean", nullable: false),
                    Par = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Le = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Affectations", x => x.Id);
                    table.CheckConstraint("CK_Affectations_Travail", "(\"RdvId\" IS NULL) <> (\"PassageId\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_Affectations_Employes_EmployeId",
                        column: x => x.EmployeId,
                        principalTable: "Employes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Affectations_Passages_PassageId",
                        column: x => x.PassageId,
                        principalTable: "Passages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Affectations_RendezVous_RdvId",
                        column: x => x.RdvId,
                        principalTable: "RendezVous",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RelancesEntretien",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PassageId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                    VehiculeId = table.Column<Guid>(type: "uuid", nullable: false),
                    ServiceId = table.Column<int>(type: "integer", nullable: true),
                    Echeance = table.Column<DateOnly>(type: "date", nullable: true),
                    Etat = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Le = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Par = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Resultat = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CreneauPropose = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RelancesEntretien", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RelancesEntretien_Passages_PassageId",
                        column: x => x.PassageId,
                        principalTable: "Passages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RythmesEntretien",
                columns: table => new
                {
                    ServiceId = table.Column<int>(type: "integer", nullable: false),
                    Mois = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RythmesEntretien", x => x.ServiceId);
                    table.ForeignKey(
                        name: "FK_RythmesEntretien_Services_ServiceId",
                        column: x => x.ServiceId,
                        principalTable: "Services",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "DroitsProfils",
                columns: new[] { "Module", "Role" },
                values: new object[,]
                {
                    { "planning", "gerant" },
                    { "relances", "gerant" }
                });

            migrationBuilder.UpdateData(
                table: "Reglages",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "RelanceJoursAvant", "RelancesAutomatiques" },
                values: new object[] { 14, false });

            migrationBuilder.InsertData(
                table: "RythmesEntretien",
                columns: new[] { "ServiceId", "Mois" },
                values: new object[] { 9, 6 });

            migrationBuilder.CreateIndex(
                name: "IX_Affectations_EmployeId",
                table: "Affectations",
                column: "EmployeId");

            migrationBuilder.CreateIndex(
                name: "IX_Affectations_PassageId",
                table: "Affectations",
                column: "PassageId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Affectations_RdvId",
                table: "Affectations",
                column: "RdvId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RelancesEntretien_Le",
                table: "RelancesEntretien",
                column: "Le");

            migrationBuilder.CreateIndex(
                name: "IX_RelancesEntretien_PassageId",
                table: "RelancesEntretien",
                column: "PassageId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Affectations");

            migrationBuilder.DropTable(
                name: "RelancesEntretien");

            migrationBuilder.DropTable(
                name: "RythmesEntretien");

            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "planning", "gerant" });

            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "relances", "gerant" });

            migrationBuilder.DropColumn(
                name: "RelanceJoursAvant",
                table: "Reglages");

            migrationBuilder.DropColumn(
                name: "RelancesAutomatiques",
                table: "Reglages");
        }
    }
}
