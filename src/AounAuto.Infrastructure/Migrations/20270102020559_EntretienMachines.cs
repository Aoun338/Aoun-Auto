using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class EntretienMachines : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "MachineId",
                table: "Achats",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Machines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Nom = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Emplacement = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    Marque = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    NumeroSerie = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    MiseEnServiceLe = table.Column<DateOnly>(type: "date", nullable: true),
                    GarantieJusquau = table.Column<DateOnly>(type: "date", nullable: true),
                    PrixAchat = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                    Technicien1 = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    Telephone1 = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    Technicien2 = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    Telephone2 = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    PhotoId = table.Column<Guid>(type: "uuid", nullable: true),
                    NoticeId = table.Column<Guid>(type: "uuid", nullable: true),
                    Active = table.Column<bool>(type: "boolean", nullable: false),
                    CreeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Machines", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FichiersMachines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MachineId = table.Column<Guid>(type: "uuid", nullable: false),
                    Fichier = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    TypeContenu = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    AjouteLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FichiersMachines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FichiersMachines_Machines_MachineId",
                        column: x => x.MachineId,
                        principalTable: "Machines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PannesMachines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MachineId = table.Column<Guid>(type: "uuid", nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Arretee = table.Column<bool>(type: "boolean", nullable: false),
                    PhotoId = table.Column<Guid>(type: "uuid", nullable: true),
                    SignaleePar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SignaleeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Reparation = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    RepareePar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    RepareeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PannesMachines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PannesMachines_Machines_MachineId",
                        column: x => x.MachineId,
                        principalTable: "Machines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TachesEntretien",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MachineId = table.Column<Guid>(type: "uuid", nullable: false),
                    Libelle = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Consigne = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    FaitPar = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Nombre = table.Column<int>(type: "integer", nullable: false),
                    Unite = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Moment = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Mesure = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    UniteMesure = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: true),
                    MesureMin = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                    MesureMax = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                    ApresVoitures = table.Column<int>(type: "integer", nullable: true),
                    Prochaine = table.Column<DateOnly>(type: "date", nullable: false),
                    Active = table.Column<bool>(type: "boolean", nullable: false),
                    CreeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RetardAnnonce = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TachesEntretien", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TachesEntretien_Machines_MachineId",
                        column: x => x.MachineId,
                        principalTable: "Machines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExecutionsEntretien",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TacheId = table.Column<Guid>(type: "uuid", nullable: false),
                    MachineId = table.Column<Guid>(type: "uuid", nullable: false),
                    Jour = table.Column<DateOnly>(type: "date", nullable: false),
                    Le = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ParId = table.Column<Guid>(type: "uuid", nullable: false),
                    Par = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Mesure = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                    HorsLimite = table.Column<bool>(type: "boolean", nullable: false),
                    Note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    PhotoId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProchaineAvant = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExecutionsEntretien", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExecutionsEntretien_TachesEntretien_TacheId",
                        column: x => x.TacheId,
                        principalTable: "TachesEntretien",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "DroitsProfils",
                columns: new[] { "Module", "Role" },
                values: new object[,]
                {
                    { "machines", "employe" },
                    { "machines", "gerant" },
                    { "machines", "lavagiste" },
                    { "machines", "mecanicien" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Achats_MachineId",
                table: "Achats",
                column: "MachineId");

            migrationBuilder.CreateIndex(
                name: "IX_ExecutionsEntretien_MachineId_Le",
                table: "ExecutionsEntretien",
                columns: new[] { "MachineId", "Le" });

            migrationBuilder.CreateIndex(
                name: "IX_ExecutionsEntretien_TacheId_Jour",
                table: "ExecutionsEntretien",
                columns: new[] { "TacheId", "Jour" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FichiersMachines_MachineId",
                table: "FichiersMachines",
                column: "MachineId");

            migrationBuilder.CreateIndex(
                name: "IX_PannesMachines_Ouverte",
                table: "PannesMachines",
                column: "MachineId",
                unique: true,
                filter: "\"RepareeLe\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TachesEntretien_MachineId",
                table: "TachesEntretien",
                column: "MachineId");

            migrationBuilder.AddForeignKey(
                name: "FK_Achats_Machines_MachineId",
                table: "Achats",
                column: "MachineId",
                principalTable: "Machines",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Achats_Machines_MachineId",
                table: "Achats");

            migrationBuilder.DropTable(
                name: "ExecutionsEntretien");

            migrationBuilder.DropTable(
                name: "FichiersMachines");

            migrationBuilder.DropTable(
                name: "PannesMachines");

            migrationBuilder.DropTable(
                name: "TachesEntretien");

            migrationBuilder.DropTable(
                name: "Machines");

            migrationBuilder.DropIndex(
                name: "IX_Achats_MachineId",
                table: "Achats");

            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "machines", "employe" });

            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "machines", "gerant" });

            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "machines", "lavagiste" });

            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "machines", "mecanicien" });

            migrationBuilder.DropColumn(
                name: "MachineId",
                table: "Achats");
        }
    }
}
