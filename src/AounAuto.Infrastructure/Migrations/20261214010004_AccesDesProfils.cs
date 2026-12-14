using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AccesDesProfils : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DroitsProfils",
                columns: table => new
                {
                    Role = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Module = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DroitsProfils", x => new { x.Role, x.Module });
                });

            migrationBuilder.InsertData(
                table: "DroitsProfils",
                columns: new[] { "Module", "Role" },
                values: new object[,]
                {
                    { "postes", "apprenti" },
                    { "atelier", "employe" },
                    { "caisse", "employe" },
                    { "postes", "employe" },
                    { "acces-mecanique", "gerant" },
                    { "atelier", "gerant" },
                    { "caisse", "gerant" },
                    { "matin", "gerant" },
                    { "messages", "gerant" },
                    { "personnel", "gerant" },
                    { "postes", "gerant" },
                    { "qualite", "gerant" },
                    { "rendez-vous", "gerant" },
                    { "postes", "lavagiste" },
                    { "postes", "mecanicien" },
                    { "qualite", "qualite" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DroitsProfils");
        }
    }
}
