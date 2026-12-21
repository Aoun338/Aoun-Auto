using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AccueilQrWallet : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence<int>(
                name: "NumerosMembre");

            migrationBuilder.AddColumn<int>(
                name: "NumeroMembre",
                table: "Clients",
                type: "integer",
                nullable: false,
                defaultValueSql: "nextval('\"NumerosMembre\"')");

            migrationBuilder.CreateTable(
                name: "AbonnementsPush",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Endpoint = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    P256dh = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Auth = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    IdentifiantAppareil = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    CreeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DernierEnvoiLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AbonnementsPush", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AbonnementsPush_Clients_ClientId",
                        column: x => x.ClientId,
                        principalTable: "Clients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppareilsClients",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Identifiant = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Plateforme = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Navigateur = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Modele = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Installee = table.Column<bool>(type: "boolean", nullable: false),
                    UserAgent = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    PremiereVisiteLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DerniereVisiteLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Visites = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppareilsClients", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppareilsClients_Clients_ClientId",
                        column: x => x.ClientId,
                        principalTable: "Clients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CartesWallet",
                columns: table => new
                {
                    ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Fournisseur = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ObjetId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CreeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    MiseAJourLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CartesWallet", x => new { x.ClientId, x.Fournisseur });
                    table.ForeignKey(
                        name: "FK_CartesWallet_Clients_ClientId",
                        column: x => x.ClientId,
                        principalTable: "Clients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ClesServeur",
                columns: table => new
                {
                    Nom = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Valeur = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClesServeur", x => x.Nom);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Clients_NumeroMembre",
                table: "Clients",
                column: "NumeroMembre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AbonnementsPush_ClientId",
                table: "AbonnementsPush",
                column: "ClientId");

            migrationBuilder.CreateIndex(
                name: "IX_AbonnementsPush_Endpoint",
                table: "AbonnementsPush",
                column: "Endpoint",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppareilsClients_ClientId_Identifiant",
                table: "AppareilsClients",
                columns: new[] { "ClientId", "Identifiant" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AbonnementsPush");

            migrationBuilder.DropTable(
                name: "AppareilsClients");

            migrationBuilder.DropTable(
                name: "CartesWallet");

            migrationBuilder.DropTable(
                name: "ClesServeur");

            migrationBuilder.DropIndex(
                name: "IX_Clients_NumeroMembre",
                table: "Clients");

            migrationBuilder.DropColumn(
                name: "NumeroMembre",
                table: "Clients");

            migrationBuilder.DropSequence(
                name: "NumerosMembre");
        }
    }
}
