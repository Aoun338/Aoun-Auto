namespace AounAuto.Domain.Garage;

/// <summary>Réglages du garage (une seule ligne, Id = 1), modifiables par le gérant.</summary>
public class ReglagesGarage
{
    public int Id { get; set; } = 1;
    public string Nom { get; set; } = "";
    public string Adresse { get; set; } = "";

    /// <summary>Faux tant que le gérant n'a pas remplacé le texte de départ « À compléter ».</summary>
    public bool AdresseRenseignee =>
        !string.IsNullOrWhiteSpace(Adresse) && !Adresse.Trim().Equals("À compléter", StringComparison.OrdinalIgnoreCase);

    public string? LienGoogleMaps { get; set; }
    public string? Telephone { get; set; }
    public TimeOnly Ouverture { get; set; }
    public TimeOnly Fermeture { get; set; }
    public DayOfWeek[] JoursFermeture { get; set; } = [];

    /// <summary>Postes pour le lavage (calcul des créneaux).</summary>
    public int PostesLavage { get; set; }

    /// <summary>Postes pour le detailing (calcul des créneaux).</summary>
    public int PostesDetailing { get; set; }

    /// <summary>Postes pour la mécanique (calcul des créneaux).</summary>
    public int PostesMecanique { get; set; }

    public int NombrePostes(TypePoste poste) => poste switch
    {
        TypePoste.Lavage => PostesLavage,
        TypePoste.Detailing => PostesDetailing,
        TypePoste.Mecanique => PostesMecanique,
        _ => throw new ArgumentOutOfRangeException(nameof(poste), poste, "Type de poste inconnu."),
    };

    public decimal TauxTva { get; set; }
    public decimal TauxMainOeuvreHoraire { get; set; }
    public decimal MargePieces { get; set; }

    /// <summary>Délai avant de relancer le gérant sur une demande de RDV non traitée.</summary>
    public int DelaiRelanceMinutes { get; set; }

    /// <summary>Coût estimé d'un message WhatsApp marketing, en dollars (affiché avant l'envoi d'une promo).</summary>
    public decimal CoutMessageMarketingUsd { get; set; }

    /// <summary>Codes de connexion par heure vers des numéros sans compte (protège l'inscription ouverte).</summary>
    public int LimiteCodesNouveauxParHeure { get; set; }

    /// <summary>Vrai : une voiture ne peut être annoncée prête qu'après un contrôle qualité réussi.</summary>
    public bool ControleQualiteObligatoire { get; set; } = true;

    /// <summary>Vrai : une voiture ne part au contrôle qu'avec toutes ses étapes cochées (et son compte rendu, en mécanique).</summary>
    public bool EtapesObligatoires { get; set; } = true;

    /// <summary>
    /// Vrai : au lavage et au detailing, on confirme d'un coup les étapes d'un moment du travail (avant, extérieur, intérieur),
    /// à la pause, au lieu d'un appui par étape. Les étapes de sécurité restent cochées une par une ; la mécanique aussi.
    /// </summary>
    public bool ValiderParBloc { get; set; } = true;

    /// <summary>Quand une voiture passe à « prête », les produits de la fiche de consommation de son service sortent du stock.</summary>
    public bool ConsommationAutomatique { get; set; } = true;

    /// <summary>Vrai : les rappels d'entretien partent seuls le matin. Faux au départ : quelqu'un les envoie depuis la page Relances.</summary>
    public bool RelancesAutomatiques { get; set; }

    /// <summary>Le rappel est proposé ce nombre de jours avant l'échéance.</summary>
    public int RelanceJoursAvant { get; set; } = 14;

    /// <summary>Vrai : le client est prévenu seul, le matin, avant la fin de son contrôle technique ou de son assurance.</summary>
    public bool PapiersAutomatiques { get; set; } = true;

    /// <summary>Ce rappel part ce nombre de jours avant la date.</summary>
    public int PapiersJoursAvant { get; set; } = 15;
}
