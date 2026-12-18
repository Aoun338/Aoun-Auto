using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace AounAuto.Diagnostic.Donnees.Migrations
{
    /// <inheritdoc />
    public partial class DiagnosticInitial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "diagnostic");

            migrationBuilder.CreateTable(
                name: "AppelsIA",
                schema: "diagnostic",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GarageId = table.Column<Guid>(type: "uuid", nullable: false),
                    DossierId = table.Column<Guid>(type: "uuid", nullable: true),
                    Usage = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Fournisseur = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Modele = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    JetonsEntree = table.Column<int>(type: "integer", nullable: false),
                    JetonsSortie = table.Column<int>(type: "integer", nullable: false),
                    CoutUsd = table.Column<decimal>(type: "numeric(12,6)", precision: 12, scale: 6, nullable: false),
                    DureeMs = table.Column<int>(type: "integer", nullable: false),
                    Reussi = table.Column<bool>(type: "boolean", nullable: false),
                    Erreur = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppelsIA", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Connaissances",
                schema: "diagnostic",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GarageId = table.Column<Guid>(type: "uuid", nullable: true),
                    Type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CodeDefaut = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    Titre = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Contenu = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    Marque = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Modele = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Motorisation = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Source = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    NiveauSource = table.Column<int>(type: "integer", nullable: false),
                    Invalidee = table.Column<bool>(type: "boolean", nullable: false),
                    Recherche = table.Column<NpgsqlTsVector>(type: "tsvector", nullable: false)
                        .Annotation("Npgsql:TsVectorConfig", "french")
                        .Annotation("Npgsql:TsVectorProperties", new[] { "Titre", "Contenu", "CodeDefaut", "Marque", "Modele" }),
                    InvalideePar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    DossierId = table.Column<Guid>(type: "uuid", nullable: true),
                    AjouteePar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CreeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Connaissances", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FichesVehicules",
                schema: "diagnostic",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GarageId = table.Column<Guid>(type: "uuid", nullable: false),
                    Immatriculation = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    VehiculeAtelierId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FichesVehicules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ChampsIdentite",
                schema: "diagnostic",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FicheVehiculeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Nom = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Valeur = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Confiance = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Confirme = table.Column<bool>(type: "boolean", nullable: false),
                    ConfirmePar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    RecueLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ConfirmeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChampsIdentite", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ChampsIdentite_FichesVehicules_FicheVehiculeId",
                        column: x => x.FicheVehiculeId,
                        principalSchema: "diagnostic",
                        principalTable: "FichesVehicules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Dossiers",
                schema: "diagnostic",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GarageId = table.Column<Guid>(type: "uuid", nullable: false),
                    FicheVehiculeId = table.Column<Guid>(type: "uuid", nullable: false),
                    PassageAtelierId = table.Column<Guid>(type: "uuid", nullable: true),
                    Etat = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Plainte = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    Kilometrage = table.Column<int>(type: "integer", nullable: true),
                    OuvertPar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    OuvertLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CauseConfirmee = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    TravauxRealises = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    PiecesRemplacees = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    EssaiRoutier = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    SymptomeDisparu = table.Column<bool>(type: "boolean", nullable: true),
                    CloturePar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ClotureLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Dossiers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Dossiers_FichesVehicules_FicheVehiculeId",
                        column: x => x.FicheVehiculeId,
                        principalSchema: "diagnostic",
                        principalTable: "FichesVehicules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Analyses",
                schema: "diagnostic",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DossierId = table.Column<Guid>(type: "uuid", nullable: false),
                    Numero = table.Column<int>(type: "integer", nullable: false),
                    Fournisseur = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Modele = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Comparaison = table.Column<bool>(type: "boolean", nullable: false),
                    ResultatJson = table.Column<string>(type: "jsonb", nullable: false),
                    ReponseBrute = table.Column<string>(type: "text", nullable: false),
                    Note = table.Column<int>(type: "integer", nullable: true),
                    CreeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Analyses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Analyses_Dossiers_DossierId",
                        column: x => x.DossierId,
                        principalSchema: "diagnostic",
                        principalTable: "Dossiers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Observations",
                schema: "diagnostic",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DossierId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Texte = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Valeur = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Unite = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Moment = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Auteur = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CreeLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Observations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Observations_Dossiers_DossierId",
                        column: x => x.DossierId,
                        principalSchema: "diagnostic",
                        principalTable: "Dossiers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "diagnostic",
                table: "Connaissances",
                columns: new[] { "Id", "AjouteePar", "CodeDefaut", "Contenu", "CreeLe", "DossierId", "GarageId", "Invalidee", "InvalideePar", "Marque", "Modele", "Motorisation", "NiveauSource", "Source", "Titre", "Type" },
                values: new object[,]
                {
                    { new Guid("d1a90000-0000-0000-0000-000000000001"), "Aoun Auto", "P0100", "Débitmètre d'air (MAF) : circuit. Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.", new DateTimeOffset(new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, null, null, null, 2, "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)", "P0100 : Débitmètre d'air (MAF) : circuit", "DefinitionCode" },
                    { new Guid("d1a90000-0000-0000-0000-000000000002"), "Aoun Auto", "P0101", "Débitmètre d'air (MAF) : plage ou performance. Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.", new DateTimeOffset(new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, null, null, null, 2, "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)", "P0101 : Débitmètre d'air (MAF) : plage ou performance", "DefinitionCode" },
                    { new Guid("d1a90000-0000-0000-0000-000000000003"), "Aoun Auto", "P0106", "Capteur de pression du collecteur (MAP) : plage ou performance. Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.", new DateTimeOffset(new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, null, null, null, 2, "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)", "P0106 : Capteur de pression du collecteur (MAP) : plage ou performance", "DefinitionCode" },
                    { new Guid("d1a90000-0000-0000-0000-000000000004"), "Aoun Auto", "P0113", "Capteur de température d'air d'admission : signal haut. Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.", new DateTimeOffset(new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, null, null, null, 2, "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)", "P0113 : Capteur de température d'air d'admission : signal haut", "DefinitionCode" },
                    { new Guid("d1a90000-0000-0000-0000-000000000005"), "Aoun Auto", "P0117", "Capteur de température du liquide de refroidissement : signal bas. Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.", new DateTimeOffset(new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, null, null, null, 2, "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)", "P0117 : Capteur de température du liquide de refroidissement : signal bas", "DefinitionCode" },
                    { new Guid("d1a90000-0000-0000-0000-000000000006"), "Aoun Auto", "P0118", "Capteur de température du liquide de refroidissement : signal haut. Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.", new DateTimeOffset(new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, null, null, null, 2, "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)", "P0118 : Capteur de température du liquide de refroidissement : signal haut", "DefinitionCode" },
                    { new Guid("d1a90000-0000-0000-0000-000000000007"), "Aoun Auto", "P0128", "Thermostat : température du liquide sous la température de régulation. Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.", new DateTimeOffset(new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, null, null, null, 2, "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)", "P0128 : Thermostat : température du liquide sous la température de régulation", "DefinitionCode" },
                    { new Guid("d1a90000-0000-0000-0000-000000000008"), "Aoun Auto", "P0171", "Mélange trop pauvre (banc 1). Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.", new DateTimeOffset(new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, null, null, null, 2, "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)", "P0171 : Mélange trop pauvre (banc 1)", "DefinitionCode" },
                    { new Guid("d1a90000-0000-0000-0000-000000000009"), "Aoun Auto", "P0172", "Mélange trop riche (banc 1). Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.", new DateTimeOffset(new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, null, null, null, 2, "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)", "P0172 : Mélange trop riche (banc 1)", "DefinitionCode" },
                    { new Guid("d1a90000-0000-0000-0000-000000000010"), "Aoun Auto", "P0300", "Ratés de combustion aléatoires ou multiples détectés. Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.", new DateTimeOffset(new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, null, null, null, 2, "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)", "P0300 : Ratés de combustion aléatoires ou multiples détectés", "DefinitionCode" },
                    { new Guid("d1a90000-0000-0000-0000-000000000011"), "Aoun Auto", "P0301", "Ratés de combustion détectés, cylindre 1. Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.", new DateTimeOffset(new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, null, null, null, 2, "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)", "P0301 : Ratés de combustion détectés, cylindre 1", "DefinitionCode" },
                    { new Guid("d1a90000-0000-0000-0000-000000000012"), "Aoun Auto", "P0302", "Ratés de combustion détectés, cylindre 2. Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.", new DateTimeOffset(new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, null, null, null, 2, "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)", "P0302 : Ratés de combustion détectés, cylindre 2", "DefinitionCode" },
                    { new Guid("d1a90000-0000-0000-0000-000000000013"), "Aoun Auto", "P0303", "Ratés de combustion détectés, cylindre 3. Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.", new DateTimeOffset(new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, null, null, null, 2, "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)", "P0303 : Ratés de combustion détectés, cylindre 3", "DefinitionCode" },
                    { new Guid("d1a90000-0000-0000-0000-000000000014"), "Aoun Auto", "P0304", "Ratés de combustion détectés, cylindre 4. Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.", new DateTimeOffset(new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, null, null, null, 2, "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)", "P0304 : Ratés de combustion détectés, cylindre 4", "DefinitionCode" },
                    { new Guid("d1a90000-0000-0000-0000-000000000015"), "Aoun Auto", "P0335", "Capteur de position du vilebrequin A : circuit. Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.", new DateTimeOffset(new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, null, null, null, 2, "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)", "P0335 : Capteur de position du vilebrequin A : circuit", "DefinitionCode" },
                    { new Guid("d1a90000-0000-0000-0000-000000000016"), "Aoun Auto", "P0340", "Capteur de position de l'arbre à cames A : circuit (banc 1 ou capteur unique). Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.", new DateTimeOffset(new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, null, null, null, 2, "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)", "P0340 : Capteur de position de l'arbre à cames A : circuit (banc 1 ou capteur unique)", "DefinitionCode" },
                    { new Guid("d1a90000-0000-0000-0000-000000000017"), "Aoun Auto", "P0401", "Recirculation des gaz d'échappement (EGR) : débit insuffisant détecté. Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.", new DateTimeOffset(new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, null, null, null, 2, "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)", "P0401 : Recirculation des gaz d'échappement (EGR) : débit insuffisant détecté", "DefinitionCode" },
                    { new Guid("d1a90000-0000-0000-0000-000000000018"), "Aoun Auto", "P0420", "Efficacité du catalyseur sous le seuil (banc 1). Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.", new DateTimeOffset(new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, null, null, null, 2, "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)", "P0420 : Efficacité du catalyseur sous le seuil (banc 1)", "DefinitionCode" },
                    { new Guid("d1a90000-0000-0000-0000-000000000019"), "Aoun Auto", "P0500", "Capteur de vitesse du véhicule A. Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.", new DateTimeOffset(new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, null, null, null, 2, "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)", "P0500 : Capteur de vitesse du véhicule A", "DefinitionCode" },
                    { new Guid("d1a90000-0000-0000-0000-000000000020"), "Aoun Auto", "P0505", "Système de régulation du ralenti. Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.", new DateTimeOffset(new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, null, null, null, 2, "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)", "P0505 : Système de régulation du ralenti", "DefinitionCode" },
                    { new Guid("d1a90000-0000-0000-0000-000000000021"), "Aoun Auto", "P0562", "Tension du système basse. Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.", new DateTimeOffset(new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, null, null, null, 2, "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)", "P0562 : Tension du système basse", "DefinitionCode" },
                    { new Guid("d1a90000-0000-0000-0000-000000000022"), "Aoun Auto", "P0606", "Processeur du calculateur de commande. Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.", new DateTimeOffset(new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, null, null, null, 2, "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)", "P0606 : Processeur du calculateur de commande", "DefinitionCode" },
                    { new Guid("d1a90000-0000-0000-0000-000000000023"), "Aoun Auto", "P0700", "Système de commande de la boîte de vitesses : défaut signalé (lire le calculateur de boîte). Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.", new DateTimeOffset(new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, null, null, null, 2, "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)", "P0700 : Système de commande de la boîte de vitesses : défaut signalé (lire le calculateur de boîte)", "DefinitionCode" },
                    { new Guid("d1a90000-0000-0000-0000-000000000024"), "Aoun Auto", "P2002", "Filtre à particules : efficacité sous le seuil (banc 1). Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.", new DateTimeOffset(new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, null, null, null, 2, "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)", "P2002 : Filtre à particules : efficacité sous le seuil (banc 1)", "DefinitionCode" },
                    { new Guid("d1a90000-0000-0000-0000-000000000025"), "Aoun Auto", "U0100", "Perte de communication avec le calculateur moteur (ECM/PCM A). Le code dit ce que le calculateur a détecté, pas quelle pièce est défectueuse.", new DateTimeOffset(new DateTime(2026, 12, 18, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, null, null, null, 2, "SAE J2012 / ISO 15031-6 : définitions génériques des codes OBD-II (traduction de l'atelier)", "U0100 : Perte de communication avec le calculateur moteur (ECM/PCM A)", "DefinitionCode" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Analyses_DossierId",
                schema: "diagnostic",
                table: "Analyses",
                column: "DossierId");

            migrationBuilder.CreateIndex(
                name: "IX_AppelsIA_GarageId_CreeLe",
                schema: "diagnostic",
                table: "AppelsIA",
                columns: new[] { "GarageId", "CreeLe" });

            migrationBuilder.CreateIndex(
                name: "IX_ChampsIdentite_FicheVehiculeId",
                schema: "diagnostic",
                table: "ChampsIdentite",
                column: "FicheVehiculeId");

            migrationBuilder.CreateIndex(
                name: "IX_Connaissances_CodeDefaut",
                schema: "diagnostic",
                table: "Connaissances",
                column: "CodeDefaut");

            migrationBuilder.CreateIndex(
                name: "IX_Connaissances_Recherche",
                schema: "diagnostic",
                table: "Connaissances",
                column: "Recherche")
                .Annotation("Npgsql:IndexMethod", "GIN");

            migrationBuilder.CreateIndex(
                name: "IX_Dossiers_FicheVehiculeId",
                schema: "diagnostic",
                table: "Dossiers",
                column: "FicheVehiculeId");

            migrationBuilder.CreateIndex(
                name: "IX_Dossiers_GarageId_Etat",
                schema: "diagnostic",
                table: "Dossiers",
                columns: new[] { "GarageId", "Etat" });

            migrationBuilder.CreateIndex(
                name: "IX_FichesVehicules_GarageId_Immatriculation",
                schema: "diagnostic",
                table: "FichesVehicules",
                columns: new[] { "GarageId", "Immatriculation" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Observations_DossierId",
                schema: "diagnostic",
                table: "Observations",
                column: "DossierId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Analyses",
                schema: "diagnostic");

            migrationBuilder.DropTable(
                name: "AppelsIA",
                schema: "diagnostic");

            migrationBuilder.DropTable(
                name: "ChampsIdentite",
                schema: "diagnostic");

            migrationBuilder.DropTable(
                name: "Connaissances",
                schema: "diagnostic");

            migrationBuilder.DropTable(
                name: "Observations",
                schema: "diagnostic");

            migrationBuilder.DropTable(
                name: "Dossiers",
                schema: "diagnostic");

            migrationBuilder.DropTable(
                name: "FichesVehicules",
                schema: "diagnostic");
        }
    }
}
