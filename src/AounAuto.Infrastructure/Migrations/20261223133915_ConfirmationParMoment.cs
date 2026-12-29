using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ConfirmationParMoment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ValiderParBloc",
                table: "Reglages",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "DefautsReleves",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PassageId = table.Column<Guid>(type: "uuid", nullable: false),
                    Poste = table.Column<int>(type: "integer", nullable: false),
                    Libelle = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Le = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DefautsReleves", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DefautsReleves_Passages_PassageId",
                        column: x => x.PassageId,
                        principalTable: "Passages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                table: "Reglages",
                keyColumn: "Id",
                keyValue: 1,
                column: "ValiderParBloc",
                value: true);

            // Un seul moment « Extérieur », de la première roue au dernier essuyage : on s'arrête une fois, pas cinq.
            // Les voitures en cours suivent, pour que leur fiche ait le même découpage.
            foreach (var table in new[] { "EtapesTravail", "LignesTravail" })
                migrationBuilder.Sql($"""
                    UPDATE "{table}" SET "Section" = 'Extérieur'
                    WHERE "Section" IN ('Roues', 'Prélavage', 'Lavage', 'Séchage')
                        OR "Section" = 'Finitions' AND "Libelle" = 'Vitres, rétroviseurs et phares extérieurs sans trace';
                    """);

            migrationBuilder.CreateIndex(
                name: "IX_DefautsReleves_PassageId",
                table: "DefautsReleves",
                column: "PassageId");

            migrationBuilder.CreateIndex(
                name: "IX_DefautsReleves_Poste_Le",
                table: "DefautsReleves",
                columns: new[] { "Poste", "Le" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DefautsReleves");

            migrationBuilder.DropColumn(
                name: "ValiderParBloc",
                table: "Reglages");

        }
    }
}
