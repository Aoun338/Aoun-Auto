using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Inspection : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Inspections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PassageId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kilometrage = table.Column<int>(type: "integer", nullable: true),
                    Carburant = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    ObjetsLaisses = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Remarque = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    FaiteLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    FaitePar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Inspections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Inspections_Passages_PassageId",
                        column: x => x.PassageId,
                        principalTable: "Passages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DegatsInspection",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Zone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    InspectionId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DegatsInspection", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DegatsInspection_Inspections_InspectionId",
                        column: x => x.InspectionId,
                        principalTable: "Inspections",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PhotosInspection",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    InspectionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Fichier = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    TypeContenu = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Octets = table.Column<long>(type: "bigint", nullable: false),
                    AjouteeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PhotosInspection", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PhotosInspection_Inspections_InspectionId",
                        column: x => x.InspectionId,
                        principalTable: "Inspections",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DegatsInspection_InspectionId",
                table: "DegatsInspection",
                column: "InspectionId");

            migrationBuilder.CreateIndex(
                name: "IX_Inspections_PassageId",
                table: "Inspections",
                column: "PassageId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PhotosInspection_InspectionId",
                table: "PhotosInspection",
                column: "InspectionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DegatsInspection");

            migrationBuilder.DropTable(
                name: "PhotosInspection");

            migrationBuilder.DropTable(
                name: "Inspections");
        }
    }
}
