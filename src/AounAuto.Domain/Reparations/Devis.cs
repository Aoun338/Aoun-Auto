using System.Security.Cryptography;
using AounAuto.Domain.Achats;
using AounAuto.Domain.Garage;

namespace AounAuto.Domain.Reparations;

public enum StatutDevis
{
    /// <summary>Demandé par le mécanicien ou en cours de rédaction : des prix peuvent manquer.</summary>
    APreparer = 1,
    /// <summary>Chiffré : attend la validation du propriétaire. Le client n'a rien reçu.</summary>
    AValider = 2,
    /// <summary>Validé et envoyé : le client peut accepter ou refuser avec son lien.</summary>
    Envoye = 3,
    Accepte = 4,
    Refuse = 5,
    Annule = 6,
}

public enum TypeLigneDevis
{
    Piece = 1,
    /// <summary>La quantité est un nombre d'heures.</summary>
    MainOeuvre = 2,
    Autre = 3,
}

public sealed record SaisieLigneDevis(TypeLigneDevis Type, Guid? ProduitId, string? Libelle, decimal Quantite, decimal? PrixUnitaire);

/// <summary>Une ligne du devis. Le prix est celui que paie le client ; null = pas encore fixé.</summary>
public class LigneDevis
{
    public const int LibelleMaximum = 200;
    public const decimal QuantiteMaximum = 10_000m;
    public const decimal PrixMaximum = 100_000m;

    public Guid Id { get; private set; }
    public Guid DevisId { get; private set; }
    public int Ordre { get; private set; }
    public TypeLigneDevis Type { get; private set; }
    public Guid? ProduitId { get; private set; }
    public string Libelle { get; private set; } = "";
    public decimal Quantite { get; private set; }
    public decimal? PrixUnitaire { get; private set; }

    public decimal Total => PrixUnitaire is { } p ? Arrondi.Dinars(p * Quantite) : 0m;

    private LigneDevis() { }

    internal static LigneDevis Creer(Guid devisId, int ordre, SaisieLigneDevis s)
    {
        if (!Enum.IsDefined(s.Type))
            throw new ArgumentException($"Ligne {ordre} : type inconnu.");
        var quantite = Arrondi.Quantite(s.Quantite);
        if (quantite is <= 0 or > QuantiteMaximum)
            throw new ArgumentException($"Ligne {ordre} : indiquez une quantité positive.");
        if (s.PrixUnitaire is < 0 or > PrixMaximum)
            throw new ArgumentException($"Ligne {ordre} : prix invalide.");
        return new LigneDevis
        {
            Id = Guid.NewGuid(), DevisId = devisId, Ordre = ordre, Type = s.Type,
            ProduitId = s.Type == TypeLigneDevis.Piece ? s.ProduitId : null,
            Libelle = Texte.Obligatoire(s.Libelle, LibelleMaximum, $"Ligne {ordre} : décrivez la pièce ou le travail.", $"Ligne {ordre} : le texte"),
            Quantite = quantite,
            PrixUnitaire = s.PrixUnitaire is { } p ? Arrondi.Dinars(p) : null,
        };
    }
}

/// <summary>
/// Devis d'une voiture à l'atelier. L'équipe prépare, le propriétaire valide (le devis part alors au client), le client accepte
/// ou refuse avec un lien secret. Un devis envoyé ne change plus : le reprendre coupe l'ancien lien et redemande une validation.
/// </summary>
public class Devis
{
    public const int DiagnosticMaximum = 1000;
    public const int MotifMaximum = 300;
    public const int NomMaximum = 100;
    public const int LignesMaximum = 60;
    public const int ValiditeMaximum = 90;
    public const int ValiditeParDefaut = 7;

    public Guid Id { get; private set; }

    /// <summary>1, 2, 3… donné par la base.</summary>
    public int Numero { get; private set; }
    public Guid PassageId { get; private set; }

    /// <summary>Ce que le mécanicien a constaté, en clair : le client le lit.</summary>
    public string Diagnostic { get; private set; } = "";
    public List<LigneDevis> Lignes { get; private set; } = [];
    public decimal Total { get; private set; }
    public StatutDevis Statut { get; private set; } = StatutDevis.APreparer;

    public string CreePar { get; private set; } = "";
    public DateTimeOffset CreeLe { get; private set; }
    public DateTimeOffset? SoumisLe { get; private set; }
    public string? ValidePar { get; private set; }
    public DateTimeOffset? ValideLe { get; private set; }

    /// <summary>Mot du propriétaire quand il renvoie le devis à corriger.</summary>
    public string? ARevoir { get; private set; }

    /// <summary>Clé secrète du lien envoyé au client ; null tant que le devis n'est pas envoyé.</summary>
    public string? Jeton { get; private set; }
    public DateOnly? ValableJusquau { get; private set; }

    /// <summary>Résultat du message au client : « texte », « modele » ou « échec : … ».</summary>
    public string? EnvoiWhatsApp { get; private set; }

    public DateTimeOffset? ReponduLe { get; private set; }

    /// <summary>Qui a noté la réponse au garage ; null = le client a répondu lui-même avec son lien.</summary>
    public string? ReponseNoteePar { get; private set; }

    /// <summary>Motif du refus du client ou de l'annulation.</summary>
    public string? Motif { get; private set; }

    public bool Modifiable => Statut is StatutDevis.APreparer or StatutDevis.AValider;
    public bool Complet => Lignes.Count > 0 && Lignes.All(l => l.PrixUnitaire is not null) && Total > 0;

    private Devis() { }

    public static Devis Creer(Guid passageId, string? diagnostic, IReadOnlyList<SaisieLigneDevis> lignes, string par, DateTimeOffset le)
    {
        var d = new Devis { Id = Guid.NewGuid(), PassageId = passageId, CreePar = Nom(par), CreeLe = le };
        d.Remplir(diagnostic, lignes);
        return d;
    }

    public void Modifier(string? diagnostic, IReadOnlyList<SaisieLigneDevis> lignes)
    {
        if (!Modifiable)
            throw new InvalidOperationException("Ce devis est déjà parti chez le client : reprenez-le pour le modifier.");
        Remplir(diagnostic, lignes);
        // Un devis modifié pendant qu'il attendait repasse par la demande de validation.
        Statut = StatutDevis.APreparer;
        SoumisLe = null;
    }

    private void Remplir(string? diagnostic, IReadOnlyList<SaisieLigneDevis> lignes)
    {
        if (lignes.Count > LignesMaximum)
            throw new ArgumentException($"Un devis a {LignesMaximum} lignes au maximum.");
        var texte = Texte.Obligatoire(diagnostic, DiagnosticMaximum, "Décrivez ce qui a été constaté sur la voiture.", "Le diagnostic");
        var nouvelles = lignes.Select((l, i) => LigneDevis.Creer(Id, i + 1, l)).ToList();
        var total = nouvelles.Sum(l => l.Total);
        if (total > LigneDevis.PrixMaximum)
            throw new ArgumentException("Le total du devis est trop grand : vérifiez les quantités et les prix.");
        Diagnostic = texte;
        Lignes.Clear();
        Lignes.AddRange(nouvelles);
        Total = total;
    }

    public void Soumettre(DateTimeOffset le)
    {
        if (Statut != StatutDevis.APreparer)
            throw new InvalidOperationException("Ce devis n'est plus en préparation.");
        VerifierComplet();
        (Statut, SoumisLe, ARevoir) = (StatutDevis.AValider, le, null);
    }

    /// <summary>Validation du propriétaire : le devis reçoit son lien secret et part au client.</summary>
    public void Valider(int validiteJours, string par, DateOnly aujourdhui, DateTimeOffset le)
    {
        if (!Modifiable)
            throw new InvalidOperationException("Ce devis est déjà validé ou clos.");
        VerifierComplet();
        ValableJusquau = Fin(validiteJours, aujourdhui);
        (Statut, ValidePar, ValideLe, ARevoir) = (StatutDevis.Envoye, Nom(par), le, null);
        SoumisLe ??= le;
        Jeton = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
    }

    public void RenvoyerACorriger(string? motif)
    {
        if (Statut != StatutDevis.AValider)
            throw new InvalidOperationException("Ce devis n'attend pas de validation.");
        ARevoir = Texte.Obligatoire(motif, MotifMaximum, "Dites ce qu'il faut corriger.", "Le motif");
        (Statut, SoumisLe) = (StatutDevis.APreparer, null);
    }

    /// <summary>Même devis, même lien, nouvelle date de fin.</summary>
    public void Prolonger(int validiteJours, DateOnly aujourdhui)
    {
        if (Statut != StatutDevis.Envoye)
            throw new InvalidOperationException("Seul un devis envoyé et sans réponse se renvoie.");
        ValableJusquau = Fin(validiteJours, aujourdhui);
    }

    public void NoterEnvoi(string resultat) => EnvoiWhatsApp = resultat.Length > 200 ? resultat[..200] : resultat;

    public bool Expire(DateOnly aujourdhui) => Statut == StatutDevis.Envoye && ValableJusquau < aujourdhui;

    /// <summary>Le client a répondu avec son lien (<paramref name="noteePar"/> null) ou de vive voix, et l'équipe le note.</summary>
    public void Repondre(bool accepte, string? motif, string? noteePar, DateOnly aujourdhui, DateTimeOffset le)
    {
        if (Statut != StatutDevis.Envoye)
            throw new InvalidOperationException("Ce devis n'attend plus de réponse.");
        if (accepte && Expire(aujourdhui))
            throw new InvalidOperationException("Ce devis n'est plus valable : demandez au garage de le renvoyer.");
        Motif = accepte ? null : Texte.Facultatif(motif, MotifMaximum, "Le motif");
        (Statut, ReponduLe, ReponseNoteePar) = (accepte ? StatutDevis.Accepte : StatutDevis.Refuse, le, noteePar is null ? null : Nom(noteePar));
    }

    /// <summary>Reprend un devis envoyé ou refusé pour le corriger : l'ancien lien ne marche plus, une nouvelle validation est nécessaire.</summary>
    public void Reprendre()
    {
        if (Statut is not (StatutDevis.Envoye or StatutDevis.Refuse))
            throw new InvalidOperationException("Seul un devis envoyé ou refusé se reprend.");
        (Statut, Jeton, ValableJusquau, ValidePar, ValideLe) = (StatutDevis.APreparer, null, null, null, null);
        (SoumisLe, ReponduLe, ReponseNoteePar, Motif, EnvoiWhatsApp) = (null, null, null, null, null);
    }

    public void Annuler(string? motif)
    {
        if (Statut == StatutDevis.Annule)
            throw new InvalidOperationException("Ce devis est déjà annulé.");
        Motif = Texte.Obligatoire(motif, MotifMaximum, "Indiquez pourquoi le devis est annulé.", "Le motif");
        (Statut, Jeton) = (StatutDevis.Annule, null);
    }

    private void VerifierComplet()
    {
        if (Lignes.Count == 0)
            throw new ArgumentException("Ajoutez au moins une ligne au devis.");
        if (Lignes.FirstOrDefault(l => l.PrixUnitaire is null) is { } sansPrix)
            throw new ArgumentException($"Il manque le prix de « {sansPrix.Libelle} ».");
        if (Total <= 0)
            throw new ArgumentException("Le total du devis doit être positif.");
    }

    private static DateOnly Fin(int jours, DateOnly aujourdhui) => jours is >= 1 and <= ValiditeMaximum
        ? aujourdhui.AddDays(jours)
        : throw new ArgumentException($"La validité va de 1 à {ValiditeMaximum} jours.");

    private static string Nom(string par) => par.Length > NomMaximum ? par[..NomMaximum] : par;
}

public enum OriginePrix
{
    /// <summary>Aucun prix connu : à saisir.</summary>
    ASaisir = 1,
    /// <summary>Prix de vente écrit sur la fiche du produit.</summary>
    FicheProduit = 2,
    /// <summary>Coût moyen du stock plus la marge confirmée par le propriétaire.</summary>
    CoutPlusMarge = 3,
}

/// <summary>Prix proposés dans un devis. Le taux horaire et la marge ne servent qu'une fois confirmés par le propriétaire.</summary>
public static class PrixConseilles
{
    public static (decimal? Prix, OriginePrix Origine) Piece(Produit produit, ReglagesGarage reglages) =>
        produit.PrixVente is > 0 and var vente ? (vente, OriginePrix.FicheProduit)
        : reglages.TarifsDevisConfirmesLe is not null && produit.CoutMoyen > 0
            ? (Arrondi.Dinars(produit.CoutMoyen * (1 + reglages.MargePieces / 100m)), OriginePrix.CoutPlusMarge)
        : (null, OriginePrix.ASaisir);

    public static decimal? HeureMainOeuvre(ReglagesGarage reglages) =>
        reglages.TarifsDevisConfirmesLe is not null && reglages.TauxMainOeuvreHoraire > 0 ? reglages.TauxMainOeuvreHoraire : null;
}
