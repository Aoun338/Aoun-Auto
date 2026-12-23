using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace AounAuto.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AutonomieAtelier : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "EtapesObligatoires",
                table: "Reglages",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int[]>(
                name: "SaufServices",
                table: "PointsControle",
                type: "integer[]",
                nullable: false,
                defaultValue: new int[0]);

            migrationBuilder.AddColumn<bool>(
                name: "AutoControle",
                table: "ControlesQualite",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "AbsencesAdmin",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Du = table.Column<DateOnly>(type: "date", nullable: false),
                    Au = table.Column<DateOnly>(type: "date", nullable: false),
                    RemplacantId = table.Column<Guid>(type: "uuid", nullable: false),
                    AccepterRendezVous = table.Column<bool>(type: "boolean", nullable: false),
                    Annulee = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AbsencesAdmin", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AbsencesAdmin_AspNetUsers_RemplacantId",
                        column: x => x.RemplacantId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ComptesRendusMecanique",
                columns: table => new
                {
                    PassageId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kilometrage = table.Column<int>(type: "integer", nullable: false),
                    Constat = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    TravauxFaits = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Pieces = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    AFairePlusTard = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ProchainKilometrage = table.Column<int>(type: "integer", nullable: true),
                    ProchaineDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Par = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Le = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ComptesRendusMecanique", x => x.PassageId);
                    table.ForeignKey(
                        name: "FK_ComptesRendusMecanique_Passages_PassageId",
                        column: x => x.PassageId,
                        principalTable: "Passages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EtapesTravail",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:IdentitySequenceOptions", "'10000', '1', '', '', 'False', '1'")
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ServiceId = table.Column<int>(type: "integer", nullable: true),
                    Poste = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Section = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Libelle = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Consigne = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                    Securite = table.Column<bool>(type: "boolean", nullable: false),
                    Ordre = table.Column<int>(type: "integer", nullable: false),
                    Actif = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EtapesTravail", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EtapesTravail_Services_ServiceId",
                        column: x => x.ServiceId,
                        principalTable: "Services",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ExceptionsAtelier",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PassageId = table.Column<Guid>(type: "uuid", nullable: false),
                    Motif = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Par = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Le = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExceptionsAtelier", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExceptionsAtelier_Passages_PassageId",
                        column: x => x.PassageId,
                        principalTable: "Passages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LignesTravail",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PassageId = table.Column<Guid>(type: "uuid", nullable: false),
                    EtapeId = table.Column<int>(type: "integer", nullable: false),
                    Section = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Libelle = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Consigne = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                    Securite = table.Column<bool>(type: "boolean", nullable: false),
                    Ordre = table.Column<int>(type: "integer", nullable: false),
                    Statut = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ParId = table.Column<Guid>(type: "uuid", nullable: true),
                    Par = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Le = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LignesTravail", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LignesTravail_Passages_PassageId",
                        column: x => x.PassageId,
                        principalTable: "Passages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Signalements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PassageId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Texte = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Par = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Le = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Reponse = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ReponduPar = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ReponduLe = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Signalements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Signalements_Passages_PassageId",
                        column: x => x.PassageId,
                        principalTable: "Passages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TachesRoutine",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:IdentitySequenceOptions", "'1000', '1', '', '', 'False', '1'")
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Moment = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Libelle = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Ordre = table.Column<int>(type: "integer", nullable: false),
                    Actif = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TachesRoutine", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RoutinesFaites",
                columns: table => new
                {
                    TacheId = table.Column<int>(type: "integer", nullable: false),
                    Jour = table.Column<DateOnly>(type: "date", nullable: false),
                    Par = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Le = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoutinesFaites", x => new { x.Jour, x.TacheId });
                    table.ForeignKey(
                        name: "FK_RoutinesFaites_TachesRoutine_TacheId",
                        column: x => x.TacheId,
                        principalTable: "TachesRoutine",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "DroitsProfils",
                columns: new[] { "Module", "Role" },
                values: new object[,]
                {
                    { "routines", "employe" },
                    { "routines", "gerant" },
                    { "routines", "lavagiste" },
                    { "routines", "mecanicien" }
                });

            migrationBuilder.InsertData(
                table: "EtapesTravail",
                columns: new[] { "Id", "Actif", "Consigne", "Libelle", "Ordre", "Poste", "Section", "Securite", "ServiceId" },
                values: new object[,]
                {
                    { 101, true, "Un dégât n'est pas noté ? Arrêtez et signalez-le avant de commencer.", "Tour de la voiture fait, dégâts comparés à l'état des lieux", 10, "Lavage", "Préparation", true, 1 },
                    { 102, true, "Sur une tôle chaude, le produit sèche et laisse des traces.", "Voiture à l'ombre, carrosserie et jantes froides", 20, "Lavage", "Préparation", false, 1 },
                    { 103, true, null, "Vitres, portes et coffre bien fermés", 30, "Lavage", "Préparation", false, 1 },
                    { 104, true, "On commence par le plus sale. Ce matériel ne touche jamais la peinture.", "Jantes et pneus lavés avec leur brosse et leur seau", 40, "Lavage", "Roues", false, 1 },
                    { 105, true, null, "Passages de roue et bas de caisse rincés", 50, "Lavage", "Roues", false, 1 },
                    { 106, true, "Gardez la lance à distance de la peinture, des joints et des pneus.", "Voiture rincée au jet, du toit vers le bas", 60, "Lavage", "Prélavage", false, 1 },
                    { 107, true, "Suivez le temps écrit sur le bidon. La mousse ne doit pas sécher.", "Mousse posée, laissée agir puis rincée", 70, "Lavage", "Prélavage", false, 1 },
                    { 108, true, "Un seau de shampoing, un seau d'eau claire : rincez le gant avant chaque reprise. Un gant tombé par terre se change.", "Carrosserie lavée au gant avec deux seaux, du toit vers le bas", 80, "Lavage", "Lavage", false, 1 },
                    { 109, true, "Regardez les joints, les rétroviseurs, les logos et la plaque.", "Rinçage complet, sans reste de mousse", 90, "Lavage", "Lavage", false, 1 },
                    { 110, true, "Du toit vers le bas. Une goutte qui sèche laisse une trace.", "Voiture séchée tout de suite à la microfibre propre", 100, "Lavage", "Séchage", false, 1 },
                    { 111, true, null, "Entrées de portes, coffre et trappe à carburant essuyés", 110, "Lavage", "Séchage", false, 1 },
                    { 112, true, null, "Vitres, rétroviseurs et phares extérieurs sans trace", 120, "Lavage", "Finitions", false, 1 },
                    { 201, true, "Un dégât n'est pas noté ? Arrêtez et signalez-le avant de commencer.", "Tour de la voiture fait, dégâts comparés à l'état des lieux", 10, "Lavage", "Préparation", true, 2 },
                    { 202, true, "Sur une tôle chaude, le produit sèche et laisse des traces.", "Voiture à l'ombre, carrosserie et jantes froides", 20, "Lavage", "Préparation", false, 2 },
                    { 203, true, null, "Vitres, portes et coffre bien fermés", 30, "Lavage", "Préparation", false, 2 },
                    { 204, true, "On commence par le plus sale. Ce matériel ne touche jamais la peinture.", "Jantes et pneus lavés avec leur brosse et leur seau", 40, "Lavage", "Roues", false, 2 },
                    { 205, true, null, "Passages de roue et bas de caisse rincés", 50, "Lavage", "Roues", false, 2 },
                    { 206, true, "Gardez la lance à distance de la peinture, des joints et des pneus.", "Voiture rincée au jet, du toit vers le bas", 60, "Lavage", "Prélavage", false, 2 },
                    { 207, true, "Suivez le temps écrit sur le bidon. La mousse ne doit pas sécher.", "Mousse posée, laissée agir puis rincée", 70, "Lavage", "Prélavage", false, 2 },
                    { 208, true, "Un seau de shampoing, un seau d'eau claire : rincez le gant avant chaque reprise. Un gant tombé par terre se change.", "Carrosserie lavée au gant avec deux seaux, du toit vers le bas", 80, "Lavage", "Lavage", false, 2 },
                    { 209, true, "Regardez les joints, les rétroviseurs, les logos et la plaque.", "Rinçage complet, sans reste de mousse", 90, "Lavage", "Lavage", false, 2 },
                    { 210, true, "Du toit vers le bas. Une goutte qui sèche laisse une trace.", "Voiture séchée tout de suite à la microfibre propre", 100, "Lavage", "Séchage", false, 2 },
                    { 211, true, null, "Entrées de portes, coffre et trappe à carburant essuyés", 110, "Lavage", "Séchage", false, 2 },
                    { 212, true, null, "Vitres, rétroviseurs et phares extérieurs sans trace", 120, "Lavage", "Finitions", false, 2 },
                    { 213, true, "Rien ne se jette sans demander. Un objet de valeur se signale.", "Objets du client rangés dans un sac à part", 130, "Lavage", "Intérieur", false, 2 },
                    { 214, true, null, "Tapis sortis, battus et aspirés des deux côtés", 140, "Lavage", "Intérieur", false, 2 },
                    { 215, true, null, "Sièges, sols, dessous des sièges et coffre aspirés", 150, "Lavage", "Intérieur", false, 2 },
                    { 216, true, "Produit sur le chiffon, jamais directement sur les écrans ou les boutons.", "Tableau de bord, console, portes et aérations dépoussiérés", 160, "Lavage", "Intérieur", false, 2 },
                    { 217, true, "Pas de produit gras sur le volant ni sur les pédales : ça glisse.", "Volant, levier, poignées et ceintures nettoyés", 170, "Lavage", "Intérieur", false, 2 },
                    { 218, true, "En dernier, pour ne pas les resalir.", "Vitres intérieures sans trace", 180, "Lavage", "Intérieur", false, 2 },
                    { 219, true, null, "Tapis secs remis, objets du client remis à leur place", 190, "Lavage", "Intérieur", false, 2 },
                    { 301, true, "Un dégât n'est pas noté ? Arrêtez et signalez-le avant de commencer.", "Tour de la voiture fait, dégâts comparés à l'état des lieux", 10, "Lavage", "Préparation", true, 3 },
                    { 302, true, "Sur une tôle chaude, le produit sèche et laisse des traces.", "Voiture à l'ombre, carrosserie et jantes froides", 20, "Lavage", "Préparation", false, 3 },
                    { 303, true, null, "Vitres, portes et coffre bien fermés", 30, "Lavage", "Préparation", false, 3 },
                    { 304, true, "On commence par le plus sale. Ce matériel ne touche jamais la peinture.", "Jantes et pneus lavés avec leur brosse et leur seau", 40, "Lavage", "Roues", false, 3 },
                    { 305, true, null, "Passages de roue et bas de caisse rincés", 50, "Lavage", "Roues", false, 3 },
                    { 306, true, "Gardez la lance à distance de la peinture, des joints et des pneus.", "Voiture rincée au jet, du toit vers le bas", 60, "Lavage", "Prélavage", false, 3 },
                    { 307, true, "Suivez le temps écrit sur le bidon. La mousse ne doit pas sécher.", "Mousse posée, laissée agir puis rincée", 70, "Lavage", "Prélavage", false, 3 },
                    { 308, true, "Un seau de shampoing, un seau d'eau claire : rincez le gant avant chaque reprise. Un gant tombé par terre se change.", "Carrosserie lavée au gant avec deux seaux, du toit vers le bas", 80, "Lavage", "Lavage", false, 3 },
                    { 309, true, "Regardez les joints, les rétroviseurs, les logos et la plaque.", "Rinçage complet, sans reste de mousse", 90, "Lavage", "Lavage", false, 3 },
                    { 310, true, "Du toit vers le bas. Une goutte qui sèche laisse une trace.", "Voiture séchée tout de suite à la microfibre propre", 100, "Lavage", "Séchage", false, 3 },
                    { 311, true, null, "Entrées de portes, coffre et trappe à carburant essuyés", 110, "Lavage", "Séchage", false, 3 },
                    { 312, true, null, "Vitres, rétroviseurs et phares extérieurs sans trace", 120, "Lavage", "Finitions", false, 3 },
                    { 313, true, "Rien ne se jette sans demander. Un objet de valeur se signale.", "Objets du client rangés dans un sac à part", 130, "Lavage", "Intérieur", false, 3 },
                    { 314, true, null, "Tapis sortis, battus et aspirés des deux côtés", 140, "Lavage", "Intérieur", false, 3 },
                    { 315, true, null, "Sièges, sols, dessous des sièges et coffre aspirés", 150, "Lavage", "Intérieur", false, 3 },
                    { 316, true, "Produit sur le chiffon, jamais directement sur les écrans ou les boutons.", "Tableau de bord, console, portes et aérations dépoussiérés", 160, "Lavage", "Intérieur", false, 3 },
                    { 317, true, "Pas de produit gras sur le volant ni sur les pédales : ça glisse.", "Volant, levier, poignées et ceintures nettoyés", 170, "Lavage", "Intérieur", false, 3 },
                    { 318, true, "En dernier, pour ne pas les resalir.", "Vitres intérieures sans trace", 180, "Lavage", "Intérieur", false, 3 },
                    { 319, true, null, "Tapis secs remis, objets du client remis à leur place", 190, "Lavage", "Intérieur", false, 3 },
                    { 320, true, "À l'ombre. Temps de pose écrit sur le produit.", "Cire posée en couche fine puis essuyée", 200, "Lavage", "Finitions", false, 3 },
                    { 321, true, "Jamais sur la bande de roulement ni sur les disques de frein.", "Pneus brillants, sans projection sur la carrosserie ni sur le disque", 210, "Lavage", "Finitions", false, 3 },
                    { 322, true, null, "Plastiques extérieurs traités", 220, "Lavage", "Finitions", false, 3 },
                    { 401, true, "Un défaut n'est pas noté ? Signalez-le avant de commencer.", "Tour de l'intérieur fait : taches, déchirures et brûlures comparées à l'état des lieux", 10, "Detailing", "Préparation", true, 4 },
                    { 402, true, "Chaque matière a son produit.", "Matières repérées : tissu, cuir, alcantara", 20, "Detailing", "Préparation", false, 4 },
                    { 403, true, "On vérifie que la couleur ne part pas.", "Produit essayé sur une petite zone cachée", 30, "Detailing", "Préparation", true, 4 },
                    { 404, true, "Rien ne se jette sans demander. Un objet de valeur se signale.", "Objets du client rangés dans un sac à part", 40, "Detailing", "Intérieur", false, 4 },
                    { 405, true, null, "Tapis sortis, battus et aspirés des deux côtés", 50, "Detailing", "Intérieur", false, 4 },
                    { 406, true, null, "Sièges, sols, dessous des sièges et coffre aspirés", 60, "Detailing", "Intérieur", false, 4 },
                    { 407, true, "Produit sur le chiffon, jamais directement sur les écrans ou les boutons.", "Tableau de bord, console, portes et aérations dépoussiérés", 70, "Detailing", "Intérieur", false, 4 },
                    { 408, true, "Pas de produit gras sur le volant ni sur les pédales : ça glisse.", "Volant, levier, poignées et ceintures nettoyés", 80, "Detailing", "Intérieur", false, 4 },
                    { 409, true, "Tamponnez, ne frottez pas fort. Tissu humide, jamais trempé.", "Taches traitées une par une", 90, "Detailing", "Nettoyage en profondeur", false, 4 },
                    { 410, true, null, "Plastiques, rails de sièges et recoins brossés", 100, "Detailing", "Nettoyage en profondeur", false, 4 },
                    { 411, true, "Produit sur le chiffon. Test sur une zone cachée d'abord.", "Cuir nettoyé puis nourri (s'il y en a)", 110, "Detailing", "Nettoyage en profondeur", false, 4 },
                    { 412, true, "En dernier, pour ne pas les resalir.", "Vitres intérieures sans trace", 120, "Detailing", "Intérieur", false, 4 },
                    { 413, true, null, "Tapis secs remis, objets du client remis à leur place", 130, "Detailing", "Intérieur", false, 4 },
                    { 501, true, "Un défaut n'est pas noté ? Signalez-le avant de commencer.", "Tour de l'intérieur fait : taches, déchirures et brûlures comparées à l'état des lieux", 10, "Detailing", "Préparation", true, 5 },
                    { 502, true, "Chaque matière a son produit.", "Matières repérées : tissu, cuir, alcantara", 20, "Detailing", "Préparation", false, 5 },
                    { 503, true, "On vérifie que la couleur ne part pas.", "Produit essayé sur une petite zone cachée", 30, "Detailing", "Préparation", true, 5 },
                    { 504, true, "Rien ne se jette sans demander. Un objet de valeur se signale.", "Objets du client rangés dans un sac à part", 40, "Detailing", "Intérieur", false, 5 },
                    { 505, true, null, "Tapis sortis, battus et aspirés des deux côtés", 50, "Detailing", "Intérieur", false, 5 },
                    { 506, true, null, "Sièges, sols, dessous des sièges et coffre aspirés", 60, "Detailing", "Intérieur", false, 5 },
                    { 507, true, "Produit sur le chiffon, jamais directement sur les écrans ou les boutons.", "Tableau de bord, console, portes et aérations dépoussiérés", 70, "Detailing", "Intérieur", false, 5 },
                    { 508, true, "Pas de produit gras sur le volant ni sur les pédales : ça glisse.", "Volant, levier, poignées et ceintures nettoyés", 80, "Detailing", "Intérieur", false, 5 },
                    { 509, true, "Tamponnez, ne frottez pas fort. Tissu humide, jamais trempé.", "Taches traitées une par une", 90, "Detailing", "Nettoyage en profondeur", false, 5 },
                    { 510, true, null, "Plastiques, rails de sièges et recoins brossés", 100, "Detailing", "Nettoyage en profondeur", false, 5 },
                    { 511, true, "Produit sur le chiffon. Test sur une zone cachée d'abord.", "Cuir nettoyé puis nourri (s'il y en a)", 110, "Detailing", "Nettoyage en profondeur", false, 5 },
                    { 512, true, "Pas de mouillage direct sur les airbags et les prises des sièges.", "Sièges et moquettes shampouinés puis extraits", 120, "Detailing", "Shampoing", false, 5 },
                    { 513, true, "Trop d'eau décolle le tissu.", "Ciel de toit nettoyé à peine humide", 130, "Detailing", "Shampoing", false, 5 },
                    { 514, true, "Portes ouvertes ou ventilation. L'humidité enfermée sent mauvais.", "Habitacle sec au toucher avant de rendre la voiture", 140, "Detailing", "Shampoing", true, 5 },
                    { 515, true, "En dernier, pour ne pas les resalir.", "Vitres intérieures sans trace", 150, "Detailing", "Intérieur", false, 5 },
                    { 516, true, null, "Tapis secs remis, objets du client remis à leur place", 160, "Detailing", "Intérieur", false, 5 },
                    { 601, true, "Un dégât n'est pas noté ? Arrêtez et signalez-le avant de commencer.", "Tour de la voiture fait, dégâts comparés à l'état des lieux", 10, "Detailing", "Préparation", true, 6 },
                    { 602, true, "Sur une tôle chaude, le produit sèche et laisse des traces.", "Voiture à l'ombre, carrosserie et jantes froides", 20, "Detailing", "Préparation", false, 6 },
                    { 603, true, null, "Vitres, portes et coffre bien fermés", 30, "Detailing", "Préparation", false, 6 },
                    { 604, true, "On commence par le plus sale. Ce matériel ne touche jamais la peinture.", "Jantes et pneus lavés avec leur brosse et leur seau", 40, "Detailing", "Roues", false, 6 },
                    { 605, true, null, "Passages de roue et bas de caisse rincés", 50, "Detailing", "Roues", false, 6 },
                    { 606, true, "Gardez la lance à distance de la peinture, des joints et des pneus.", "Voiture rincée au jet, du toit vers le bas", 60, "Detailing", "Prélavage", false, 6 },
                    { 607, true, "Suivez le temps écrit sur le bidon. La mousse ne doit pas sécher.", "Mousse posée, laissée agir puis rincée", 70, "Detailing", "Prélavage", false, 6 },
                    { 608, true, "Un seau de shampoing, un seau d'eau claire : rincez le gant avant chaque reprise. Un gant tombé par terre se change.", "Carrosserie lavée au gant avec deux seaux, du toit vers le bas", 80, "Detailing", "Lavage", false, 6 },
                    { 609, true, "Regardez les joints, les rétroviseurs, les logos et la plaque.", "Rinçage complet, sans reste de mousse", 90, "Detailing", "Lavage", false, 6 },
                    { 610, true, "Du toit vers le bas. Une goutte qui sèche laisse une trace.", "Voiture séchée tout de suite à la microfibre propre", 100, "Detailing", "Séchage", false, 6 },
                    { 611, true, null, "Entrées de portes, coffre et trappe à carburant essuyés", 110, "Detailing", "Séchage", false, 6 },
                    { 612, true, null, "Vitres, rétroviseurs et phares extérieurs sans trace", 120, "Detailing", "Finitions", false, 6 },
                    { 613, true, "Suivez le temps écrit sur le bidon. Ne pas laisser sécher.", "Produit anti-ferreux posé, laissé agir puis rincé", 130, "Detailing", "Décontamination", false, 6 },
                    { 614, true, null, "Goudron et colle retirés", 140, "Detailing", "Décontamination", false, 6 },
                    { 615, true, "Une gomme tombée par terre se jette.", "Gomme (clay) passée avec lubrifiant, puis rinçage et séchage", 150, "Detailing", "Décontamination", false, 6 },
                    { 616, true, null, "Peinture inspectée à la lampe, défauts notés", 160, "Detailing", "Avant de polir", false, 6 },
                    { 617, true, "Valeur trop basse ou très différente d'un panneau à l'autre : ne polissez pas, signalez-le.", "Épaisseur de peinture mesurée sur chaque panneau", 170, "Detailing", "Avant de polir", true, 6 },
                    { 618, true, null, "Joints, plastiques, logos et arêtes protégés au ruban", 180, "Detailing", "Avant de polir", false, 6 },
                    { 619, true, "Commencez par le couple pad et produit le moins agressif.", "Essai fait sur une petite zone, résultat vérifié à la lampe", 190, "Detailing", "Avant de polir", true, 6 },
                    { 620, true, "Passages croisés, machine toujours en mouvement. Attention aux arêtes.", "Polissage de finition panneau par panneau, résidus essuyés", 200, "Detailing", "Polissage", false, 6 },
                    { 621, true, "Sans dégraissage, la protection tient mal et les défauts restent cachés.", "Peinture dégraissée (alcool isopropylique ou produit de préparation)", 210, "Detailing", "Protection", false, 6 },
                    { 622, true, "Respectez le temps de pose et d'essuyage du produit.", "Protection posée sur toute la surface, sans oubli", 220, "Detailing", "Protection", false, 6 },
                    { 623, true, null, "Rubans retirés, poussière de polish enlevée des joints et des logos", 230, "Detailing", "Finitions", false, 6 },
                    { 624, true, null, "Contrôle final à la lampe : ni hologramme ni trace", 240, "Detailing", "Finitions", false, 6 },
                    { 701, true, "Un dégât n'est pas noté ? Arrêtez et signalez-le avant de commencer.", "Tour de la voiture fait, dégâts comparés à l'état des lieux", 10, "Detailing", "Préparation", true, 7 },
                    { 702, true, "Sur une tôle chaude, le produit sèche et laisse des traces.", "Voiture à l'ombre, carrosserie et jantes froides", 20, "Detailing", "Préparation", false, 7 },
                    { 703, true, null, "Vitres, portes et coffre bien fermés", 30, "Detailing", "Préparation", false, 7 },
                    { 704, true, "On commence par le plus sale. Ce matériel ne touche jamais la peinture.", "Jantes et pneus lavés avec leur brosse et leur seau", 40, "Detailing", "Roues", false, 7 },
                    { 705, true, null, "Passages de roue et bas de caisse rincés", 50, "Detailing", "Roues", false, 7 },
                    { 706, true, "Gardez la lance à distance de la peinture, des joints et des pneus.", "Voiture rincée au jet, du toit vers le bas", 60, "Detailing", "Prélavage", false, 7 },
                    { 707, true, "Suivez le temps écrit sur le bidon. La mousse ne doit pas sécher.", "Mousse posée, laissée agir puis rincée", 70, "Detailing", "Prélavage", false, 7 },
                    { 708, true, "Un seau de shampoing, un seau d'eau claire : rincez le gant avant chaque reprise. Un gant tombé par terre se change.", "Carrosserie lavée au gant avec deux seaux, du toit vers le bas", 80, "Detailing", "Lavage", false, 7 },
                    { 709, true, "Regardez les joints, les rétroviseurs, les logos et la plaque.", "Rinçage complet, sans reste de mousse", 90, "Detailing", "Lavage", false, 7 },
                    { 710, true, "Du toit vers le bas. Une goutte qui sèche laisse une trace.", "Voiture séchée tout de suite à la microfibre propre", 100, "Detailing", "Séchage", false, 7 },
                    { 711, true, null, "Entrées de portes, coffre et trappe à carburant essuyés", 110, "Detailing", "Séchage", false, 7 },
                    { 712, true, null, "Vitres, rétroviseurs et phares extérieurs sans trace", 120, "Detailing", "Finitions", false, 7 },
                    { 713, true, "Suivez le temps écrit sur le bidon. Ne pas laisser sécher.", "Produit anti-ferreux posé, laissé agir puis rincé", 130, "Detailing", "Décontamination", false, 7 },
                    { 714, true, null, "Goudron et colle retirés", 140, "Detailing", "Décontamination", false, 7 },
                    { 715, true, "Une gomme tombée par terre se jette.", "Gomme (clay) passée avec lubrifiant, puis rinçage et séchage", 150, "Detailing", "Décontamination", false, 7 },
                    { 716, true, null, "Peinture inspectée à la lampe, défauts notés", 160, "Detailing", "Avant de polir", false, 7 },
                    { 717, true, "Valeur trop basse ou très différente d'un panneau à l'autre : ne polissez pas, signalez-le.", "Épaisseur de peinture mesurée sur chaque panneau", 170, "Detailing", "Avant de polir", true, 7 },
                    { 718, true, null, "Joints, plastiques, logos et arêtes protégés au ruban", 180, "Detailing", "Avant de polir", false, 7 },
                    { 719, true, "Commencez par le couple pad et produit le moins agressif.", "Essai fait sur une petite zone, résultat vérifié à la lampe", 190, "Detailing", "Avant de polir", true, 7 },
                    { 720, true, "Passages croisés, machine toujours en mouvement. Attention aux arêtes.", "Correction panneau par panneau (pad et produit de coupe)", 200, "Detailing", "Polissage", false, 7 },
                    { 721, true, null, "Chaque panneau dégraissé et vérifié à la lampe avant la suite", 210, "Detailing", "Polissage", false, 7 },
                    { 722, true, null, "Finition panneau par panneau (pad doux et produit de finition)", 220, "Detailing", "Polissage", false, 7 },
                    { 723, true, "Sans dégraissage, la protection tient mal et les défauts restent cachés.", "Peinture dégraissée (alcool isopropylique ou produit de préparation)", 230, "Detailing", "Protection", false, 7 },
                    { 724, true, "Respectez le temps de pose et d'essuyage du produit.", "Protection posée sur toute la surface, sans oubli", 240, "Detailing", "Protection", false, 7 },
                    { 725, true, null, "Rubans retirés, poussière de polish enlevée des joints et des logos", 250, "Detailing", "Finitions", false, 7 },
                    { 726, true, null, "Contrôle final à la lampe : ni hologramme ni trace", 260, "Detailing", "Finitions", false, 7 },
                    { 801, true, "Regardez ce qui a été fait et conseillé la dernière fois.", "Travaux demandés relus, historique de la voiture consulté", 10, "Mecanique", "Avant de commencer", false, 8 },
                    { 802, true, "Un voyant ou un dégât n'est pas noté ? Signalez-le avant de commencer.", "Tour de la voiture fait, dégâts et voyants comparés à l'état des lieux", 20, "Mecanique", "Avant de commencer", true, 8 },
                    { 803, true, null, "Kilométrage relevé au compteur", 30, "Mecanique", "Avant de commencer", false, 8 },
                    { 804, true, null, "Protections posées : siège, volant, tapis, ailes", 40, "Mecanique", "Avant de commencer", false, 8 },
                    { 805, true, null, "Panne décrite par le client reproduite ou constatée", 50, "Mecanique", "Diagnostic", false, 8 },
                    { 806, true, null, "Codes défaut lus et notés avant tout effacement", 60, "Mecanique", "Diagnostic", false, 8 },
                    { 807, true, null, "Niveaux et fuites contrôlés", 70, "Mecanique", "Diagnostic", false, 8 },
                    { 808, true, null, "Batterie et charge contrôlées", 80, "Mecanique", "Diagnostic", false, 8 },
                    { 809, true, null, "Pneus, freins et éclairage regardés", 90, "Mecanique", "Diagnostic", false, 8 },
                    { 810, true, "Un code défaut donne une piste, pas la pièce à changer.", "Cause confirmée par une mesure ou un essai", 100, "Mecanique", "Diagnostic", false, 8 },
                    { 811, true, "Aucune pièce n'est posée avant l'accord du client.", "Travaux conseillés notés dans le compte rendu", 110, "Mecanique", "Diagnostic", false, 8 },
                    { 812, true, null, "Outils et chiffons comptés et rangés, rien d'oublié dans la voiture", 120, "Mecanique", "Fin", true, 8 },
                    { 813, true, null, "Protections retirées, volant et poignées propres", 130, "Mecanique", "Fin", false, 8 },
                    { 814, true, null, "Compte rendu rempli : kilométrage, travaux, pièces, prochain entretien", 140, "Mecanique", "Fin", false, 8 },
                    { 901, true, "Regardez ce qui a été fait et conseillé la dernière fois.", "Travaux demandés relus, historique de la voiture consulté", 10, "Mecanique", "Avant de commencer", false, 9 },
                    { 902, true, "Un voyant ou un dégât n'est pas noté ? Signalez-le avant de commencer.", "Tour de la voiture fait, dégâts et voyants comparés à l'état des lieux", 20, "Mecanique", "Avant de commencer", true, 9 },
                    { 903, true, null, "Kilométrage relevé au compteur", 30, "Mecanique", "Avant de commencer", false, 9 },
                    { 904, true, null, "Protections posées : siège, volant, tapis, ailes", 40, "Mecanique", "Avant de commencer", false, 9 },
                    { 905, true, "Regardez le carnet ou la base technique, jamais au hasard.", "Huile vérifiée : viscosité et norme demandées pour ce moteur", 50, "Mecanique", "Préparation", true, 9 },
                    { 906, true, null, "Filtre neuf comparé à l'ancien ou à la référence", 60, "Mecanique", "Préparation", false, 9 },
                    { 907, true, null, "Niveau et état de l'ancienne huile notés, fuites cherchées", 70, "Mecanique", "Préparation", false, 9 },
                    { 908, true, "Jamais sous une voiture tenue seulement par un cric.", "Voiture levée aux points prévus par le constructeur, stable et calée", 80, "Mecanique", "Sécurité", true, 9 },
                    { 909, true, null, "Huile vidangée et récupérée dans le bac", 90, "Mecanique", "Vidange", false, 9 },
                    { 910, true, "Deux joints l'un sur l'autre = fuite assurée.", "Ancien joint du filtre bien parti, portée nettoyée", 100, "Mecanique", "Vidange", true, 9 },
                    { 911, true, null, "Filtre neuf posé, joint huilé, serré comme demandé", 110, "Mecanique", "Vidange", false, 9 },
                    { 912, true, "À la clé dynamométrique.", "Joint du bouchon neuf, bouchon serré au couple constructeur", 120, "Mecanique", "Vidange", true, 9 },
                    { 913, true, "Mettez un peu moins que la quantité prévue, puis complétez à la jauge.", "Huile neuve versée, bouchon de remplissage refermé", 130, "Mecanique", "Vidange", true, 9 },
                    { 914, true, null, "Filtres à air et habitacle changés s'ils sont prévus", 140, "Mecanique", "Vidange", false, 9 },
                    { 915, true, null, "Moteur démarré : voyant d'huile éteint, aucune fuite dessous", 150, "Mecanique", "Vérification", true, 9 },
                    { 916, true, null, "Moteur arrêté, attente, puis niveau d'huile entre mini et maxi", 160, "Mecanique", "Vérification", true, 9 },
                    { 917, true, null, "Autres niveaux contrôlés : refroidissement, frein, lave-glace", 170, "Mecanique", "Vérification", false, 9 },
                    { 918, true, null, "Compteur d'entretien remis à zéro, étiquette de prochaine vidange posée", 180, "Mecanique", "Vérification", false, 9 },
                    { 919, true, null, "Huile usée et filtre mis dans leurs bacs de récupération", 190, "Mecanique", "Vérification", false, 9 },
                    { 920, true, null, "Outils et chiffons comptés et rangés, rien d'oublié dans la voiture", 200, "Mecanique", "Fin", true, 9 },
                    { 921, true, null, "Protections retirées, volant et poignées propres", 210, "Mecanique", "Fin", false, 9 },
                    { 922, true, null, "Compte rendu rempli : kilométrage, travaux, pièces, prochain entretien", 220, "Mecanique", "Fin", false, 9 },
                    { 1001, true, "Regardez ce qui a été fait et conseillé la dernière fois.", "Travaux demandés relus, historique de la voiture consulté", 10, "Mecanique", "Avant de commencer", false, 10 },
                    { 1002, true, "Un voyant ou un dégât n'est pas noté ? Signalez-le avant de commencer.", "Tour de la voiture fait, dégâts et voyants comparés à l'état des lieux", 20, "Mecanique", "Avant de commencer", true, 10 },
                    { 1003, true, null, "Kilométrage relevé au compteur", 30, "Mecanique", "Avant de commencer", false, 10 },
                    { 1004, true, null, "Protections posées : siège, volant, tapis, ailes", 40, "Mecanique", "Avant de commencer", false, 10 },
                    { 1005, true, null, "Plaquettes neuves comparées aux anciennes : forme, témoin d'usure, sens", 50, "Mecanique", "Préparation", false, 10 },
                    { 1006, true, "Le niveau monte quand on repousse les pistons : évitez le débordement.", "Niveau du liquide de frein regardé avant de repousser les pistons", 60, "Mecanique", "Préparation", false, 10 },
                    { 1007, true, "Jamais sous une voiture tenue seulement par un cric.", "Voiture levée aux points prévus par le constructeur, stable et calée", 70, "Mecanique", "Sécurité", true, 10 },
                    { 1008, true, "L'autre côté sert de modèle.", "Un seul côté démonté à la fois", 80, "Mecanique", "Démontage", false, 10 },
                    { 1009, true, null, "Étrier suspendu, jamais pendu à son flexible", 90, "Mecanique", "Démontage", true, 10 },
                    { 1010, true, "Sous la cote minimale gravée sur le disque, ou fissuré : signalez-le, on ne remonte pas.", "Disques contrôlés : épaisseur, fissures, rayures", 100, "Mecanique", "Démontage", true, 10 },
                    { 1011, true, null, "Pistons, soufflets et flexibles contrôlés, aucune fuite", 110, "Mecanique", "Démontage", true, 10 },
                    { 1012, true, null, "Support et guides nettoyés, guides graissés avec la bonne graisse", 120, "Mecanique", "Remontage", false, 10 },
                    { 1013, true, null, "Plaquettes posées des deux côtés de l'essieu, garniture côté disque, sans graisse dessus", 130, "Mecanique", "Remontage", true, 10 },
                    { 1014, true, "À la clé dynamométrique.", "Vis d'étrier serrées au couple constructeur", 140, "Mecanique", "Remontage", true, 10 },
                    { 1015, true, null, "Roues serrées en étoile au couple constructeur, voiture au sol", 150, "Mecanique", "Remontage", true, 10 },
                    { 1016, true, "Au premier appui, la pédale peut aller au plancher.", "Pédale pompée jusqu'à ce qu'elle soit dure, avant de déplacer la voiture", 160, "Mecanique", "Vérification", true, 10 },
                    { 1017, true, null, "Niveau du liquide de frein correct, feux stop allumés", 170, "Mecanique", "Vérification", true, 10 },
                    { 1018, true, null, "Essai à faible vitesse, puis sur route : freinage droit, sans bruit", 180, "Mecanique", "Vérification", true, 10 },
                    { 1019, true, "Freinages doux pendant environ 200 km, sauf consigne du fabricant.", "Rodage expliqué au comptoir pour le client", 190, "Mecanique", "Vérification", false, 10 },
                    { 1020, true, null, "Outils et chiffons comptés et rangés, rien d'oublié dans la voiture", 200, "Mecanique", "Fin", true, 10 },
                    { 1021, true, null, "Protections retirées, volant et poignées propres", 210, "Mecanique", "Fin", false, 10 },
                    { 1022, true, null, "Compte rendu rempli : kilométrage, travaux, pièces, prochain entretien", 220, "Mecanique", "Fin", false, 10 },
                    { 1201, true, "Un phare fissuré ou avec de l'eau à l'intérieur ne se rénove pas : signalez-le.", "État des deux phares vérifié : fissure, buée à l'intérieur", 10, "Detailing", "Préparation", true, 12 },
                    { 1202, true, null, "Phares lavés et séchés", 20, "Detailing", "Préparation", false, 12 },
                    { 1203, true, null, "Peinture et joints autour protégés au ruban", 30, "Detailing", "Préparation", true, 12 },
                    { 1204, true, "Gardez la surface mouillée et rincez entre deux grains.", "Ponçage à l'eau, du grain le plus gros au plus fin", 40, "Detailing", "Rénovation", false, 12 },
                    { 1205, true, null, "Polissage jusqu'à transparence, même aspect des deux côtés", 50, "Detailing", "Rénovation", false, 12 },
                    { 1206, true, "Sans protection, le phare jaunit vite de nouveau.", "Phares dégraissés, puis protection anti-UV posée", 60, "Detailing", "Rénovation", true, 12 },
                    { 1207, true, null, "Rubans retirés, feux allumés et vérifiés", 70, "Detailing", "Finitions", false, 12 },
                    { 9101, true, "Un dégât n'est pas noté ? Arrêtez et signalez-le avant de commencer.", "Tour de la voiture fait, dégâts comparés à l'état des lieux", 10, "Lavage", "Préparation", true, null },
                    { 9102, true, "Sur une tôle chaude, le produit sèche et laisse des traces.", "Voiture à l'ombre, carrosserie et jantes froides", 20, "Lavage", "Préparation", false, null },
                    { 9103, true, null, "Vitres, portes et coffre bien fermés", 30, "Lavage", "Préparation", false, null },
                    { 9104, true, "On commence par le plus sale. Ce matériel ne touche jamais la peinture.", "Jantes et pneus lavés avec leur brosse et leur seau", 40, "Lavage", "Roues", false, null },
                    { 9105, true, null, "Passages de roue et bas de caisse rincés", 50, "Lavage", "Roues", false, null },
                    { 9106, true, "Gardez la lance à distance de la peinture, des joints et des pneus.", "Voiture rincée au jet, du toit vers le bas", 60, "Lavage", "Prélavage", false, null },
                    { 9107, true, "Suivez le temps écrit sur le bidon. La mousse ne doit pas sécher.", "Mousse posée, laissée agir puis rincée", 70, "Lavage", "Prélavage", false, null },
                    { 9108, true, "Un seau de shampoing, un seau d'eau claire : rincez le gant avant chaque reprise. Un gant tombé par terre se change.", "Carrosserie lavée au gant avec deux seaux, du toit vers le bas", 80, "Lavage", "Lavage", false, null },
                    { 9109, true, "Regardez les joints, les rétroviseurs, les logos et la plaque.", "Rinçage complet, sans reste de mousse", 90, "Lavage", "Lavage", false, null },
                    { 9110, true, "Du toit vers le bas. Une goutte qui sèche laisse une trace.", "Voiture séchée tout de suite à la microfibre propre", 100, "Lavage", "Séchage", false, null },
                    { 9111, true, null, "Entrées de portes, coffre et trappe à carburant essuyés", 110, "Lavage", "Séchage", false, null },
                    { 9112, true, null, "Vitres, rétroviseurs et phares extérieurs sans trace", 120, "Lavage", "Finitions", false, null },
                    { 9201, true, "Regardez ce qui a été fait et conseillé la dernière fois.", "Travaux demandés relus, historique de la voiture consulté", 10, "Mecanique", "Avant de commencer", false, null },
                    { 9202, true, "Un voyant ou un dégât n'est pas noté ? Signalez-le avant de commencer.", "Tour de la voiture fait, dégâts et voyants comparés à l'état des lieux", 20, "Mecanique", "Avant de commencer", true, null },
                    { 9203, true, null, "Kilométrage relevé au compteur", 30, "Mecanique", "Avant de commencer", false, null },
                    { 9204, true, null, "Protections posées : siège, volant, tapis, ailes", 40, "Mecanique", "Avant de commencer", false, null },
                    { 9205, true, null, "Pièces neuves comparées aux anciennes", 50, "Mecanique", "Travail", false, null },
                    { 9206, true, "Jamais sous une voiture tenue seulement par un cric.", "Voiture levée aux points prévus et calée (si elle a été levée)", 60, "Mecanique", "Sécurité", false, null },
                    { 9207, true, null, "Travaux faits selon la méthode du constructeur", 70, "Mecanique", "Travail", false, null },
                    { 9208, true, null, "Serrages importants faits à la clé dynamométrique", 80, "Mecanique", "Travail", false, null },
                    { 9209, true, null, "Roues serrées au couple (si elles ont été démontées)", 90, "Mecanique", "Vérification", false, null },
                    { 9210, true, null, "Aucune fuite, aucun voyant, moteur tournant", 100, "Mecanique", "Vérification", true, null },
                    { 9211, true, null, "Essai fait, panne du client disparue", 110, "Mecanique", "Vérification", false, null },
                    { 9212, true, null, "Outils et chiffons comptés et rangés, rien d'oublié dans la voiture", 120, "Mecanique", "Fin", true, null },
                    { 9213, true, null, "Protections retirées, volant et poignées propres", 130, "Mecanique", "Fin", false, null },
                    { 9214, true, null, "Compte rendu rempli : kilométrage, travaux, pièces, prochain entretien", 140, "Mecanique", "Fin", false, null },
                    { 9301, true, "Un dégât n'est pas noté ? Arrêtez et signalez-le avant de commencer.", "Tour de la voiture fait, dégâts comparés à l'état des lieux", 10, "Detailing", "Préparation", true, null },
                    { 9302, true, "Chaque matière a son produit.", "Matières repérées : tissu, cuir, alcantara", 20, "Detailing", "Préparation", false, null },
                    { 9303, true, "On vérifie que la couleur ne part pas.", "Produit essayé sur une petite zone cachée", 30, "Detailing", "Préparation", true, null },
                    { 9304, true, null, "Zone nettoyée avant tout traitement", 40, "Detailing", "Travail", false, null },
                    { 9305, true, "Dosage, temps de pose et protections : ceux du fabricant.", "Prestation faite selon la fiche du produit", 50, "Detailing", "Travail", false, null },
                    { 9306, true, null, "Résidus et rubans retirés", 60, "Detailing", "Finitions", false, null },
                    { 9307, true, null, "Résultat vérifié à la lampe, comparé à la demande du client", 70, "Detailing", "Finitions", false, null }
                });

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 1,
                column: "SaufServices",
                value: new int[0]);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 2,
                column: "SaufServices",
                value: new int[0]);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 3,
                column: "SaufServices",
                value: new int[0]);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 4,
                column: "SaufServices",
                value: new int[0]);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 5,
                column: "SaufServices",
                value: new int[0]);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 6,
                column: "SaufServices",
                value: new[] { 4, 5, 12 });

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 7,
                column: "SaufServices",
                value: new[] { 4, 5, 12 });

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 8,
                column: "SaufServices",
                value: new[] { 4, 5, 12 });

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 9,
                column: "SaufServices",
                value: new[] { 4, 5 });

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 10,
                column: "SaufServices",
                value: new[] { 4, 5, 12 });

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 11,
                column: "SaufServices",
                value: new[] { 4, 5, 12 });

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 12,
                column: "SaufServices",
                value: new[] { 4, 5, 12 });

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 13,
                column: "SaufServices",
                value: new[] { 4, 5, 12 });

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 14,
                column: "SaufServices",
                value: new[] { 1, 6, 7, 12 });

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 15,
                column: "SaufServices",
                value: new[] { 1, 6, 7, 12 });

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 16,
                column: "SaufServices",
                value: new[] { 1, 6, 7, 12 });

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 17,
                column: "SaufServices",
                value: new[] { 1, 6, 7, 12 });

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 18,
                column: "SaufServices",
                value: new[] { 1, 6, 7, 12 });

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 19,
                column: "SaufServices",
                value: new[] { 1, 6, 7, 12 });

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 20,
                column: "SaufServices",
                value: new[] { 4, 5, 12 });

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 21,
                column: "SaufServices",
                value: new[] { 4, 5, 12 });

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 22,
                column: "SaufServices",
                value: new[] { 4, 5, 12 });

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 23,
                column: "SaufServices",
                value: new[] { 4, 5, 12 });

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 24,
                column: "SaufServices",
                value: new[] { 6, 7, 12 });

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 25,
                column: "SaufServices",
                value: new int[0]);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 26,
                column: "SaufServices",
                value: new int[0]);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 27,
                column: "SaufServices",
                value: new int[0]);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 28,
                column: "SaufServices",
                value: new int[0]);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 29,
                column: "SaufServices",
                value: new int[0]);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 30,
                column: "SaufServices",
                value: new int[0]);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 31,
                column: "SaufServices",
                value: new int[0]);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 32,
                column: "SaufServices",
                value: new int[0]);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 33,
                column: "SaufServices",
                value: new int[0]);

            migrationBuilder.UpdateData(
                table: "PointsControle",
                keyColumn: "Id",
                keyValue: 34,
                column: "SaufServices",
                value: new int[0]);

            migrationBuilder.UpdateData(
                table: "Reglages",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "ControleQualiteObligatoire", "EtapesObligatoires" },
                values: new object[] { true, true });

            migrationBuilder.InsertData(
                table: "TachesRoutine",
                columns: new[] { "Id", "Actif", "Libelle", "Moment", "Ordre" },
                values: new object[,]
                {
                    { 1, true, "Garage ouvert, alarme coupée, éclairage allumé", "Ouverture", 10 },
                    { 2, true, "Équipe présente ; un absent est noté et son poste réorganisé", "Ouverture", 20 },
                    { 3, true, "Rendez-vous et voitures du jour lus avec l'équipe", "Ouverture", 30 },
                    { 4, true, "Eau, compresseur, nettoyeur haute pression et aspirateur essayés", "Ouverture", 40 },
                    { 5, true, "Pont ou cric contrôlé, sol sec et dégagé", "Ouverture", 50 },
                    { 6, true, "Produits et microfibres propres prêts, manques notés", "Ouverture", 60 },
                    { 7, true, "Fond de caisse compté", "Ouverture", 70 },
                    { 8, true, "Aucune voiture oubliée : prête, payée, ou client prévenu qu'elle reste", "Fermeture", 80 },
                    { 9, true, "Clés des voitures qui restent rangées sous clé", "Fermeture", 90 },
                    { 10, true, "Messages et demandes de rendez-vous traités", "Fermeture", 100 },
                    { 11, true, "Caisse comptée et fermée dans l'appli", "Fermeture", 110 },
                    { 12, true, "Microfibres au lavage, postes rangés, sol nettoyé", "Fermeture", 120 },
                    { 13, true, "Huiles usées et déchets dans leurs bacs", "Fermeture", 130 },
                    { 14, true, "Eau, compresseur et machines coupés", "Fermeture", 140 },
                    { 15, true, "Portes fermées, alarme mise", "Fermeture", 150 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AbsencesAdmin_Au",
                table: "AbsencesAdmin",
                column: "Au");

            migrationBuilder.CreateIndex(
                name: "IX_AbsencesAdmin_RemplacantId",
                table: "AbsencesAdmin",
                column: "RemplacantId");

            migrationBuilder.CreateIndex(
                name: "IX_EtapesTravail_ServiceId",
                table: "EtapesTravail",
                column: "ServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_ExceptionsAtelier_Le",
                table: "ExceptionsAtelier",
                column: "Le");

            migrationBuilder.CreateIndex(
                name: "IX_ExceptionsAtelier_PassageId",
                table: "ExceptionsAtelier",
                column: "PassageId");

            migrationBuilder.CreateIndex(
                name: "IX_LignesTravail_PassageId_EtapeId",
                table: "LignesTravail",
                columns: new[] { "PassageId", "EtapeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RoutinesFaites_TacheId",
                table: "RoutinesFaites",
                column: "TacheId");

            migrationBuilder.CreateIndex(
                name: "IX_Signalements_PassageId",
                table: "Signalements",
                column: "PassageId");

            migrationBuilder.CreateIndex(
                name: "IX_Signalements_ReponduLe",
                table: "Signalements",
                column: "ReponduLe");

            // Le numéro 12 était déjà pris par « Lavage intérieur » (migration ReservationEnLigne) : la rénovation des phares n'a donc
            // jamais été ajoutée au catalogue. On l'ajoute, toujours inactive, et on lui donne sa méthode par sa clé, pas par son numéro.
            migrationBuilder.Sql("""
                INSERT INTO "Services" ("Actif", "Categorie", "DureeMinutes", "EstForfait", "Nom", "Ordre", "PrestationCle", "PrixTtc")
                SELECT false, 'Detailing', NULL, true, 'Rénovation des phares', 5, 'renovation-phares', 60.000
                WHERE NOT EXISTS (SELECT 1 FROM "Services" WHERE "PrestationCle" = 'renovation-phares');

                UPDATE "EtapesTravail" SET "ServiceId" = (SELECT MIN("Id") FROM "Services" WHERE "PrestationCle" = 'renovation-phares')
                WHERE "ServiceId" = 12;

                UPDATE "PointsControle"
                SET "SaufServices" = array_replace("SaufServices", 12, (SELECT MIN("Id") FROM "Services" WHERE "PrestationCle" = 'renovation-phares'))
                WHERE 12 = ANY ("SaufServices");

                -- Pas de contrôle extérieur après un lavage intérieur, ni d'intérieur après une protection de carrosserie.
                UPDATE "PointsControle" SET "SaufServices" = "SaufServices" || ARRAY(SELECT "Id" FROM "Services" WHERE "PrestationCle" = 'lavage-interieur')
                WHERE "Id" BETWEEN 6 AND 13;
                UPDATE "PointsControle" SET "SaufServices" = "SaufServices" || ARRAY(SELECT "Id" FROM "Services" WHERE "PrestationCle" = 'protection-carrosserie')
                WHERE "Id" BETWEEN 14 AND 19 OR "Id" = 24;
                """);

            // Prestations ajoutées sans numéro fixe : leur méthode reprend les étapes des prestations voisines.
            migrationBuilder.Sql("""
                INSERT INTO "EtapesTravail" ("ServiceId", "Poste", "Section", "Libelle", "Consigne", "Securite", "Ordre", "Actif")
                SELECT s."Id", e."Poste", e."Section", e."Libelle", e."Consigne", e."Securite", e."Ordre", true
                FROM "EtapesTravail" e JOIN "Services" s ON s."PrestationCle" = 'lavage-interieur'
                WHERE e."ServiceId" = 2 AND e."Section" = 'Intérieur' OR e."ServiceId" = 5 AND e."Section" = 'Préparation';

                INSERT INTO "EtapesTravail" ("ServiceId", "Poste", "Section", "Libelle", "Consigne", "Securite", "Ordre", "Actif")
                SELECT s."Id", e."Poste", e."Section", e."Libelle", e."Consigne", e."Securite", e."Ordre" + CASE e."ServiceId" WHEN 5 THEN 1000 ELSE 0 END, true
                FROM "EtapesTravail" e JOIN "Services" s ON s."PrestationCle" = 'detailing-complet'
                WHERE e."ServiceId" = 6 AND e."Ordre" <= 150 OR e."ServiceId" = 6 AND e."Section" = 'Protection' OR e."ServiceId" = 5;

                INSERT INTO "EtapesTravail" ("ServiceId", "Poste", "Section", "Libelle", "Consigne", "Securite", "Ordre", "Actif")
                SELECT s."Id", e."Poste", e."Section", e."Libelle", e."Consigne", e."Securite", e."Ordre", true
                FROM "EtapesTravail" e JOIN "Services" s ON s."PrestationCle" = 'protection-carrosserie'
                WHERE e."ServiceId" = 6 AND (e."Ordre" <= 160 OR e."Section" = 'Protection');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AbsencesAdmin");

            migrationBuilder.DropTable(
                name: "ComptesRendusMecanique");

            migrationBuilder.DropTable(
                name: "EtapesTravail");

            migrationBuilder.DropTable(
                name: "ExceptionsAtelier");

            migrationBuilder.DropTable(
                name: "LignesTravail");

            migrationBuilder.DropTable(
                name: "RoutinesFaites");

            migrationBuilder.DropTable(
                name: "Signalements");

            migrationBuilder.DropTable(
                name: "TachesRoutine");

            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "routines", "employe" });

            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "routines", "gerant" });

            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "routines", "lavagiste" });

            migrationBuilder.DeleteData(
                table: "DroitsProfils",
                keyColumns: new[] { "Module", "Role" },
                keyValues: new object[] { "routines", "mecanicien" });

            migrationBuilder.DropColumn(
                name: "EtapesObligatoires",
                table: "Reglages");

            migrationBuilder.DropColumn(
                name: "SaufServices",
                table: "PointsControle");

            migrationBuilder.DropColumn(
                name: "AutoControle",
                table: "ControlesQualite");

            migrationBuilder.UpdateData(
                table: "Reglages",
                keyColumn: "Id",
                keyValue: 1,
                column: "ControleQualiteObligatoire",
                value: false);
        }
    }
}
