using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class OrdreMessages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RecuLe",
                table: "Messages",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DernierEntrantTraiteLe",
                table: "Conversations",
                type: "timestamp with time zone",
                nullable: true);

            // Messages existants : heure d'enregistrement = heure Meta ; tout ce qui existe est considéré comme traité.
            migrationBuilder.Sql("UPDATE \"Messages\" SET \"RecuLe\" = \"Le\";");
            migrationBuilder.Sql("UPDATE \"Conversations\" c SET \"DernierEntrantTraiteLe\" = (SELECT max(m.\"RecuLe\") FROM \"Messages\" m WHERE m.\"ConversationId\" = c.\"Id\" AND m.\"Sens\" = 'Entrant');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RecuLe",
                table: "Messages");

            migrationBuilder.DropColumn(
                name: "DernierEntrantTraiteLe",
                table: "Conversations");
        }
    }
}
