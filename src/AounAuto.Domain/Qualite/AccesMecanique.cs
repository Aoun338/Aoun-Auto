namespace AounAuto.Domain.Qualite;

public enum StatutAcces
{
    EnAttente = 1,
    Acceptee = 2,
    Refusee = 3,
    /// <summary>Accordée puis retirée par le gérant dans la journée.</summary>
    Retiree = 4,
}

/// <summary>
/// Un lavagiste demande au gérant l'accès aux voitures de la mécanique, pour une journée (mécanicien absent).
/// L'accès s'arrête seul à minuit, heure de Tunis.
/// </summary>
public class DemandeAccesMecanique
{
    public const int MotifMaximum = 300;

    public Guid Id { get; private set; }
    public Guid CompteId { get; private set; }
    public string NomCompte { get; private set; } = "";

    /// <summary>Le jour (heure de Tunis) pour lequel l'accès est demandé : celui de la demande.</summary>
    public DateOnly Jour { get; private set; }

    public string? Motif { get; private set; }
    public StatutAcces Statut { get; private set; }
    public DateTimeOffset DemandeeLe { get; private set; }
    public DateTimeOffset? DecideeLe { get; private set; }
    public string? DecideePar { get; private set; }

    private DemandeAccesMecanique() { }

    public static DemandeAccesMecanique Creer(Guid compteId, string? nom, string? motif, DateOnly jour, DateTimeOffset le)
    {
        var texte = string.IsNullOrWhiteSpace(motif) ? null : motif.Trim();
        if (texte?.Length > MotifMaximum)
            throw new ArgumentException($"Le motif fait {MotifMaximum} caractères au maximum.");
        return new DemandeAccesMecanique
        {
            Id = Guid.NewGuid(), CompteId = compteId, NomCompte = string.IsNullOrWhiteSpace(nom) ? "Lavagiste" : nom.Trim(),
            Motif = texte, Jour = jour, Statut = StatutAcces.EnAttente, DemandeeLe = le,
        };
    }

    /// <summary>L'accès est ouvert ce jour-là.</summary>
    public bool OuvertLe(DateOnly jour) => Statut == StatutAcces.Acceptee && Jour == jour;

    /// <summary>Le gérant accepte ou refuse une demande du jour.</summary>
    public void Decider(bool accepter, string? par, DateOnly aujourdhui, DateTimeOffset le)
    {
        if (Statut != StatutAcces.EnAttente)
            throw new InvalidOperationException("Cette demande a déjà reçu une réponse.");
        if (Jour != aujourdhui)
            throw new InvalidOperationException("Cette demande date d'un autre jour : elle n'est plus valable.");
        Statut = accepter ? StatutAcces.Acceptee : StatutAcces.Refusee;
        DecideeLe = le;
        DecideePar = par;
    }

    /// <summary>Le gérant reprend l'accès (le mécanicien est arrivé, par exemple).</summary>
    public void Retirer(string? par, DateTimeOffset le)
    {
        if (Statut != StatutAcces.Acceptee)
            throw new InvalidOperationException("Seul un accès accordé peut être retiré.");
        Statut = StatutAcces.Retiree;
        DecideeLe = le;
        DecideePar = par;
    }
}
