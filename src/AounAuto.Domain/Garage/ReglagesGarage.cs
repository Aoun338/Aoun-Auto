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

    /// <summary>
    /// Le propriétaire a confirmé le taux horaire et la marge pour les devis. Null : ce sont encore des valeurs de départ,
    /// les devis ne les proposent pas.
    /// </summary>
    public DateTimeOffset? TarifsDevisConfirmesLe { get; set; }

    /// <summary>Délai avant de relancer le gérant sur une demande de RDV non traitée.</summary>
    public int DelaiRelanceMinutes { get; set; }

    /// <summary>Coût estimé d'un message WhatsApp marketing, en dollars (affiché avant l'envoi d'une promo).</summary>
    public decimal CoutMessageMarketingUsd { get; set; }

    /// <summary>Codes de connexion par heure vers des numéros sans compte (protège l'inscription ouverte).</summary>
    public int LimiteCodesNouveauxParHeure { get; set; }

    /// <summary>Vrai : une voiture ne peut être annoncée prête qu'après un contrôle qualité réussi.</summary>
    public bool ControleQualiteObligatoire { get; set; }

    /// <summary>Quand une voiture passe à « prête », les produits de la fiche de consommation de son service sortent du stock.</summary>
    public bool ConsommationAutomatique { get; set; } = true;
}
