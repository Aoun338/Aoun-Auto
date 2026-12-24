namespace AounAuto.UI.Services;

/// <summary>Les trois blocs du formulaire « Nouvelle voiture », dans l'ordre d'affichage.</summary>
public enum SectionVoiture { Client, Vehicule, Prestations }

/// <summary>État d'un bloc, affiché dans son en-tête et dans la barre de progression.</summary>
public enum EtatSection { ACompleter, EnCours, Complete }

/// <summary>Une information à corriger : le champ (pour y aller), son bloc, et le texte montré sous le champ et dans le résumé.</summary>
public sealed record ErreurChamp(string Champ, SectionVoiture Section, string Libelle, string Message);

/// <summary>
/// Saisie du formulaire « Nouvelle voiture » de l'atelier : une seule source d'état pour l'écran,
/// et les mêmes règles que l'API (POST /api/gerant/passages), vérifiées avant l'envoi pour dire tout de suite ce qui manque.
/// L'API reste juge : elle refait toutes ces vérifications.
/// </summary>
public sealed class SaisieNouvelleVoiture
{
    /// <summary>« Autre marque » dans la liste des marques.</summary>
    public const string AutreMarque = "__autre";
    /// <summary>« Autre modèle » / « Autre prestation » dans les listes.</summary>
    public const int Autre = -1;
    /// <summary>30 jours, comme l'API.</summary>
    public const int DureeMaximum = 30 * 24 * 60;

    // Longueurs des colonnes en base : au-delà, l'enregistrement échouait avec une erreur 500.
    public const int ImmatriculationMax = 30, ModeleMax = 100, NomMax = 200, TravauxMax = 500;

    // Identifiants des champs (id HTML du conteneur, pour défiler et donner le focus).
    public const string ChampTelephone = "nv-telephone", ChampNom = "nv-nom", ChampImmatriculation = "nv-immatriculation",
        ChampMarque = "nv-marque", ChampModele = "nv-modele", ChampModeleLibre = "nv-modele-libre",
        ChampPrestation = "nv-prestation", ChampTravaux = "nv-travaux", ChampPoste = "nv-poste",
        ChampDuree = "nv-duree", ChampMontant = "nv-montant",
        ChampControle = "nv-controle", ChampAssurance = "nv-assurance";

    /// <summary>Au-delà, c'est une faute de frappe sur l'année (comme l'API).</summary>
    public const int AnneesPapiersMaximum = 5;

    public static readonly string[] Postes = ["Lavage", "Detailing", "Mecanique"];

    // Client
    public string? Telephone { get; set; }
    public string? Nom { get; set; }
    public bool AccepteOffres { get; set; }

    // Véhicule
    public string? Immatriculation { get; set; }
    public string? Marque { get; set; }
    public int? ModeleId { get; set; }
    public string? ModeleLibre { get; set; }
    public int? CategorieVehiculeId { get; set; }
    public string? Couleur { get; set; }

    /// <summary>Fin du contrôle technique et de l'assurance : le client est prévenu avant.</summary>
    public DateOnly? ControleTechniqueLe { get; set; }
    public DateOnly? AssuranceLe { get; set; }

    /// <summary>Jour de Tunis.</summary>
    public static DateOnly Aujourdhui => DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(1)).DateTime);

    // Prestations
    public int? ServiceId { get; set; }
    public string? TravauxLibres { get; set; }
    public string? Precision { get; set; }
    public string? Poste { get; set; }
    public int? DureeMinutes { get; set; }
    public decimal? MontantTtc { get; set; }

    /// <summary>Vrai quand le montant affiché vient de la grille des tarifs (on peut le remplacer) ; faux s'il a été tapé.</summary>
    public bool MontantDeLaGrille { get; set; }

    /// <summary>« Autre marque », ou « Autre modèle » : le modèle s'écrit à la main et la taille se choisit.</summary>
    public bool ModeleSaisiALaMain => Marque == AutreMarque || ModeleId == Autre;

    public bool MarqueConnue => Marque is not null && Marque != AutreMarque;

    /// <summary>Change la marque : le modèle et la taille dépendaient de l'ancienne, on les retire (rien d'autre ne bouge).</summary>
    public void ChoisirMarque(string? marque)
    {
        if (marque == Marque)
            return;
        Marque = marque;
        ModeleId = null;
        ModeleLibre = null;
        CategorieVehiculeId = null;
    }

    /// <summary>Choisit le modèle ; un modèle de la liste donne sa taille, « Autre modèle » la laisse à choisir.</summary>
    public void ChoisirModele(int? id, IEnumerable<ModeleVehicule> modeles)
    {
        if (id == ModeleId)
            return;
        ModeleId = id;
        // Le texte d'« Autre modèle » reste gardé : revenir sur « Autre modèle » le retrouve.
        CategorieVehiculeId = id is > 0 ? modeles.FirstOrDefault(m => m.Id == id)?.CategorieVehiculeId : null;
    }

    /// <summary>Choisit la prestation : son poste et sa durée remplissent les champs (modifiables ensuite).</summary>
    public void ChoisirPrestation(int? id, IEnumerable<ServiceCatalogue> services)
    {
        // Les travaux écrits à la main et la précision restent gardés : Travaux() prend celui qui correspond au choix.
        ServiceId = id;
        if (id is > 0 && services.FirstOrDefault(s => s.Id == id) is { } service)
        {
            if (Postes.Contains(service.Categorie))
                Poste = service.Categorie;
            if (service.DureeMinutes is > 0)
                DureeMinutes = service.DureeMinutes;
        }
    }

    /// <summary>Le montant tapé à la main n'est plus remplacé par la grille quand on change de voiture ou de prestation.</summary>
    public void SaisirMontant(decimal? montant)
    {
        MontantTtc = montant;
        MontantDeLaGrille = false;
    }

    /// <summary>Texte envoyé comme modèle (« BMW Série 3 », « Dacia Logan »…), ou null.</summary>
    public string? Modele(IEnumerable<ModeleVehicule> modeles)
    {
        if (ModeleId is > 0 && modeles.FirstOrDefault(m => m.Id == ModeleId) is { } connu)
            return $"{connu.Marque} {connu.Modele}";
        if (Marque == AutreMarque)
            return Vide(ModeleLibre) ? null : ModeleLibre!.Trim();
        if (ModeleId == Autre)
            return $"{Marque} {ModeleLibre?.Trim()}".Trim();
        return null;
    }

    /// <summary>Texte des travaux : la prestation (et sa précision), ou les travaux écrits à la main.</summary>
    public string? Travaux(IEnumerable<ServiceCatalogue> services)
    {
        if (ServiceId == Autre)
            return Vide(TravauxLibres) ? null : TravauxLibres!.Trim();
        if (ServiceId is > 0 && services.FirstOrDefault(s => s.Id == ServiceId) is { } service)
            return Vide(Precision) ? service.Nom : $"{service.Nom} · {Precision!.Trim()}";
        return null;
    }

    /// <summary>Même règle que l'API : 8 chiffres tunisiens, avec ou sans +216 / 00216, espaces, points et tirets acceptés.</summary>
    public static bool TelephoneValide(string? saisie)
    {
        if (string.IsNullOrWhiteSpace(saisie))
            return false;
        var nettoye = new string(saisie.Where(c => c is not (' ' or '.' or '-')).ToArray());
        if (nettoye.StartsWith('+'))
            nettoye = nettoye[1..];
        else if (nettoye.StartsWith("00"))
            nettoye = nettoye[2..];
        if (nettoye.Length == 11 && nettoye.StartsWith("216"))
            nettoye = nettoye[3..];
        return nettoye.Length == 8 && nettoye.All(char.IsAsciiDigit);
    }

    /// <summary>
    /// Ce qui manque ou ne va pas, dans l'ordre des champs à l'écran.
    /// Obligatoires (règles de l'API) : téléphone valide, immatriculation, travaux, poste, durée de 1 min à 30 jours.
    /// Cohérence de la voiture : une marque choisie demande son modèle (sinon la marque serait perdue à l'envoi).
    /// </summary>
    public List<ErreurChamp> Valider(IEnumerable<ModeleVehicule> modeles, IEnumerable<ServiceCatalogue> services)
    {
        var erreurs = new List<ErreurChamp>();
        void Ajouter(string champ, SectionVoiture section, string libelle, string message) =>
            erreurs.Add(new ErreurChamp(champ, section, libelle, message));

        if (Vide(Telephone))
            Ajouter(ChampTelephone, SectionVoiture.Client, "Téléphone", "Renseignez le numéro du client.");
        else if (!TelephoneValide(Telephone))
            Ajouter(ChampTelephone, SectionVoiture.Client, "Téléphone", "Numéro tunisien à 8 chiffres, par exemple 53 106 714.");
        if (Nom?.Trim().Length > NomMax)
            Ajouter(ChampNom, SectionVoiture.Client, "Nom", $"{NomMax} caractères au maximum.");

        if (Vide(Immatriculation))
            Ajouter(ChampImmatriculation, SectionVoiture.Vehicule, "Immatriculation", "Renseignez la plaque.");
        else if (Immatriculation!.Trim().Length > ImmatriculationMax)
            Ajouter(ChampImmatriculation, SectionVoiture.Vehicule, "Immatriculation", $"{ImmatriculationMax} caractères au maximum.");

        if (Marque == AutreMarque && Vide(ModeleLibre))
            Ajouter(ChampModeleLibre, SectionVoiture.Vehicule, "Marque et modèle", "Écrivez la marque et le modèle, ou choisissez une marque de la liste.");
        else if (MarqueConnue && ModeleId is null)
            Ajouter(ChampModele, SectionVoiture.Vehicule, "Modèle", "Choisissez le modèle (ou « Autre modèle »).");
        else if (MarqueConnue && ModeleId == Autre && Vide(ModeleLibre))
            Ajouter(ChampModeleLibre, SectionVoiture.Vehicule, "Modèle", "Écrivez le modèle.");
        else if (Modele(modeles)?.Length > ModeleMax)
            Ajouter(ChampModeleLibre, SectionVoiture.Vehicule, "Modèle", $"{ModeleMax} caractères au maximum.");

        void Papier(DateOnly? date, string champ, string libelle)
        {
            if (date < Aujourdhui)
                Ajouter(champ, SectionVoiture.Vehicule, libelle, "Cette date est passée : mettez la prochaine, ou laissez vide.");
            else if (date > Aujourdhui.AddYears(AnneesPapiersMaximum))
                Ajouter(champ, SectionVoiture.Vehicule, libelle, "Vérifiez l'année.");
        }
        Papier(ControleTechniqueLe, ChampControle, "Contrôle technique");
        Papier(AssuranceLe, ChampAssurance, "Assurance");

        if (ServiceId is null)
            Ajouter(ChampPrestation, SectionVoiture.Prestations, "Prestation", "Choisissez une prestation (ou « Autre »).");
        else if (ServiceId == Autre && Vide(TravauxLibres))
            Ajouter(ChampTravaux, SectionVoiture.Prestations, "Travaux à faire", "Décrivez les travaux.");
        else if (Travaux(services)?.Length > TravauxMax)
            Ajouter(ServiceId == Autre ? ChampTravaux : ChampPrestation, SectionVoiture.Prestations, "Travaux", $"{TravauxMax} caractères au maximum.");

        if (Poste is null || !Postes.Contains(Poste))
            Ajouter(ChampPoste, SectionVoiture.Prestations, "Poste", "Choisissez le poste : lavage, detailing ou mécanique.");
        if (DureeMinutes is null)
            Ajouter(ChampDuree, SectionVoiture.Prestations, "Durée", "Indiquez la durée prévue en minutes.");
        else if (DureeMinutes is < 1 or > DureeMaximum)
            Ajouter(ChampDuree, SectionVoiture.Prestations, "Durée", "Entre 1 minute et 30 jours (43 200 min).");

        if (MontantTtc < 0)
            Ajouter(ChampMontant, SectionVoiture.Prestations, "Montant", "Le montant ne peut pas être négatif.");

        return erreurs;
    }

    /// <summary>À compléter (rien de saisi), En cours (commencé, il manque quelque chose) ou Complété (rien ne manque).</summary>
    public EtatSection Etat(SectionVoiture section, IReadOnlyCollection<ErreurChamp> erreurs)
    {
        if (erreurs.All(e => e.Section != section))
            return EtatSection.Complete;
        var commence = section switch
        {
            SectionVoiture.Client => !Vide(Telephone) || !Vide(Nom) || AccepteOffres,
            SectionVoiture.Vehicule => !Vide(Immatriculation) || Marque is not null || Couleur is not null || CategorieVehiculeId is not null,
            _ => ServiceId is not null || Poste is not null || DureeMinutes is not null || MontantTtc is not null,
        };
        return commence ? EtatSection.EnCours : EtatSection.ACompleter;
    }

    /// <summary>Ce qui part à l'API (elle refait toutes les vérifications).</summary>
    public NouveauPassage VersPassage(IEnumerable<ModeleVehicule> modeles, IEnumerable<ServiceCatalogue> services) => new()
    {
        Telephone = Telephone?.Trim() ?? "",
        Nom = Vide(Nom) ? null : Nom!.Trim(),
        Immatriculation = Immatriculation?.Trim() ?? "",
        Modele = Modele(modeles),
        Travaux = Travaux(services) ?? "",
        MontantTtc = MontantTtc,
        Poste = Poste,
        DureeMinutes = DureeMinutes,
        CategorieVehiculeId = CategorieVehiculeId,
        Couleur = Couleur,
        ControleTechniqueLe = ControleTechniqueLe,
        AssuranceLe = AssuranceLe,
        ServiceId = ServiceId is > 0 ? ServiceId : null,
    };

    /// <summary>« 1 h 30 », « 45 min »…</summary>
    public static string? DureeLisible(int? minutes) => minutes switch
    {
        null or < 1 => null,
        < 60 => $"{minutes} min",
        _ when minutes % 60 == 0 => $"{minutes / 60} h",
        _ => $"{minutes / 60} h {minutes % 60:00}",
    };

    private static bool Vide(string? texte) => string.IsNullOrWhiteSpace(texte);
}
