using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AvisClients : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "RefuseDemandesAvis",
                table: "Clients",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "DemandesAvis",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PassageId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Jeton = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    DemandeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Resultat = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Note = table.Column<int>(type: "integer", nullable: true),
                    Commentaire = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    RepondueLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    AlerteLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    TraiteeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    TraiteePar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Suivi = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DemandesAvis", x => x.Id);
                    table.CheckConstraint("CK_DemandesAvis_Note", "\"Note\" IS NULL OR (\"Note\" >= 1 AND \"Note\" <= 5)");
                    table.ForeignKey(
                        name: "FK_DemandesAvis_Clients_ClientId",
                        column: x => x.ClientId,
                        principalTable: "Clients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DemandesAvis_Passages_PassageId",
                        column: x => x.PassageId,
                        principalTable: "Passages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ReglagesAvis",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    Actif = table.Column<bool>(type: "boolean", nullable: false),
                    LienGoogle = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    JoursEntreDemandes = table.Column<int>(type: "integer", nullable: false),
                    NoteAlerte = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReglagesAvis", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "DroitsProfils",
                columns: new[] { "Module", "Role" },
                values: new object[] { "avis", "gerant" });

            migrationBuilder.InsertData(
                table: "ReglagesAvis",
                columns: new[] { "Id", "Actif", "JoursEntreDemandes", "LienGoogle", "NoteAlerte" },
                values: new object[] { 1, false, 30, null, 3 });

            migrationBuilder.CreateIndex(
                name: "IX_DemandesAvis_ClientId_DemandeLe",
                table: "DemandesAvis",
                columns: new[] { "ClientId", "DemandeLe" });

            migrationBuilder.CreateIndex(
                name: "IX_DemandesAvis_Jeton",
                table: "DemandesAvis",
                column: "Jeton",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DemandesAvis_PassageId",
                table: "DemandesAvis",
                column: "PassageId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DemandesAvis");

            migrationBuilder.DropTable(
                name: "ReglagesAvis");

            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "avis", "gerant" });

            migrationBuilder.DropColumn(
                name: "RefuseDemandesAvis",
                table: "Clients");
        }
    }
}
