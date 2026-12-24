using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class EcheancesPapiersVehicule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "AssuranceLe",
                table: "Vehicules",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ControleTechniqueLe",
                table: "Vehicules",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "PapiersAutomatiques",
                table: "Reglages",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "PapiersJoursAvant",
                table: "Reglages",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "RefuseRappels",
                table: "Clients",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "RappelsPapiers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    VehiculeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Echeance = table.Column<DateOnly>(type: "date", nullable: false),
                    Etat = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Le = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Par = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Resultat = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RappelsPapiers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RappelsPapiers_Vehicules_VehiculeId",
                        column: x => x.VehiculeId,
                        principalTable: "Vehicules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                table: "Reglages",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "PapiersAutomatiques", "PapiersJoursAvant" },
                values: new object[] { true, 15 });

            migrationBuilder.CreateIndex(
                name: "IX_RappelsPapiers_Le",
                table: "RappelsPapiers",
                column: "Le");

            migrationBuilder.CreateIndex(
                name: "IX_RappelsPapiers_VehiculeId_Type_Echeance",
                table: "RappelsPapiers",
                columns: new[] { "VehiculeId", "Type", "Echeance" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RappelsPapiers");

            migrationBuilder.DropColumn(
                name: "AssuranceLe",
                table: "Vehicules");

            migrationBuilder.DropColumn(
                name: "ControleTechniqueLe",
                table: "Vehicules");

            migrationBuilder.DropColumn(
                name: "PapiersAutomatiques",
                table: "Reglages");

            migrationBuilder.DropColumn(
                name: "PapiersJoursAvant",
                table: "Reglages");

            migrationBuilder.DropColumn(
                name: "RefuseRappels",
                table: "Clients");
        }
    }
}
