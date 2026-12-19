using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReservationComplements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AnneeVehicule",
                table: "RendezVous",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Commentaire",
                table: "RendezVous",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Immatriculation",
                table: "RendezVous",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TelephoneContact",
                table: "RendezVous",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AnneeVehicule",
                table: "RendezVous");

            migrationBuilder.DropColumn(
                name: "Commentaire",
                table: "RendezVous");

            migrationBuilder.DropColumn(
                name: "Immatriculation",
                table: "RendezVous");

            migrationBuilder.DropColumn(
                name: "TelephoneContact",
                table: "RendezVous");
        }
    }
}
