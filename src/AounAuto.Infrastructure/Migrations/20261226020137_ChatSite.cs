using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ChatSite : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DiscussionsSite",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    JetonHache = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Statut = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    RaisonATraiter = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    AttendReponse = table.Column<bool>(type: "boolean", nullable: false),
                    Nom = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Telephone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Voiture = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    TelephoneVerifie = table.Column<bool>(type: "boolean", nullable: false),
                    CreeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DernierMessageLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscussionsSite", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MessagesSite",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DiscussionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Numero = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    Auteur = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Texte = table.Column<string>(type: "text", nullable: false),
                    Action = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    PhotoFichier = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    PhotoType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    Le = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MessagesSite", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MessagesSite_DiscussionsSite_DiscussionId",
                        column: x => x.DiscussionId,
                        principalTable: "DiscussionsSite",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "FeatureFlags",
                columns: new[] { "Cle", "Active" },
                values: new object[] { "assistant-site", true });

            migrationBuilder.CreateIndex(
                name: "IX_DiscussionsSite_AttendReponse_DernierMessageLe",
                table: "DiscussionsSite",
                columns: new[] { "AttendReponse", "DernierMessageLe" });

            migrationBuilder.CreateIndex(
                name: "IX_DiscussionsSite_JetonHache",
                table: "DiscussionsSite",
                column: "JetonHache",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MessagesSite_DiscussionId_Numero",
                table: "MessagesSite",
                columns: new[] { "DiscussionId", "Numero" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MessagesSite");

            migrationBuilder.DropTable(
                name: "DiscussionsSite");

            migrationBuilder.DeleteData(
                table: "FeatureFlags",
                keyColumn: "Cle",
                keyValue: "assistant-site");
        }
    }
}
