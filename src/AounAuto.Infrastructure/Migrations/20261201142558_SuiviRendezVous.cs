using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SuiviRendezVous : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "DerniereAlerteLe",
                table: "RendezVous",
                newName: "ProchaineAlerteLe");

            migrationBuilder.AddColumn<string>(
                name: "NotificationClient",
                table: "RendezVous",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "NotificationLe",
                table: "RendezVous",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "NotificationClient",
                table: "RendezVous");

            migrationBuilder.DropColumn(
                name: "NotificationLe",
                table: "RendezVous");

            migrationBuilder.RenameColumn(
                name: "ProchaineAlerteLe",
                table: "RendezVous",
                newName: "DerniereAlerteLe");
        }
    }
}
