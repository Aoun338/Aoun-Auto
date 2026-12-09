using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Atelier : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Vehicules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Immatriculation = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Modele = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Vehicules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Vehicules_Clients_ClientId",
                        column: x => x.ClientId,
                        principalTable: "Clients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Passages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                    VehiculeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Travaux = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Etape = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    MontantTtc = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                    RecueLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PreteLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    PayeeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Passages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Passages_Clients_ClientId",
                        column: x => x.ClientId,
                        principalTable: "Clients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Passages_Vehicules_VehiculeId",
                        column: x => x.VehiculeId,
                        principalTable: "Vehicules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Passages_ClientId_Etape",
                table: "Passages",
                columns: new[] { "ClientId", "Etape" });

            migrationBuilder.CreateIndex(
                name: "IX_Passages_VehiculeId",
                table: "Passages",
                column: "VehiculeId");

            migrationBuilder.CreateIndex(
                name: "IX_Vehicules_ClientId_Immatriculation",
                table: "Vehicules",
                columns: new[] { "ClientId", "Immatriculation" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Passages");

            migrationBuilder.DropTable(
                name: "Vehicules");
        }
    }
}
