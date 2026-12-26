using System.Text;
using AounAuto.Domain.Catalogue;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Travail;

namespace AounAuto.Infrastructure.Donnees;

/// <summary>
/// Méthodes de départ, une par prestation, écrites d'après des guides professionnels (sources : docs/autonomie-atelier.md).
/// Dosages, couples et temps d'action ne sont pas chiffrés : ils viennent du bidon ou du constructeur.
/// Le libellé dit quoi faire ; la consigne (bouton « Aide ») donne l'outil, le geste et le piège.
/// </summary>
internal static class DonneesTravail
{
    private sealed record E(string Section, string Libelle, string? Consigne = null, bool Securite = false);

    private static readonly E Degats = new("Préparation", "Tour de la voiture fait, dégâts comparés à l'état des lieux",
        "Un dégât n'est pas noté ? Arrêtez et signalez-le avant de commencer.", true);

    private static readonly E Ombre = new("Préparation", "Voiture à l'ombre, carrosserie et jantes froides", "Touchez le capot avec la main. Sur une tôle chaude, le produit sèche et tache.");

    private static readonly E Fermee = new("Préparation", "Vitres, portes et coffre bien fermés", "Regardez aussi le toit ouvrant.");

    private static readonly E[] Accueil =
    [
        Degats, Ombre, Fermee,
        new("Préparation", "Matériel prêt : deux seaux, gant propre, brosses à jantes, microfibres propres", "Un seau et des brosses à part pour les roues. Une microfibre tombée par terre ne sert plus."),
    ];

    private static readonly E[] Exterieur =
    [
        new("Extérieur", "Jantes, pneus et passages de roue lavés et rincés", "Une roue à la fois : nettoyant jantes, brosse fine dans les branches et l'intérieur, brosse dure sur le pneu. Ce matériel ne touche jamais la peinture."),
        new("Extérieur", "Voiture rincée au jet, bas de caisse compris", "Faites partir le sable avant de toucher la peinture. Lance à distance des joints, des logos et des éclats de peinture."),
        new("Extérieur", "Insectes et bas de caisse prétraités, mousse posée puis rincée", "La mousse décolle la saleté sans frotter. Suivez le temps du bidon et rincez avant qu'elle sèche."),
        new("Extérieur", "Carrosserie lavée au gant, deux seaux, du toit vers le bas", "Shampoing dans un seau, eau claire dans l'autre. Rincez le gant avant de le recharger. Gestes droits, sans appuyer. Pare-chocs et bas de caisse en dernier."),
        new("Extérieur", "Rinçage complet, sans reste de mousse", "Regardez les joints, les rétroviseurs, les logos, la plaque et la trappe à carburant."),
        new("Extérieur", "Carrosserie séchée tout de suite à la microfibre de séchage", "Du toit vers le bas. Posez et tirez doucement, sans frotter. Une goutte qui sèche laisse une trace de calcaire."),
        new("Extérieur", "Entrées de portes, bord du coffre et trappe à carburant essuyés", "Avec une microfibre à part : ces zones sont grasses et ne doivent pas salir la peinture."),
        new("Extérieur", "Jantes séchées", "Avec une microfibre réservée aux roues."),
        new("Extérieur", "Vitres, rétroviseurs et phares sans trace", "Deux microfibres : une pour nettoyer, une sèche pour finir. Baissez un peu les vitres pour faire le bord du haut."),
    ];

    private static readonly E Objets = new("Intérieur", "Objets du client rangés dans un sac à part", "Rien ne se jette sans demander. Un objet de valeur se signale.");
    private static readonly E Tapis = new("Intérieur", "Tapis sortis, aspirés, lavés s'ils sont en caoutchouc", "Laissez-les sécher suspendus pendant le reste du travail.");
    private static readonly E Aspiration = new("Intérieur", "Habitacle et coffre aspirés, du haut vers le bas", "Soufflez ou brossez d'abord les coutures, les rails et les vide-poches. Avancez puis reculez les sièges. Suceur fin entre les sièges et la console.");
    private static readonly E Plastiques = new("Intérieur", "Tableau de bord, console, aérations et portes nettoyés", "Pinceau souple dans les aérations et autour des boutons. Produit sur la microfibre, jamais sur un écran ou un bouton.");
    private static readonly E Contacts = new("Intérieur", "Volant, levier, poignées et ceintures nettoyés", "Ce sont les zones les plus touchées. Jamais de produit brillant sur le volant, le levier ou les pédales : ça glisse.");
    private static readonly E VitresInterieures = new("Intérieur", "Vitres intérieures et miroir sans trace", "En dernier, pour ne pas les resalir. Au pare-brise, produit sur la microfibre, pas sur la vitre : rien ne doit couler sur le tableau de bord.");
    private static readonly E Remise = new("Intérieur", "Tapis secs remis, objets et siège du client à leur place", "Vérifiez que le tapis du conducteur est bien fixé et ne gêne pas les pédales.");

    private static readonly E[] Interieur = [Objets, Tapis, Aspiration, Plastiques, Contacts, VitresInterieures, Remise];

    private static readonly E[] PreparationInterieur =
    [
        new("Préparation", "Tour de l'intérieur fait : taches, déchirures et brûlures comparées à l'état des lieux", "Un défaut n'est pas noté ? Signalez-le avant de commencer.", true),
        new("Préparation", "Matières repérées : tissu, cuir, alcantara, plastique", "Chaque matière a son produit et sa brosse."),
        new("Préparation", "Produit essayé sur une petite zone cachée", "La couleur ne doit pas partir sur la microfibre blanche.", true),
    ];

    /// <summary>L'eau peut abîmer un siège chauffant ou à airbag : certains constructeurs interdisent de le mouiller, ou la vapeur.</summary>
    private static readonly E SiegesElectriques = new("Préparation", "Sièges chauffants, électriques ou à airbag repérés",
        "Cherchez le bouton de chauffage et l'étiquette « Airbag ». Ces sièges ne se trempent jamais : mousse et microfibre à peine humide seulement. En cas de doute, regardez le carnet de la voiture.", true);

    private static E[] Dans(string section, params E[] etapes) => [.. etapes.Select(e => e with { Section = section })];

    /// <summary>Le début d'un nettoyage intérieur de detailing : la poussière part avant tout produit mouillé.</summary>
    private static readonly E[] Depoussierage =
    [
        .. Dans("Dépoussiérage", Objets, Tapis),
        new("Dépoussiérage", "Poussière sortie des recoins : aérations, coutures, rails, dessous des sièges", "Air comprimé et pinceau, portes ouvertes, du haut vers le bas."),
        new("Dépoussiérage", "Sièges, moquettes et coffre aspirés à fond", "Poils d'animaux : brosse en caoutchouc avant l'aspirateur. Un reste de sable mouillé devient de la boue."),
    ];

    private static readonly E Ciel = new("Nettoyage", "Ciel de toit et pare-soleil essuyés à peine humides", "Microfibre bien essorée, sans frotter. Trop d'eau décolle le tissu, et il faut alors le remplacer.");

    private static readonly E[] NettoyageProfond =
    [
        Ciel,
        new("Nettoyage", "Tableau de bord, console, portes et aérations brossés puis essuyés", "Produit sur la brosse souple ou la microfibre. Essuyez tout de suite. Jamais de produit direct sur un écran."),
        new("Nettoyage", "Volant, levier, pédales, poignées et ceintures dégraissés", "Pas de produit brillant dessus : ça glisse."),
        new("Nettoyage", "Taches traitées une par une", "Tamponnez du bord vers le centre, sans frotter fort. Finissez sur tout le panneau du siège, sinon il reste une auréole."),
        new("Nettoyage", "Cuir nettoyé à la brosse douce, puis nourri (s'il y en a)", "Produit pour cuir, sur la brosse, jamais dans les petits trous du cuir perforé. Essuyez, laissez sécher, puis crème en couche fine."),
        new("Nettoyage", "Alcantara nettoyé à la microfibre à peine humide (s'il y en a)", "Jamais de crème pour cuir ni de brosse dure."),
        new("Nettoyage", "Entrées de portes et seuils dégraissés"),
    ];

    private static readonly E[] Shampoing =
    [
        new("Shampoing", "Produit posé sur moquettes, tapis et sièges en tissu, puis brossé", "Un quart de la voiture à la fois, pour qu'il ne sèche pas. Brosse souple sur les sièges, plus dure sur la moquette."),
        new("Shampoing", "Saleté extraite à l'injecteur-extracteur, jusqu'à une eau claire", "Une passe avec l'eau, deux passes d'aspiration seule. Les sièges chauffants ou à airbag se font à la mousse, sans injecter d'eau."),
        new("Shampoing", "Tissu lissé dans le même sens, aucune auréole", "Vérifiez avec une lampe, sur toute la surface du siège."),
    ];

    private static readonly E[] FinInterieur =
    [
        new("Finitions", "Plastiques protégés, aspect mat et non gras", "Couche fine sur la microfibre. Jamais sur le volant, le levier ni les pédales."),
        .. Dans("Finitions", VitresInterieures),
        new("Finitions", "Habitacle sec au toucher et sans odeur", "Portes ouvertes ou ventilation vers les pieds. Appuyez une microfibre sèche sur la moquette : elle doit rester sèche. L'humidité enfermée sent mauvais.", true),
        new("Finitions", "Dernier passage d'aspirateur, sièges avancés puis reculés"),
        .. Dans("Finitions", Remise),
    ];

    private static readonly E[] Decontamination =
    [
        new("Décontamination", "Anti-ferreux posé, laissé agir puis bien rincé", "Gants et lieu aéré. Il devient violet au contact du fer, c'est normal. Il ne doit jamais sécher."),
        new("Décontamination", "Goudron et colle retirés, zone relavée", "Regardez les bas de caisse et derrière les roues. Le solvant abîme la gomme : lavez avant l'étape suivante."),
        new("Décontamination", "Gomme (clay) passée panneau par panneau, toujours avec lubrifiant", "Gestes droits, sans appuyer, jusqu'à ce que la peinture soit lisse. Repliez la gomme souvent. Tombée par terre, elle se jette."),
        new("Décontamination", "Voiture relavée, rincée et séchée, joints compris", "Une goutte cachée dans un joint coulera pendant la suite."),
    ];

    private static readonly E[] AvantPolissage =
    [
        new("Avant de polir", "Peinture inspectée à la lampe, défauts notés", "Lampe de côté, garage sombre. Repérez les panneaux repeints."),
        new("Avant de polir", "Épaisseur de peinture mesurée sur chaque panneau", "Plusieurs points par panneau. Valeur trop basse ou très différente d'un panneau à l'autre : ne polissez pas, signalez-le.", true),
        new("Avant de polir", "Joints, plastiques, logos et arêtes protégés au ruban", "Le polish blanchit les plastiques, et la peinture est plus fine sur les arêtes."),
        new("Avant de polir", "Essai fait sur un carré d'environ 60 × 60 cm, résultat vérifié à la lampe", "Commencez par le pad et le produit les plus doux. S'il reste des défauts, montez d'un cran. Gardez ensuite le même réglage.", true),
    ];

    private const string GestePolissage = "Carrés d'environ 60 × 60 cm, passages croisés et lents. Pad bien à plat, posé avant d'allumer, toujours en mouvement ; éteignez avant de le lever. Nettoyez le pad après chaque carré ; changez-le s'il chauffe ou s'encrasse.";
    private static readonly E Temperature = new("Polissage", "Peinture jamais brûlante au toucher, arêtes évitées", "Trop de pression chauffe le vernis et le perce. Laissez refroidir ou changez de pad.", true);
    private static readonly E Degraissage = new("Protection", "Peinture dégraissée panneau par panneau", "Alcool isopropylique ou produit de préparation, microfibre propre. Sinon la protection tient mal et les huiles du polish cachent les défauts.");

    private static readonly E[] ProtectionCire =
    [
        new("Protection", "Cire ou protection posée en couche fine sur toute la peinture", "Un panneau à la fois, à l'ombre. Une couche épaisse ne protège pas mieux. Évitez les plastiques et les joints : elle laisse du blanc."),
        new("Protection", "Protection essuyée à la microfibre propre, sans trace", "Attendez le voile, suivez le temps du produit. Regardez de côté, à la lampe."),
    ];

    private static readonly E Eau = new("Remise", "Durée sans eau ni lavage expliquée au comptoir pour le client", "La durée est écrite sur le produit posé.");

    private static readonly E[] FinExterieur =
    [
        new("Finitions", "Rubans retirés, restes de produit enlevés des joints et des logos", "Pinceau souple et microfibre."),
        new("Finitions", "Plastiques extérieurs traités de façon égale"),
        new("Finitions", "Pneus traités et essuyés, rien sur la bande de roulement ni sur les disques", "Produit sur l'éponge, pas pulvérisé vers la roue. Laissez pénétrer, puis essuyez le surplus : il éclabousserait la carrosserie. Sur la bande de roulement ou un disque, c'est dangereux.", true),
        new("Finitions", "Vitres et entrées de portes reprises"),
        new("Finitions", "Tour final à la lampe : ni hologramme, ni trace, ni oubli"),
    ];

    private static readonly E[] Ceramique =
    [
        new("Avant la pose", "Peinture inspectée à la lampe, micro-rayures traitées avant la pose", "La céramique enferme les défauts dessous. S'il faut polir : mesurez l'épaisseur et faites un essai d'abord. Travail non prévu ? Signalez-le."),
        new("Avant la pose", "Plastiques, joints et vitres protégés au ruban si le produit ne va que sur la peinture"),
        new("Avant la pose", "Lieu propre et sec, sans soleil ni poussière, température dans les limites du produit", "Souvent entre 10 et 30 °C. Hors limites, on ne pose pas.", true),
        new("Avant la pose", "Peinture dégraissée panneau par panneau, plus touchée à main nue", "Produit de préparation et microfibre propre. C'est la première cause de céramique qui ne tient pas."),
        new("Avant la pose", "Gants, masque et lunettes mis, lieu aéré", null, true),
        new("Pose", "Céramique posée par petites zones, en passages croisés", "Quelques gouttes sur l'applicateur. Zones d'environ 60 × 60 cm, toit d'abord, bas de caisse en dernier. Aucun trou entre deux zones."),
        new("Pose", "Chaque zone essuyée au bon moment, sans surépaisseur", "Attendez le voile arc-en-ciel, suivez le temps du produit : la chaleur le raccourcit. Trop tard, le produit durcit et il faut polir."),
        new("Pose", "Chaque panneau vérifié à la lampe avant de passer au suivant", "Une zone plus sombre ou grasse = surépaisseur : essuyez tout de suite."),
        new("Pose", "Applicateurs et microfibres changés régulièrement, puis jetés", "Le produit y durcit et raye la peinture. Changez de microfibre tous les 2 ou 3 panneaux."),
        new("Pose", "Deuxième couche posée si le produit la demande", "Attendez le délai écrit sur le produit."),
        new("Remise", "Rubans retirés, tour final à la lampe"),
        new("Remise", "Plastiques extérieurs et pneus nets"),
        new("Remise", "Voiture gardée à l'abri de l'eau pendant le séchage", "Souvent 24 à 48 heures. Le temps exact est écrit sur le produit.", true),
        new("Remise", "Consignes données au comptoir pour le client", "Pas de lavage pendant la durée écrite sur le produit, puis shampoing neutre, sans rouleaux."),
    ];

    private static readonly E[] Phares =
    [
        new("Préparation", "État des deux phares vérifié : fissure, eau ou buée à l'intérieur", "Un phare fissuré ou avec de l'eau dedans ne se rénove pas : signalez-le. Un voile à l'intérieur ne partira pas non plus.", true),
        new("Préparation", "Phares lavés, dégraissés et séchés, à l'ombre"),
        new("Préparation", "Peinture et joints autour protégés au ruban", "Deux épaisseurs. Le papier abrasif raye la peinture en une seconde.", true),
        new("Rénovation", "Ponçage du grain le plus gros au plus fin, sans sauter de grain", "Phare très jaune : souvent 800, 1000, puis 3000. Commencez plus fin si le voile est léger. Le jaune doit avoir disparu avant de changer de grain."),
        new("Rénovation", "Surface gardée mouillée, rincée entre deux grains", "Croisez le sens à chaque grain : les rayures d'avant doivent toutes disparaître. Le phare reste blanc et mat, c'est normal."),
        new("Rénovation", "Phares polis jusqu'à transparence, même aspect des deux côtés", "Petite machine, vitesse basse : le plastique fond s'il chauffe."),
        new("Protection", "Phares dégraissés et bien secs, bords compris", "Alcool isopropylique. Une goutte cachée dans le bord gâche le vernis."),
        new("Protection", "Protection anti-UV posée sur les deux phares", "Passages réguliers, sans revenir dessus. Sans elle, le phare rejaunit vite.", true),
        new("Protection", "Temps de séchage respecté, sans toucher ni mouiller", "La durée est écrite sur le produit, souvent plusieurs heures."),
        new("Finitions", "Rubans retirés, peinture autour sans rayure"),
        new("Finitions", "Feux allumés et vérifiés des deux côtés"),
    ];

    /// <summary>Pose d'un film teinté, d'après les fiches de pose des fabricants (sources : docs/vitres-teintees-et-etapes-client.md).</summary>
    private static readonly E[] Vitres =
    [
        Degats,
        new("Préparation", "Vitres à teinter et teinte relues sur la demande, conformes à la règle en vigueur", "Pare-brise et vitres avant : aucun film sans l'accord du responsable.", true),
        new("Préparation", "Vitres contrôlées : rayures, éclats, ancien film, fils de dégivrage", "Le film ne cache pas un défaut du verre : signalez-le avant de commencer."),
        new("Préparation", "Lieu fermé, propre et bien éclairé", "Une poussière sous le film se voit toujours. Pas de courant d'air ni de ponçage à côté."),
        new("Préparation", "Garnitures, boutons de portes et plage arrière protégés de l'eau", "Film plastique et serviettes. L'eau savonneuse abîme les commandes de vitres et les haut-parleurs.", true),
        new("Nettoyage", "Joints et bord haut des vitres brossés puis rincés", "Baissez la vitre pour nettoyer le bord, puis remontez-la. C'est de là que vient la poussière."),
        new("Nettoyage", "Face intérieure nettoyée deux fois, à l'eau savonneuse et à la raclette", "Sur la lunette, jamais de lame : elle coupe les fils de dégivrage. Éponge non abrasive seulement."),
        new("Découpe", "Film découpé un peu plus grand, sur la face extérieure de la vitre", "Vitre mouillée, lame neuve. Marquez le contour et ne coupez pas en appuyant sur le verre : il se raye."),
        new("Découpe", "Film mis en forme à l'air chaud sur les vitres bombées", "Pistolet toujours en mouvement, pas trop près : le film brûle et un verre trop chaud casse. Chassez les plis du centre vers les bords."),
        new("Découpe", "Contour ajusté à la vitre, coins arrondis"),
        new("Pose", "Vitre et film bien mouillés, film posé sur la face intérieure", "Tant que tout est mouillé, le film glisse et se place. Alignez d'abord le bord du haut."),
        new("Pose", "Eau chassée du centre vers les bords", "Raclette avec feutre, gestes réguliers qui se chevauchent."),
        new("Pose", "Bords repris avec un papier absorbant autour de la raclette", "L'eau qui reste au bord décolle le film."),
        new("Pose", "Chaque vitre vérifiée à la lampe : ni bulle, ni pli, ni poussière", "Un léger voile d'humidité est normal et part en séchant. Un pli ou une poussière ne part pas : refaites la vitre."),
        new("Remise", "Protections retirées, garnitures et sièges secs"),
        new("Remise", "Commandes des vitres teintées marquées « Ne pas baisser »", "Un ruban sur chaque bouton suffit."),
        new("Remise", "Consignes données au comptoir pour le client", "Ne pas baisser ni nettoyer les vitres pendant la durée écrite par le fabricant du film : souvent de 3 jours à 2 semaines. Ensuite, pas de produit à l'ammoniaque ni d'éponge abrasive.", true),
    ];

    private static readonly E[] Vapeur =
    [
        Degats with { Libelle = PreparationInterieur[0].Libelle, Consigne = PreparationInterieur[0].Consigne },
        PreparationInterieur[1],
        SiegesElectriques with { Consigne = "Cherchez le bouton de chauffage et l'étiquette « Airbag ». Pas de vapeur dessus : l'eau peut abîmer le circuit, et des constructeurs l'interdisent. Microfibre à peine humide seulement." },
        new("Préparation", "Vapeur essayée sur une petite zone cachée", "Surtout sur le cuir et l'alcantara. La matière ne doit ni changer de couleur, ni gondoler.", true),
        new("Préparation", "Nettoyeur vapeur chaud, première eau purgée dans un chiffon", "Une buse froide crache de l'eau. Ne dirigez jamais la vapeur vers une personne : elle brûle.", true),
        .. Depoussierage,
        new("Vapeur", "Aérations, boutons, rails et recoins passés à la buse fine", "Petits coups courts, microfibre juste derrière. Jamais sur un écran, une prise, un calculateur ou un airbag."),
        new("Vapeur", "Tableau de bord, console et portes passés, essuyés aussitôt", "Buse couverte d'une microfibre. La saleté décollée se redépose si on n'essuie pas."),
        new("Vapeur", "Sièges en tissu et moquettes passés sans s'arrêter", "Lignes qui se chevauchent un peu, microfibre à chaque passe. S'arrêter détrempe le tissu."),
        new("Vapeur", "Cuir passé vite, buse couverte, puis nourri (s'il y en a)", "Trop de chaleur le dessèche. Finissez par une crème pour cuir."),
        new("Vapeur", "Ciel de toit : taches seulement, sans jamais s'arrêter", "La chaleur ramollit la colle : le tissu se décolle et pend. En cas de doute, microfibre à peine humide."),
        new("Vapeur", "Volant, levier, poignées et ceintures passés et essuyés"),
        new("Vapeur", "Deuxième aspiration, pour la saleté décollée"),
        .. FinInterieur.Skip(1),
    ];

    private static readonly E[] Cire =
    [
        new("Finitions", "Cire posée en couche fine, panneau par panneau, puis essuyée", "À l'ombre, sur peinture sèche et froide. Attendez le voile avant d'essuyer. Évitez les plastiques : elle laisse du blanc."),
        FinExterieur[1], FinExterieur[2],
        new("Finitions", "Tour final : ni trace de cire, ni goutte, ni oubli", "Regardez les joints, les logos et les poignées."),
    ];

    private static readonly E[] DebutMecanique =
    [
        new("Avant de commencer", "Travaux demandés relus, historique de la voiture consulté", "Regardez ce qui a été fait et conseillé la dernière fois."),
        new("Avant de commencer", "Tour de la voiture fait, dégâts et voyants comparés à l'état des lieux", "Un voyant ou un dégât n'est pas noté ? Signalez-le avant de commencer.", true),
        new("Avant de commencer", "Kilométrage relevé au compteur"),
        new("Avant de commencer", "Protections posées : siège, volant, tapis, ailes"),
    ];

    private static readonly E[] Levage =
    [
        new("Sécurité", "Voiture levée aux points prévus par le constructeur, stable et calée", "Jamais sous une voiture tenue seulement par un cric.", true),
    ];

    private static readonly E[] FinMecanique =
    [
        new("Fin", "Outils et chiffons comptés et rangés, rien d'oublié dans la voiture", null, true),
        new("Fin", "Protections retirées, volant et poignées propres"),
        new("Fin", "Compte rendu rempli : kilométrage, travaux, pièces, prochain entretien"),
    ];

    private static readonly E[] Diagnostic =
    [
        .. DebutMecanique,
        new("Écouter et constater", "Panne expliquée par le client notée : quand, à froid ou à chaud, bruit, voyant", "Demandez aussi les réparations récentes. Il manque une réponse ? Le comptoir rappelle le client."),
        new("Écouter et constater", "Panne reproduite ou constatée", "Essai sur route seulement si freins, direction et pneus sont sûrs."),
        new("Contrôles de base", "Tour visuel : fuites, faisceaux, durites, courroies, traces d'eau"),
        new("Contrôles de base", "Niveaux contrôlés : quantité et aspect", "Refroidissement : moteur froid seulement, le bouchon chaud brûle."),
        new("Contrôles de base", "Batterie, bornes et charge contrôlées", "Une batterie faible crée de faux codes défaut."),
        new("Contrôles de base", "Pneus, freins et éclairage regardés", "Un danger se signale tout de suite.", true),
        new("Recherche", "Tous les calculateurs lus, codes notés avant tout effacement", "Notez aussi les conditions de la panne enregistrées avec le code."),
        new("Recherche", "Informations du constructeur consultées pour ces codes et ce symptôme"),
        new("Recherche", "Cause confirmée par une mesure ou un essai", "Un code défaut donne une piste, pas la pièce à changer."),
        new("Conclusion", "Constat et travaux conseillés notés, du plus urgent au moins urgent", "Aucune pièce n'est posée avant l'accord du client."),
        .. FinMecanique,
    ];

    private static readonly E[] Vidange =
    [
        .. DebutMecanique,
        new("Préparation", "Huile vérifiée : viscosité et norme demandées pour ce moteur", "Regardez le carnet ou la base technique, jamais au hasard.", true),
        new("Préparation", "Filtre neuf comparé à l'ancien ou à la référence"),
        new("Préparation", "Niveau et état de l'ancienne huile notés, fuites cherchées"),
        .. Levage,
        new("Vidange", "Huile vidangée et récupérée dans le bac"),
        new("Vidange", "Ancien joint du filtre bien parti, portée nettoyée", "Deux joints l'un sur l'autre = fuite assurée.", true),
        new("Vidange", "Filtre neuf posé, joint huilé, serré comme demandé"),
        new("Vidange", "Joint du bouchon neuf, bouchon serré au couple constructeur", "À la clé dynamométrique.", true),
        new("Vidange", "Huile neuve versée, bouchon de remplissage refermé", "Mettez un peu moins que la quantité prévue, puis complétez à la jauge.", true),
        new("Vidange", "Filtres à air et habitacle changés s'ils sont prévus"),
        new("Vérification", "Moteur démarré : voyant d'huile éteint, aucune fuite dessous", null, true),
        new("Vérification", "Moteur arrêté, attente, puis niveau d'huile entre mini et maxi", null, true),
        new("Vérification", "Autres niveaux contrôlés : refroidissement, frein, lave-glace"),
        new("Vérification", "Compteur d'entretien remis à zéro, étiquette de prochaine vidange posée"),
        new("Vérification", "Huile usée et filtre mis dans leurs bacs de récupération"),
        .. FinMecanique,
    ];

    private static readonly E[] Plaquettes =
    [
        .. DebutMecanique,
        new("Préparation", "Plaquettes neuves comparées aux anciennes : forme, témoin d'usure, sens"),
        new("Préparation", "Niveau du liquide de frein regardé avant de repousser les pistons", "Le niveau monte quand on repousse les pistons : évitez le débordement."),
        .. Levage,
        new("Démontage", "Un seul côté démonté à la fois", "L'autre côté sert de modèle."),
        new("Démontage", "Étrier suspendu, jamais pendu à son flexible", null, true),
        new("Démontage", "Disques contrôlés : épaisseur, fissures, rayures", "Sous la cote minimale gravée sur le disque, ou fissuré : signalez-le, on ne remonte pas.", true),
        new("Démontage", "Pistons, soufflets et flexibles contrôlés, aucune fuite", null, true),
        new("Remontage", "Support et guides nettoyés, guides graissés avec la bonne graisse"),
        new("Remontage", "Plaquettes posées des deux côtés de l'essieu, garniture côté disque, sans graisse dessus", null, true),
        new("Remontage", "Vis d'étrier serrées au couple constructeur", "À la clé dynamométrique.", true),
        new("Remontage", "Roues serrées en étoile au couple constructeur, voiture au sol", null, true),
        new("Vérification", "Pédale pompée jusqu'à ce qu'elle soit dure, avant de déplacer la voiture", "Au premier appui, la pédale peut aller au plancher.", true),
        new("Vérification", "Niveau du liquide de frein correct, feux stop allumés", null, true),
        new("Vérification", "Essai à faible vitesse, puis sur route : freinage droit, sans bruit", null, true),
        new("Vérification", "Rodage expliqué au comptoir pour le client", "Freinages doux pendant environ 200 km, sauf consigne du fabricant."),
        .. FinMecanique,
    ];

    private static readonly E[] MecaniqueGenerale =
    [
        .. DebutMecanique,
        new("Travail", "Pièces neuves comparées aux anciennes"),
        new("Sécurité", "Voiture levée aux points prévus et calée (si elle a été levée)", "Jamais sous une voiture tenue seulement par un cric."),
        new("Travail", "Travaux faits selon la méthode du constructeur"),
        new("Travail", "Serrages importants faits à la clé dynamométrique"),
        new("Vérification", "Roues serrées au couple (si elles ont été démontées)"),
        new("Vérification", "Aucune fuite, aucun voyant, moteur tournant", null, true),
        new("Vérification", "Essai fait, panne du client disparue"),
        .. FinMecanique,
    ];

    /// <summary>Méthode des vitres teintées, posée par sa propre migration (la prestation est arrivée après les autres).</summary>
    public static string InsertionVitresTeintees() => Insertion([(null, Prestations.VitresTeintees, TypePoste.Detailing, Vitres)]);

    /// <summary>Une méthode vise un service par son numéro, ou par sa clé quand le numéro dépend de la base ; ni l'un ni l'autre : méthode générale du poste.</summary>
    private static readonly (int? Service, string? Cle, TypePoste Poste, E[] Etapes)[] Methodes =
    [
        (1, null, TypePoste.Lavage, [.. Accueil, .. Exterieur]),
        (2, null, TypePoste.Lavage, [.. Accueil, .. Exterieur, .. Interieur]),
        (3, null, TypePoste.Lavage, [.. Accueil, .. Exterieur, .. Interieur, .. Cire]),
        (null, Prestations.LavageInterieur, TypePoste.Lavage, [.. PreparationInterieur, .. Interieur]),
        (4, null, TypePoste.Detailing, [.. PreparationInterieur, SiegesElectriques, .. Depoussierage, .. NettoyageProfond, .. FinInterieur]),
        (5, null, TypePoste.Detailing, [.. PreparationInterieur, SiegesElectriques, .. Depoussierage, .. NettoyageProfond, .. Shampoing, .. FinInterieur]),
        (null, Prestations.NettoyageVapeur, TypePoste.Detailing, Vapeur),
        (6, null, TypePoste.Detailing, [.. Accueil, .. Exterieur, .. Decontamination, .. AvantPolissage,
            new("Polissage", "Polissage en une étape, panneau par panneau", GestePolissage), Temperature,
            new("Polissage", "Chaque panneau essuyé et vérifié à la lampe avant le suivant"),
            Degraissage, .. ProtectionCire, .. FinExterieur, Eau]),
        (7, null, TypePoste.Detailing, [.. Accueil, .. Exterieur, .. Decontamination, .. AvantPolissage,
            new("Polissage", "Correction panneau par panneau (pad et produit de coupe)", GestePolissage), Temperature,
            new("Polissage", "Chaque panneau dégraissé et vérifié à la lampe avant la finition", "Le produit de coupe cache des rayures : on ne les voit qu'une fois la peinture dégraissée."),
            new("Polissage", "Épaisseur de peinture remesurée sur les zones corrigées", "Trop peu de vernis restant : arrêtez-vous et signalez-le.", true),
            new("Polissage", "Finition panneau par panneau (pad doux et produit de finition)", "Pads et microfibres propres, jamais ceux de la coupe. Elle enlève le voile et les hologrammes."),
            Degraissage, .. ProtectionCire, .. FinExterieur, Eau]),
        (null, Prestations.DetailingComplet, TypePoste.Detailing, [.. Accueil, .. PreparationInterieur, SiegesElectriques, .. Exterieur, .. Decontamination,
            .. Depoussierage, .. NettoyageProfond, .. Shampoing, Degraissage, .. ProtectionCire, .. FinExterieur[1..4], .. FinInterieur,
            new("Finitions", "Tour final dehors et dedans : ni trace, ni oubli"), Eau]),
        (null, Prestations.ProtectionCarrosserie, TypePoste.Detailing, [.. Accueil, .. Exterieur, .. Decontamination, .. Ceramique]),
        (null, Prestations.RenovationPhares, TypePoste.Detailing, Phares),
        (8, null, TypePoste.Mecanique, Diagnostic),
        (9, null, TypePoste.Mecanique, Vidange),
        (10, null, TypePoste.Mecanique, Plaquettes),
        (null, null, TypePoste.Lavage, [.. Accueil, .. Exterieur]),
        (null, null, TypePoste.Detailing,
        [
            Degats, PreparationInterieur[1], PreparationInterieur[2],
            new("Travail", "Zone nettoyée avant tout traitement"),
            new("Travail", "Prestation faite selon la fiche du produit", "Dosage, temps de pose et protections : ceux du fabricant."),
            new("Finitions", "Résidus et rubans retirés"),
            new("Finitions", "Résultat vérifié à la lampe, comparé à la demande du client"),
        ]),
        (null, null, TypePoste.Mecanique, MecaniqueGenerale),
    ];

    /// <summary>
    /// SQL d'insertion des méthodes, joué une seule fois par la migration MethodesProfessionnelles. Elles ne passent pas par HasData :
    /// plusieurs services n'ont pas de numéro fixe, et l'admin modifie ensuite ses listes sans qu'une migration les écrase.
    /// </summary>
    public static string InsertionEtapes() => Insertion(Methodes);

    private static string Insertion(IEnumerable<(int? Service, string? Cle, TypePoste Poste, E[] Etapes)> methodes)
    {
        var sql = new StringBuilder();
        foreach (var (service, cle, poste, etapes) in methodes)
        {
            var (id, source) = (service, cle) switch
            {
                ({ } n, _) => ("s.\"Id\"", $"FROM \"Services\" s WHERE s.\"Id\" = {n}"),
                (_, { } c) => ("s.\"Id\"", $"FROM \"Services\" s WHERE s.\"PrestationCle\" = {Texte(c)}"),
                _ => ("NULL::integer", ""),
            };
            for (var i = 0; i < etapes.Length; i++)
            {
                var e = etapes[i];
                sql.AppendLine($"""
                    INSERT INTO "EtapesTravail" ("ServiceId", "Poste", "Section", "Libelle", "Consigne", "Securite", "Ordre", "Actif")
                    SELECT {id}, '{poste}', {Texte(e.Section)}, {Texte(e.Libelle)}, {Texte(e.Consigne)}, {(e.Securite ? "true" : "false")}, {(i + 1) * 10}, true {source};
                    """);
            }
        }
        return sql.ToString();
    }

    private static string Texte(string? valeur) => valeur is null ? "NULL" : $"'{valeur.Replace("'", "''")}'";

    public static readonly object[] Routines =
    [
        Tache(1, MomentRoutine.Ouverture, "Garage ouvert, alarme coupée, éclairage allumé"),
        Tache(2, MomentRoutine.Ouverture, "Équipe présente ; un absent est noté et son poste réorganisé"),
        Tache(3, MomentRoutine.Ouverture, "Rendez-vous et voitures du jour lus avec l'équipe"),
        Tache(4, MomentRoutine.Ouverture, "Eau, compresseur, nettoyeur haute pression et aspirateur essayés"),
        Tache(5, MomentRoutine.Ouverture, "Pont ou cric contrôlé, sol sec et dégagé"),
        Tache(6, MomentRoutine.Ouverture, "Produits et microfibres propres prêts, manques notés"),
        Tache(7, MomentRoutine.Ouverture, "Fond de caisse compté"),
        Tache(8, MomentRoutine.Fermeture, "Aucune voiture oubliée : prête, payée, ou client prévenu qu'elle reste"),
        Tache(9, MomentRoutine.Fermeture, "Clés des voitures qui restent rangées sous clé"),
        Tache(10, MomentRoutine.Fermeture, "Messages et demandes de rendez-vous traités"),
        Tache(11, MomentRoutine.Fermeture, "Caisse comptée et fermée dans l'appli"),
        Tache(12, MomentRoutine.Fermeture, "Microfibres au lavage, postes rangés, sol nettoyé"),
        Tache(13, MomentRoutine.Fermeture, "Huiles usées et déchets dans leurs bacs"),
        Tache(14, MomentRoutine.Fermeture, "Eau, compresseur et machines coupés"),
        Tache(15, MomentRoutine.Fermeture, "Portes fermées, alarme mise"),
    ];

    private static object Tache(int id, MomentRoutine moment, string libelle) => new { Id = id, Moment = moment, Libelle = libelle, Ordre = id * 10, Actif = true };
}
