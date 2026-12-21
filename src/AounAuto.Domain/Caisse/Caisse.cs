using AounAuto.Domain.Garage;

namespace AounAuto.Domain.Caisse;

/// <summary>Où une dépense est comptée : un des trois postes (mêmes valeurs que <see cref="TypePoste"/>) ou les frais communs.</summary>
public enum ColonneDepense
{
    Lavage = 1,
    Mecanique = 2,
    Detailing = 3,
    Commun = 4,
}

/// <summary>Une dépense de la journée (TTC), notée par l'admin ou le comptoir.</summary>
public class Depense
{
    public const int LibelleMaximum = 200;

    public Guid Id { get; private set; }
    public DateOnly Jour { get; private set; }
    public string Libelle { get; private set; } = "";
    public decimal Montant { get; private set; }
    public ColonneDepense Colonne { get; private set; }
    public DateTimeOffset CreeLe { get; private set; }
    public Guid CreeePar { get; private set; }

    /// <summary>Achat payé avec l'argent de la caisse qui a créé cette dépense ; elle se corrige depuis l'achat, pas depuis la caisse.</summary>
    public Guid? AchatId { get; private set; }

    /// <summary>Paiement au fournisseur ou remboursement versé en espèces de la caisse (l'achat est aussi noté dans <see cref="AchatId"/>).</summary>
    public Guid? ReglementId { get; private set; }

    private Depense() { }

    public static Depense CreerPourReglement(DateOnly jour, string libelle, decimal montant, ColonneDepense colonne, Guid achatId, Guid reglementId,
        Guid par, DateTimeOffset le)
    {
        var depense = CreerPourAchat(jour, libelle, montant, colonne, achatId, par, le);
        depense.ReglementId = reglementId;
        return depense;
    }

    public static Depense CreerPourAchat(DateOnly jour, string libelle, decimal montant, ColonneDepense colonne, Guid achatId, Guid par,
        DateTimeOffset le)
    {
        var depense = Creer(jour, libelle.Length > LibelleMaximum ? libelle[..LibelleMaximum] : libelle, montant, colonne, par, le);
        depense.AchatId = achatId;
        return depense;
    }

    public static Depense Creer(DateOnly jour, string? libelle, decimal montant, ColonneDepense colonne, Guid par, DateTimeOffset le)
    {
        var depense = new Depense { Id = Guid.NewGuid(), Jour = jour, CreeLe = le, CreeePar = par };
        depense.Modifier(libelle, montant, colonne);
        return depense;
    }

    public void Modifier(string? libelle, decimal montant, ColonneDepense colonne)
    {
        Verifier(libelle, montant, colonne);
        Libelle = libelle!.Trim();
        Montant = Math.Round(montant, 3, MidpointRounding.AwayFromZero);
        Colonne = colonne;
    }

    public static void Verifier(string? libelle, decimal montant, ColonneDepense colonne)
    {
        if (string.IsNullOrWhiteSpace(libelle))
            throw new ArgumentException("Indiquez ce que représente la dépense.");
        if (libelle.Trim().Length > LibelleMaximum)
            throw new ArgumentException($"Le libellé fait {LibelleMaximum} caractères au maximum.");
        // Vérifié après l'arrondi aux millimes : 0,0004 deviendrait une dépense de 0 DT.
        if (Math.Round(montant, 3, MidpointRounding.AwayFromZero) <= 0)
            throw new ArgumentException("Le montant d'une dépense doit être positif.");
        if (!Enum.IsDefined(colonne))
            throw new ArgumentException("Choisissez la colonne : lavage, detailing, mécanique ou commun.");
    }
}

/// <summary>Fermeture de la caisse d'un jour : les totaux à l'instant de la fermeture.</summary>
public class ClotureCaisse
{
    public DateOnly Jour { get; set; }
    public DateTimeOffset FermeeLe { get; set; }
    public Guid FermeePar { get; set; }
    public decimal RecettesLavage { get; set; }
    public decimal RecettesDetailing { get; set; }
    public decimal RecettesMecanique { get; set; }
    public int NombreVoitures { get; set; }
    public decimal DepensesLavage { get; set; }
    public decimal DepensesDetailing { get; set; }
    public decimal DepensesMecanique { get; set; }
    public decimal DepensesCommunes { get; set; }

    public decimal TotalRecettes => RecettesLavage + RecettesDetailing + RecettesMecanique;
    public decimal TotalDepenses => DepensesLavage + DepensesDetailing + DepensesMecanique + DepensesCommunes;
    public decimal Benefice => TotalRecettes - TotalDepenses;
}

public enum TypeCorrection
{
    AjoutDepense = 1,
    ModificationDepense = 2,
    SuppressionDepense = 3,
    CorrectionPassage = 4,
}

public enum StatutDemande
{
    EnAttente = 1,
    Acceptee = 2,
    Refusee = 3,
}

/// <summary>Correction d'un jour passé ou fermé demandée par le comptoir ; l'admin l'accepte (elle s'applique) ou la refuse.</summary>
public class DemandeCorrection
{
    public const int MotifMaximum = 500;

    public Guid Id { get; private set; }
    public DateOnly Jour { get; private set; }
    public TypeCorrection Type { get; private set; }
    public Guid? DepenseId { get; private set; }
    public Guid? PassageId { get; private set; }
    public string? Libelle { get; private set; }
    public decimal? Montant { get; private set; }
    public ColonneDepense? Colonne { get; private set; }
    public decimal? MontantTtc { get; private set; }
    public TypePoste? Poste { get; private set; }
    public string Motif { get; private set; } = "";
    public Guid DemandeePar { get; private set; }
    public DateTimeOffset DemandeeLe { get; private set; }
    public StatutDemande Statut { get; private set; } = StatutDemande.EnAttente;
    public Guid? TraiteePar { get; private set; }
    public DateTimeOffset? TraiteeLe { get; private set; }

    private DemandeCorrection() { }

    public static DemandeCorrection Creer(DateOnly jour, TypeCorrection type, Guid? depenseId, Guid? passageId, string? libelle,
        decimal? montant, ColonneDepense? colonne, decimal? montantTtc, TypePoste? poste, string? motif, Guid par, DateTimeOffset le)
    {
        if (string.IsNullOrWhiteSpace(motif))
            throw new ArgumentException("Expliquez la raison de la correction.");
        if (motif.Trim().Length > MotifMaximum)
            throw new ArgumentException($"Le motif fait {MotifMaximum} caractères au maximum.");

        var demande = new DemandeCorrection
        {
            Id = Guid.NewGuid(), Jour = jour, Type = type, Motif = motif.Trim(), DemandeePar = par, DemandeeLe = le,
        };
        switch (type)
        {
            case TypeCorrection.AjoutDepense:
            case TypeCorrection.ModificationDepense:
                if (type == TypeCorrection.ModificationDepense && depenseId is null)
                    throw new ArgumentException("Indiquez la dépense à modifier.");
                if (montant is null || colonne is null)
                    throw new ArgumentException("Indiquez le libellé, le montant et la colonne de la dépense.");
                Depense.Verifier(libelle, montant.Value, colonne.Value);
                demande.DepenseId = depenseId;
                demande.Libelle = libelle!.Trim();
                demande.Montant = Math.Round(montant.Value, 3, MidpointRounding.AwayFromZero);
                demande.Colonne = colonne;
                break;
            case TypeCorrection.SuppressionDepense:
                demande.DepenseId = depenseId ?? throw new ArgumentException("Indiquez la dépense à supprimer.");
                break;
            case TypeCorrection.CorrectionPassage:
                if (passageId is null)
                    throw new ArgumentException("Indiquez la voiture à corriger.");
                if (montantTtc is null || Math.Round(montantTtc.Value, 3, MidpointRounding.AwayFromZero) <= 0
                    || poste is null || !Enum.IsDefined(poste.Value))
                    throw new ArgumentException("Indiquez le bon montant et le bon poste de la voiture.");
                demande.PassageId = passageId;
                demande.MontantTtc = Math.Round(montantTtc.Value, 3, MidpointRounding.AwayFromZero);
                demande.Poste = poste;
                break;
            default:
                throw new ArgumentException("Type de correction inconnu.");
        }
        return demande;
    }
}
