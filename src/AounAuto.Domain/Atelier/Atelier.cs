using AounAuto.Domain.Messagerie;

namespace AounAuto.Domain.Atelier;

/// <summary>Voiture d'un client, reconnue par son immatriculation.</summary>
public class Vehicule
{
    public Guid Id { get; set; }
    public Guid ClientId { get; set; }
    public Client Client { get; set; } = null!;
    public string Immatriculation { get; set; } = "";
    public string? Modele { get; set; }
}

public enum EtapePassage
{
    Recue = 1,
    EnCours = 2,
    Prete = 3,
    Payee = 4,
}

/// <summary>Une visite d'une voiture au garage, de la réception au paiement.</summary>
public class Passage
{
    public Guid Id { get; set; }
    public Guid ClientId { get; set; }
    public Client Client { get; set; } = null!;
    public Guid VehiculeId { get; set; }
    public Vehicule Vehicule { get; set; } = null!;
    public string Travaux { get; set; } = "";
    public EtapePassage Etape { get; set; } = EtapePassage.Recue;
    public decimal? MontantTtc { get; set; }
    public DateTimeOffset RecueLe { get; set; }
    public DateTimeOffset? PreteLe { get; set; }
    public DateTimeOffset? PayeeLe { get; set; }
}

public static class EtapesFrancais
{
    public static string Nom(EtapePassage etape) => etape switch
    {
        EtapePassage.Recue => "reçue",
        EtapePassage.EnCours => "en cours",
        EtapePassage.Prete => "prête",
        EtapePassage.Payee => "payée",
        _ => etape.ToString(),
    };
}
