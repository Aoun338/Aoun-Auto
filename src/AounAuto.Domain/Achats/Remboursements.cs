namespace AounAuto.Domain.Achats;

public enum StatutRemboursement
{
    Brouillon,
    Soumise,
    Approuvee,
    Refusee,
    PartiellementRemboursee,
    Remboursee,
}

/// <summary>
/// Ce que le garage doit à la personne (le propriétaire ou un employé) qui a payé un achat de sa poche.
/// Une seule demande active par achat ; le total versé ne dépasse jamais le montant approuvé, qui ne dépasse pas le TTC de l'achat.
/// </summary>
public class DemandeRemboursement
{
    public const int NoteMaximum = 500;
    public const int MotifMaximum = 300;

    public Guid Id { get; private set; }
    public Guid AchatId { get; private set; }

    /// <summary>Propriétaire ou employé : repris de l'achat.</summary>
    public PayePar Beneficiaire { get; private set; }
    public Guid? EmployeId { get; private set; }
    public decimal MontantDemande { get; private set; }
    public decimal? MontantApprouve { get; private set; }

    /// <summary>Somme des versements (annulations déduites). Jeton de concurrence : deux versements en même temps ne passent pas tous les deux.</summary>
    public decimal TotalVerse { get; private set; }
    public StatutRemboursement Statut { get; private set; }
    public string? Note { get; private set; }
    public string? MotifRefus { get; private set; }

    /// <summary>L'admin a approuvé le remboursement de son propre achat (à montrer au comptable).</summary>
    public bool AutoApprouvee { get; private set; }
    public Guid CreePar { get; private set; }
    public DateTimeOffset CreeLe { get; private set; }
    public Guid? SoumisePar { get; private set; }
    public DateTimeOffset? SoumiseLe { get; private set; }
    public Guid? DecidePar { get; private set; }
    public DateTimeOffset? DecideLe { get; private set; }

    public decimal Reste => (MontantApprouve ?? 0) - TotalVerse;

    /// <summary>Encore en cours : peut recevoir une décision ou un versement.</summary>
    public bool Active => Statut is not (StatutRemboursement.Refusee or StatutRemboursement.Remboursee);

    private DemandeRemboursement()
    {
    }

    public static DemandeRemboursement Creer(Achat achat, decimal? montant, string? note, Guid par, DateTimeOffset le)
    {
        if (achat.PayePar == PayePar.Garage)
            throw new ArgumentException("Cet achat a été payé par le garage : il n'y a rien à rembourser.");
        if (achat.Statut == StatutAchat.Annule)
            throw new ArgumentException("Cet achat est annulé.");
        return new DemandeRemboursement
        {
            Id = Guid.NewGuid(), AchatId = achat.Id, Beneficiaire = achat.PayePar, EmployeId = achat.EmployeId,
            MontantDemande = VerifierMontant(montant ?? achat.TotalTtc, achat.TotalTtc, "Le montant demandé"),
            Note = Texte.Facultatif(note, NoteMaximum, "La note"), Statut = StatutRemboursement.Brouillon, CreePar = par, CreeLe = le,
        };
    }

    public void Soumettre(Guid par, DateTimeOffset le)
    {
        if (Statut != StatutRemboursement.Brouillon)
            throw new InvalidOperationException("La demande est déjà envoyée.");
        Statut = StatutRemboursement.Soumise;
        SoumisePar = par;
        SoumiseLe = le;
    }

    /// <param name="montant">Tout ou partie du montant demandé ; null = tout.</param>
    public void Approuver(decimal? montant, bool autoApprouvee, Guid par, DateTimeOffset le)
    {
        if (Statut != StatutRemboursement.Soumise)
            throw new InvalidOperationException(Statut == StatutRemboursement.Brouillon
                ? "La demande n'est pas encore envoyée."
                : "Cette demande a déjà une décision.");
        MontantApprouve = VerifierMontant(montant ?? MontantDemande, MontantDemande, "Le montant approuvé");
        AutoApprouvee = autoApprouvee;
        Statut = StatutRemboursement.Approuvee;
        DecidePar = par;
        DecideLe = le;
    }

    /// <summary>Refus (ou clôture quand l'achat est annulé) : seulement tant que rien n'a été versé.</summary>
    public void Refuser(string? motif, Guid par, DateTimeOffset le)
    {
        if (Statut == StatutRemboursement.Refusee)
            throw new InvalidOperationException("Cette demande est déjà refusée.");
        if (TotalVerse != 0)
            throw new InvalidOperationException("Une partie est déjà versée : annulez d'abord les versements.");
        MotifRefus = Texte.Obligatoire(motif, MotifMaximum, "Expliquez pourquoi le remboursement est refusé.", "Le motif");
        Statut = StatutRemboursement.Refusee;
        DecidePar = par;
        DecideLe = le;
    }

    public void Verser(decimal montant)
    {
        if (Statut is not (StatutRemboursement.Approuvee or StatutRemboursement.PartiellementRemboursee))
            throw new InvalidOperationException(Statut == StatutRemboursement.Remboursee
                ? "Cette demande est déjà entièrement remboursée."
                : "La demande doit d'abord être approuvée.");
        if (montant <= 0)
            throw new ArgumentException("Le montant versé doit être positif.");
        if (Arrondi.Dinars(montant) > Reste)
            throw new ArgumentException($"Il ne reste que {Reste:0.000} DT à rembourser.");
        TotalVerse += Arrondi.Dinars(montant);
        MettreAJourStatut();
    }

    /// <summary>Un versement annulé (jamais effacé) : la somme revient dans le reste à rembourser.</summary>
    public void AnnulerVersement(decimal montant)
    {
        TotalVerse -= montant;
        MettreAJourStatut();
    }

    private void MettreAJourStatut() =>
        Statut = TotalVerse <= 0 ? StatutRemboursement.Approuvee
            : Reste <= 0 ? StatutRemboursement.Remboursee
            : StatutRemboursement.PartiellementRemboursee;

    private static decimal VerifierMontant(decimal montant, decimal maximum, string nom)
    {
        var m = Arrondi.Dinars(montant);
        if (m <= 0)
            throw new ArgumentException($"{nom} doit être positif.");
        return m > maximum ? throw new ArgumentException($"{nom} ne peut pas dépasser {maximum:0.000} DT.") : m;
    }
}

public enum TypeReglement
{
    /// <summary>Le garage paie une facture « à payer » à son fournisseur.</summary>
    PaiementFournisseur,

    /// <summary>Le garage rend l'argent à la personne qui a payé de sa poche.</summary>
    Remboursement,
}

/// <summary>
/// Argent qui sort pour un achat après coup : paiement au fournisseur ou versement d'un remboursement.
/// Jamais effacé : une erreur se corrige par un règlement d'annulation (montant négatif).
/// </summary>
public class Reglement
{
    public const int NoteMaximum = 300;

    public Guid Id { get; private set; }
    public TypeReglement Type { get; private set; }
    public Guid AchatId { get; private set; }
    public Guid? DemandeRemboursementId { get; private set; }

    /// <summary>Positif pour un paiement, négatif pour une annulation.</summary>
    public decimal Montant { get; private set; }
    public DateOnly Jour { get; private set; }
    public ModePaiement Mode { get; private set; }

    /// <summary>Dépense de la caisse du jour, quand l'argent sort du tiroir.</summary>
    public Guid? DepenseId { get; private set; }

    /// <summary>Sur une annulation : le règlement annulé.</summary>
    public Guid? AnnuleReglementId { get; private set; }

    /// <summary>Sur un règlement annulé : son annulation.</summary>
    public Guid? AnnulationId { get; private set; }
    public string? Note { get; private set; }
    public Guid FaitPar { get; private set; }
    public DateTimeOffset FaitLe { get; private set; }

    public bool EstAnnulation => AnnuleReglementId is not null;
    public bool Annule => AnnulationId is not null;

    /// <summary>L'argent sort de la caisse du jour.</summary>
    public bool SortDeLaCaisse => Mode == ModePaiement.EspecesCaisse && !EstAnnulation;

    private Reglement()
    {
    }

    public static Reglement Creer(TypeReglement type, Guid achatId, Guid? demandeId, decimal montant, DateOnly jour, ModePaiement mode,
        string? note, Guid par, DateTimeOffset le)
    {
        if (!Enum.IsDefined(type))
            throw new ArgumentException("Type de règlement inconnu.");
        if (!Enum.IsDefined(mode))
            throw new ArgumentException("Indiquez le mode de paiement.");
        if (type == TypeReglement.Remboursement && demandeId is null)
            throw new ArgumentException("Un remboursement se verse sur une demande.");
        var m = Arrondi.Dinars(montant);
        if (m <= 0)
            throw new ArgumentException("Le montant doit être positif.");
        return new Reglement
        {
            Id = Guid.NewGuid(), Type = type, AchatId = achatId, DemandeRemboursementId = demandeId, Montant = m, Jour = jour, Mode = mode,
            Note = Texte.Facultatif(note, NoteMaximum, "La note"), FaitPar = par, FaitLe = le,
        };
    }

    public Reglement Annuler(string? motif, DateOnly jour, Guid par, DateTimeOffset le)
    {
        if (EstAnnulation)
            throw new InvalidOperationException("Une annulation ne s'annule pas : enregistrez un nouveau règlement.");
        if (Annule)
            throw new InvalidOperationException("Ce règlement est déjà annulé.");
        var annulation = new Reglement
        {
            Id = Guid.NewGuid(), Type = Type, AchatId = AchatId, DemandeRemboursementId = DemandeRemboursementId, Montant = -Montant, Jour = jour,
            Mode = Mode, AnnuleReglementId = Id,
            Note = Texte.Obligatoire(motif, NoteMaximum, "Expliquez pourquoi ce règlement est annulé.", "Le motif"),
            FaitPar = par, FaitLe = le,
        };
        AnnulationId = annulation.Id;
        return annulation;
    }

    public void LierDepense(Guid depenseId) => DepenseId = depenseId;
}

/// <summary>
/// Journal financier : une ligne par création, modification, décision ou annulation sur un achat, un règlement,
/// un remboursement ou le stock. Jamais modifié ni effacé.
/// </summary>
public class EcritureJournal
{
    public const int MotifMaximum = 300;

    public Guid Id { get; set; }

    /// <summary>Achat, Remboursement, Reglement, Stock, Devis.</summary>
    public string Objet { get; set; } = "";
    public Guid ObjetId { get; set; }

    /// <summary>Ce qui s'est passé, en clair (« Création », « Approbation »…).</summary>
    public string Action { get; set; } = "";

    /// <summary>Valeurs utiles après l'action, en JSON.</summary>
    public string? Details { get; set; }
    public string? Motif { get; set; }
    public Guid FaitPar { get; set; }
    public DateTimeOffset Le { get; set; }

    /// <summary>Achat concerné, pour montrer l'historique sur sa fiche.</summary>
    public Guid? AchatId { get; set; }
}
