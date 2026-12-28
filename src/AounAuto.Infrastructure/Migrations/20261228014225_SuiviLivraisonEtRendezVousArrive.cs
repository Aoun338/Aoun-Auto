using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SuiviLivraisonEtRendezVousArrive : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RendezVousId",
                table: "Passages",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "StockNonSorti",
                table: "Passages",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "EchecLivraison",
                table: "Messages",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Passages_RendezVousId",
                table: "Passages",
                column: "RendezVousId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Passages_RendezVous_RendezVousId",
                table: "Passages",
                column: "RendezVousId",
                principalTable: "RendezVous",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Passages_RendezVous_RendezVousId",
                table: "Passages");

            migrationBuilder.DropIndex(
                name: "IX_Passages_RendezVousId",
                table: "Passages");

            migrationBuilder.DropColumn(
                name: "RendezVousId",
                table: "Passages");

            migrationBuilder.DropColumn(
                name: "StockNonSorti",
                table: "Passages");

            migrationBuilder.DropColumn(
                name: "EchecLivraison",
                table: "Messages");
        }
    }
}
