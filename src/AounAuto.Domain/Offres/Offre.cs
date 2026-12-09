using AounAuto.Domain.Garage;

namespace AounAuto.Domain.Offres;

/// <summary>Ce qui fait naître l'avantage.</summary>
public enum TypeDeclencheur
{
    /// <summary>Tous les <see cref="Offre.NombrePassages"/> passages payés au poste, un bon (carte fidélité).</summary>
    CumulPassages = 1,
    /// <summary>Le client n'a encore aucun passage payé à ce poste (calculé à la lecture).</summary>
    PremierPassage = 2,
    /// <summary>Chaque passage payé à ce poste donne le cadeau.</summary>
    ApresPassage = 3,
    /// <summary>Le mois de naissance du client.</summary>
    Anniversaire = 4,
    /// <summary>Tous les clients, entre les dates de l'offre (calculé à la lecture).</summary>
    Campagne = 5,
}

public enum TypeCadeau
{
    /// <summary>Le passage ne coûte rien.</summary>
    PassageOffert = 1,
    /// <summary>Remise en pourcentage sur le montant.</summary>
    Remise = 2,
}

public enum EtatOffre
{
    Brouillon = 1,
    Active = 2,
    EnPause = 3,
    Terminee = 4,
}

/// <summary>Une offre du garage : un déclencheur, un cadeau et des limites, réglés par l'admin.</summary>
public class Offre
{
    public const int NomMaximum = 80;
    public const int DescriptionMaximum = 300;

    public int Id { get; set; }
    public string Nom { get; set; } = "";
    public string? Description { get; set; }
    public EtatOffre Etat { get; set; } = EtatOffre.Brouillon;
    public DateTimeOffset? DebutLe { get; set; }
    public DateTimeOffset? FinLe { get; set; }

    public TypeDeclencheur Declencheur { get; set; }
    public TypePoste? PosteDeclencheur { get; set; }
    public int? NombrePassages { get; set; }

    public TypeCadeau Cadeau { get; set; }
    /// <summary>null : le cadeau vaut pour tous les postes.</summary>
    public TypePoste? PosteCadeau { get; set; }
    /// <summary>Nombre de bons créés à chaque déclenchement (passage offert).</summary>
    public int Quantite { get; set; } = 1;
    public decimal? Pourcentage { get; set; }

    /// <summary>Nombre maximum de clients qui entrent dans l'offre ; null = illimité.</summary>
    public int? MaxClients { get; set; }
    /// <summary>Durée de validité d'un bon ; null = sans fin.</summary>
    public int? ValiditeJours { get; set; }
    public DateTimeOffset CreeLe { get; set; }

    public bool EstEnCours(DateTimeOffset maintenant) =>
        Etat == EtatOffre.Active && (DebutLe is null || DebutLe <= maintenant) && (FinLe is null || FinLe > maintenant);
}

/// <summary>Un client entré dans une offre (compte pour la limite <see cref="Offre.MaxClients"/>).</summary>
public class Participation
{
    public int OffreId { get; set; }
    public Guid ClientId { get; set; }
    public DateTimeOffset InscritLe { get; set; }
}

/// <summary>Une promo ou un message d'anniversaire envoyé à un client (une fois par offre, ou par an pour l'anniversaire).</summary>
public class EnvoiOffre
{
    public long Id { get; set; }
    public int OffreId { get; set; }
    public Guid ClientId { get; set; }
    /// <summary>Année de l'anniversaire ; 0 pour une campagne.</summary>
    public int Annee { get; set; }
    public DateTimeOffset Le { get; set; }
    public string Resultat { get; set; } = "";
}
