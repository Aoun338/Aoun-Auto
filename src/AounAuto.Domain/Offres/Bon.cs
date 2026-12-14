namespace AounAuto.Domain.Offres;

/// <summary>Un avantage individuel d'un client. Un bon utilisé reste comme trace (aussi pour une campagne ou un premier passage).</summary>
public class Bon
{
    public Guid Id { get; set; }
    public int OffreId { get; set; }
    public Offre Offre { get; set; } = null!;
    public Guid ClientId { get; set; }
    public DateTimeOffset CreeLe { get; set; }
    public DateTimeOffset? ExpireLe { get; set; }

    /// <summary>Passage payé qui a fait naître le bon (retiré si ce paiement est annulé ou corrigé).</summary>
    public Guid? PassageOrigineId { get; set; }
    public Guid? PassageUtiliseId { get; set; }
    public DateTimeOffset? UtiliseLe { get; set; }

    /// <summary>Année du bon d'anniversaire (un seul par an).</summary>
    public int? AnneeAnniversaire { get; set; }

    public bool EstDisponible(DateTimeOffset maintenant) => UtiliseLe is null && (ExpireLe is null || ExpireLe > maintenant);
}
