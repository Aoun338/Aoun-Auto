using AounAuto.Domain.Caisse;

namespace AounAuto.Domain.Achats;

/// <summary>Catégorie d'achat et de produit, modifiable par l'admin (7 au départ).</summary>
public class CategorieProduit
{
    public const int NomMaximum = 80;

    public int Id { get; set; }
    public string Nom { get; set; } = "";
    public int Ordre { get; set; }

    /// <summary>Colonne de la caisse du jour quand un achat de cette catégorie est payé avec l'argent de la caisse.</summary>
    public ColonneDepense ColonneCaisse { get; set; } = ColonneDepense.Commun;
    public bool Active { get; set; } = true;
}

public class Fournisseur
{
    public const int NomMaximum = 120;
    public const int TexteMaximum = 300;

    public Guid Id { get; private set; }
    public string Nom { get; private set; } = "";
    public string? MatriculeFiscal { get; private set; }
    public string? Telephone { get; private set; }
    public string? Adresse { get; private set; }
    public string? Note { get; private set; }
    public bool Actif { get; private set; } = true;
    public DateTimeOffset CreeLe { get; private set; }

    private Fournisseur() { }

    public static Fournisseur Creer(string? nom, string? matricule, string? telephone, string? adresse, string? note, DateTimeOffset le)
    {
        var f = new Fournisseur { Id = Guid.NewGuid(), CreeLe = le };
        f.Modifier(nom, matricule, telephone, adresse, note, true);
        return f;
    }

    public void Modifier(string? nom, string? matricule, string? telephone, string? adresse, string? note, bool actif)
    {
        Nom = Texte.Obligatoire(nom, NomMaximum, "Indiquez le nom du fournisseur.", "Le nom");
        MatriculeFiscal = Texte.Facultatif(matricule, 40, "Le matricule fiscal");
        Telephone = Texte.Facultatif(telephone, 30, "Le téléphone");
        Adresse = Texte.Facultatif(adresse, TexteMaximum, "L'adresse");
        Note = Texte.Facultatif(note, TexteMaximum, "La note");
        Actif = actif;
    }
}

public enum UniteProduit
{
    Piece = 1,
    Litre = 2,
    Kilogramme = 3,
    Metre = 4,
}

/// <summary>
/// Un produit suivi en stock. La quantité ne change que par un <see cref="MouvementStock"/> :
/// <see cref="Entrer"/> et <see cref="Sortir"/> sont appelés seulement en créant le mouvement correspondant.
/// </summary>
public class Produit
{
    public const int NomMaximum = 120;
    public const int TexteMaximum = 200;

    public Guid Id { get; private set; }
    public string Nom { get; private set; } = "";
    public int CategorieId { get; private set; }
    public string? Marque { get; private set; }
    public string? Reference { get; private set; }
    public string? Compatibilite { get; private set; }
    public UniteProduit Unite { get; private set; } = UniteProduit.Piece;
    public decimal Quantite { get; private set; }

    /// <summary>Coût moyen pondéré d'une unité (TTC tant que la TVA des achats n'est pas récupérée).</summary>
    public decimal CoutMoyen { get; private set; }
    public decimal? PrixVente { get; private set; }
    public decimal? SeuilMinimum { get; private set; }
    /// <summary>Quantité commandée d'habitude (un carton, un bidon) ; null = l'appli propose de remonter au double du seuil.</summary>
    public decimal? QuantiteCommande { get; private set; }

    /// <summary>
    /// Retiré d'une commande ou commande annulée : l'appli ne le propose plus pendant <see cref="JoursEcarte"/> jours,
    /// sauf si le stock est remonté entre-temps.
    /// </summary>
    public DateTimeOffset? CommandeEcarteeLe { get; private set; }
    public const int JoursEcarte = 7;
    public Guid? FournisseurId { get; private set; }
    public string? Emplacement { get; private set; }
    public bool Actif { get; private set; } = true;
    public DateTimeOffset CreeLe { get; private set; }

    public bool SousLeSeuil => SeuilMinimum is { } s && Quantite <= s;
    public decimal Valeur => Arrondi.Dinars(Quantite * CoutMoyen);

    private Produit() { }

    public static Produit Creer(string? nom, int categorieId, UniteProduit unite, DateTimeOffset le)
    {
        var p = new Produit { Id = Guid.NewGuid(), CreeLe = le };
        p.Modifier(nom, categorieId, null, null, null, unite, null, null, null, null, true);
        return p;
    }

    public void Modifier(string? nom, int categorieId, string? marque, string? reference, string? compatibilite, UniteProduit unite,
        decimal? prixVente, decimal? seuilMinimum, Guid? fournisseurId, string? emplacement, bool actif, decimal? quantiteCommande = null)
    {
        if (!Enum.IsDefined(unite))
            throw new ArgumentException("Choisissez l'unité : pièce, litre, kilo ou mètre.");
        if (prixVente is < 0)
            throw new ArgumentException("Le prix de vente ne peut pas être négatif.");
        if (seuilMinimum is < 0)
            throw new ArgumentException("Le seuil minimum ne peut pas être négatif.");
        if (quantiteCommande is { } qc && Arrondi.Quantite(qc) <= 0)
            throw new ArgumentException("La quantité à commander doit être positive.");
        Nom = Texte.Obligatoire(nom, NomMaximum, "Indiquez le nom du produit.", "Le nom");
        CategorieId = categorieId;
        Marque = Texte.Facultatif(marque, 60, "La marque");
        Reference = Texte.Facultatif(reference, 60, "La référence");
        Compatibilite = Texte.Facultatif(compatibilite, TexteMaximum, "La compatibilité");
        Unite = unite;
        PrixVente = prixVente is { } pv ? Arrondi.Dinars(pv) : null;
        SeuilMinimum = seuilMinimum is { } s ? Arrondi.Quantite(s) : null;
        QuantiteCommande = quantiteCommande is { } q ? Arrondi.Quantite(q) : null;
        FournisseurId = fournisseurId;
        Emplacement = Texte.Facultatif(emplacement, 80, "L'emplacement");
        Actif = actif;
    }

    /// <summary>Entrée en stock : le coût moyen pondéré tient compte de la nouvelle quantité et de son coût.</summary>
    internal void Entrer(decimal quantite, decimal coutUnitaire)
    {
        var ancienne = Quantite > 0 ? Quantite : 0m;
        var nouvelle = ancienne + quantite;
        CoutMoyen = nouvelle > 0 ? Math.Round((ancienne * CoutMoyen + quantite * coutUnitaire) / nouvelle, 3, MidpointRounding.AwayFromZero) : coutUnitaire;
        Quantite += quantite;
    }

    internal void Sortir(decimal quantite) => Quantite -= quantite;

    /// <summary>L'équipe ne veut pas commander ce produit maintenant.</summary>
    public void EcarterCommande(DateTimeOffset le) => CommandeEcarteeLe = le;

    public void ReprendreCommande() => CommandeEcarteeLe = null;

    /// <summary>Premier fournisseur choisi depuis une commande : il devient le fournisseur habituel.</summary>
    public void ChoisirFournisseurHabituel(Guid fournisseurId) => FournisseurId ??= fournisseurId;
}

public enum TypeMouvement
{
    /// <summary>Entrée par un achat.</summary>
    Achat = 1,
    /// <summary>Annulation d'un achat : l'inverse de ses entrées.</summary>
    AnnulationAchat = 2,
    /// <summary>Correction après comptage, avec un motif.</summary>
    Correction = 3,
    /// <summary>Produit sorti à la main pour une voiture à l'atelier.</summary>
    SortieVoiture = 4,
    /// <summary>Produit sorti par la fiche de consommation du service (dosage par voiture).</summary>
    ConsommationPrestation = 5,
    /// <summary>Annulation d'une sortie vers une voiture : le produit revient au stock.</summary>
    AnnulationSortie = 6,
}

/// <summary>Une entrée ou une sortie de stock. Jamais modifiée ni supprimée.</summary>
public class MouvementStock
{
    public const int MotifMaximum = 300;

    public Guid Id { get; private set; }
    public Guid ProduitId { get; private set; }
    public TypeMouvement Type { get; private set; }

    /// <summary>Positif pour une entrée, négatif pour une sortie.</summary>
    public decimal Quantite { get; private set; }
    public decimal CoutUnitaire { get; private set; }
    public decimal QuantiteApres { get; private set; }
    public Guid? AchatId { get; private set; }
    public Guid? LigneAchatId { get; private set; }

    /// <summary>Voiture à l'atelier (passage) pour une sortie ou son annulation.</summary>
    public Guid? PassageId { get; private set; }

    /// <summary>Sur une annulation de sortie : la sortie annulée (une seule annulation par sortie).</summary>
    public Guid? MouvementAnnuleId { get; private set; }
    public string? Motif { get; private set; }
    public Guid FaitPar { get; private set; }
    public DateTimeOffset Le { get; private set; }

    private MouvementStock() { }

    /// <summary>Applique le mouvement au produit et le renvoie : la seule façon de changer une quantité.</summary>
    public static MouvementStock Appliquer(Produit produit, TypeMouvement type, decimal quantite, decimal coutUnitaire, Guid? achatId,
        Guid? ligneAchatId, string? motif, Guid par, DateTimeOffset le, Guid? passageId = null, Guid? mouvementAnnuleId = null)
    {
        quantite = Arrondi.Quantite(quantite);
        if (quantite == 0)
            throw new ArgumentException("Le mouvement doit changer la quantité.");
        if (type == TypeMouvement.Correction && string.IsNullOrWhiteSpace(motif))
            throw new ArgumentException("Indiquez le motif de la correction.");
        if (type is TypeMouvement.SortieVoiture or TypeMouvement.ConsommationPrestation)
        {
            if (quantite > 0)
                throw new ArgumentException("Une sortie diminue le stock.");
            if (passageId is null)
                throw new ArgumentException("Une sortie vers une voiture indique la voiture.");
            if (-quantite > produit.Quantite)
                throw new ArgumentException($"Il ne reste que {produit.Quantite:0.###} en stock pour « {produit.Nom} ».");
        }
        if (type == TypeMouvement.AnnulationSortie && (mouvementAnnuleId is null || string.IsNullOrWhiteSpace(motif)))
            throw new ArgumentException("Indiquez pourquoi la sortie est annulée.");
        if (quantite > 0)
            produit.Entrer(quantite, coutUnitaire);
        else
            produit.Sortir(-quantite);
        return new MouvementStock
        {
            Id = Guid.NewGuid(), ProduitId = produit.Id, Type = type, Quantite = quantite,
            CoutUnitaire = quantite > 0 ? Arrondi.Dinars(coutUnitaire) : produit.CoutMoyen,
            QuantiteApres = produit.Quantite, AchatId = achatId, LigneAchatId = ligneAchatId, PassageId = passageId,
            MouvementAnnuleId = mouvementAnnuleId,
            Motif = Texte.Facultatif(motif, MotifMaximum, "Le motif"), FaitPar = par, Le = le,
        };
    }
}

public enum PayePar
{
    /// <summary>L'argent du garage.</summary>
    Garage = 1,
    /// <summary>Le propriétaire, de sa poche (remboursement à demander).</summary>
    Proprietaire = 2,
    /// <summary>Un employé, de sa poche (remboursement à demander).</summary>
    Employe = 3,
}

public enum ModePaiement
{
    /// <summary>Espèces prises dans la caisse du jour : une dépense de caisse est créée.</summary>
    EspecesCaisse = 1,
    EspecesHorsCaisse = 2,
    Carte = 3,
    Virement = 4,
    Cheque = 5,
}

public enum StatutAchat
{
    /// <summary>Saisi par l'équipe, en attente du contrôle de l'admin. Le stock est déjà à jour.</summary>
    AValider = 1,
    Valide = 2,
    /// <summary>Annulé par l'admin (motif) : ses entrées de stock sont reprises, l'achat reste visible.</summary>
    Annule = 3,
}

/// <summary>Une ligne de facture : un produit suivi en stock, ou un libellé libre (hors stock).</summary>
public class LigneAchat
{
    public Guid Id { get; private set; }
    public Guid AchatId { get; private set; }
    public int Ordre { get; private set; }
    public Guid? ProduitId { get; private set; }

    /// <summary>Ligne de la commande fournisseur que cette livraison solde (en tout ou partie).</summary>
    public Guid? LigneCommandeId { get; private set; }
    public string Libelle { get; private set; } = "";
    public decimal Quantite { get; private set; }
    public decimal PrixUnitaireHt { get; private set; }
    public decimal TauxTva { get; private set; }
    public decimal Remise { get; private set; }
    public decimal TotalHt { get; private set; }
    public decimal TotalTva { get; private set; }
    public decimal TotalTtc { get; private set; }

    /// <summary>Coût d'une unité pour le stock : TTC (la TVA des achats n'est pas récupérée tant que la société n'existe pas).</summary>
    public decimal CoutUnitaire => Quantite == 0 ? 0 : Math.Round(TotalTtc / Quantite, 3, MidpointRounding.AwayFromZero);

    public static readonly decimal[] TauxAutorises = [0m, 7m, 13m, 19m];

    private LigneAchat() { }

    internal static LigneAchat Creer(Guid achatId, int ordre, Guid? produitId, string? libelle, decimal quantite, decimal prixUnitaireHt,
        decimal tauxTva, decimal remise, Guid? ligneCommandeId = null)
    {
        quantite = Arrondi.Quantite(quantite);
        if (quantite <= 0)
            throw new ArgumentException($"Ligne {ordre} : la quantité doit être positive.");
        if (prixUnitaireHt < 0)
            throw new ArgumentException($"Ligne {ordre} : le prix ne peut pas être négatif.");
        if (!TauxAutorises.Contains(tauxTva))
            throw new ArgumentException($"Ligne {ordre} : taux de TVA 0, 7, 13 ou 19 %.");
        if (remise < 0)
            throw new ArgumentException($"Ligne {ordre} : la remise ne peut pas être négative.");
        var brut = Arrondi.Dinars(quantite * prixUnitaireHt);
        if (remise > brut)
            throw new ArgumentException($"Ligne {ordre} : la remise dépasse le montant de la ligne.");
        var ht = Arrondi.Dinars(brut - remise);
        var tva = Arrondi.Dinars(ht * tauxTva / 100m);
        return new LigneAchat
        {
            Id = Guid.NewGuid(), AchatId = achatId, Ordre = ordre, ProduitId = produitId, LigneCommandeId = ligneCommandeId,
            Libelle = Texte.Obligatoire(libelle, 160, $"Ligne {ordre} : indiquez ce qui a été acheté.", $"Ligne {ordre} : le libellé"),
            Quantite = quantite, PrixUnitaireHt = Arrondi.Dinars(prixUnitaireHt), TauxTva = tauxTva, Remise = Arrondi.Dinars(remise),
            TotalHt = ht, TotalTva = tva, TotalTtc = ht + tva,
        };
    }
}

public sealed record SaisieLigne(Guid? ProduitId, string? Libelle, decimal Quantite, decimal PrixUnitaireHt, decimal TauxTva, decimal Remise,
    Guid? LigneCommandeId = null);

/// <summary>Un achat : une facture ou un ticket fournisseur, avec ses lignes et ses justificatifs.</summary>
public class Achat
{
    public const int NoteMaximum = 500;
    public const int MotifMaximum = 300;
    public const int LignesMaximum = 60;

    /// <summary>Au-delà, un paiement en espèces expose à une amende fiscale (20 %, au moins 2 000 DT) : avertissement.</summary>
    public const decimal SeuilEspeces = 5000m;

    public Guid Id { get; private set; }
    public Guid? FournisseurId { get; private set; }
    public DateOnly Date { get; private set; }
    public string? NumeroFacture { get; private set; }
    public int CategorieId { get; private set; }
    public decimal TotalHt { get; private set; }
    public decimal TotalTva { get; private set; }
    public decimal Timbre { get; private set; }
    public decimal TotalTtc { get; private set; }

    /// <summary>Total imprimé sur la facture, pour comparer avec le calcul (facultatif).</summary>
    public decimal? TotalFacture { get; private set; }
    public PayePar PayePar { get; private set; }
    public Guid? EmployeId { get; private set; }
    public ModePaiement ModePaiement { get; private set; }

    /// <summary>Faux = facture à payer plus tard au fournisseur.</summary>
    public bool Paye { get; private set; } = true;
    public StatutAchat Statut { get; private set; }
    public string? Note { get; private set; }
    public Guid CreePar { get; private set; }
    public DateTimeOffset CreeLe { get; private set; }
    public Guid? ValidePar { get; private set; }
    public DateTimeOffset? ValideLe { get; private set; }
    public Guid? AnnulePar { get; private set; }
    public DateTimeOffset? AnnuleLe { get; private set; }
    public string? MotifAnnulation { get; private set; }

    /// <summary>Dépense de la caisse du jour créée quand l'achat est payé avec l'argent de la caisse.</summary>
    public Guid? DepenseId { get; private set; }

    public List<LigneAchat> Lignes { get; private set; } = [];

    /// <summary>Vrai quand le garage paie avec les espèces de la caisse : l'achat devient une dépense du jour.</summary>
    public bool SortDeLaCaisse => PayePar == PayePar.Garage && ModePaiement == ModePaiement.EspecesCaisse && Paye;

    /// <summary>Écart entre le total calculé et le total imprimé (null si non saisi).</summary>
    public decimal? Ecart => TotalFacture is { } f ? TotalTtc - f : null;

    private Achat() { }

    public static Achat Creer(Guid? fournisseurId, DateOnly date, string? numeroFacture, int categorieId, IReadOnlyList<SaisieLigne> lignes,
        decimal timbre, decimal? totalFacture, PayePar payePar, Guid? employeId, ModePaiement mode, bool paye, string? note, Guid par,
        DateTimeOffset le)
    {
        if (!Enum.IsDefined(payePar))
            throw new ArgumentException("Indiquez qui a payé.");
        if (!Enum.IsDefined(mode))
            throw new ArgumentException("Indiquez le mode de paiement.");
        if (payePar == PayePar.Employe && employeId is null)
            throw new ArgumentException("Choisissez l'employé qui a payé.");
        if (payePar != PayePar.Garage && mode == ModePaiement.EspecesCaisse)
            throw new ArgumentException("Payé de sa poche : choisissez espèces hors caisse, carte, virement ou chèque.");
        if (payePar != PayePar.Garage && !paye)
            throw new ArgumentException("Un achat payé de sa poche est forcément déjà payé.");
        if (lignes.Count == 0)
            throw new ArgumentException("Ajoutez au moins une ligne.");
        if (lignes.Count > LignesMaximum)
            throw new ArgumentException($"{LignesMaximum} lignes au maximum.");
        if (timbre < 0)
            throw new ArgumentException("Le timbre ne peut pas être négatif.");
        if (totalFacture is <= 0)
            throw new ArgumentException("Le total de la facture doit être positif.");

        var achat = new Achat
        {
            Id = Guid.NewGuid(), FournisseurId = fournisseurId, Date = date, NumeroFacture = NormaliserNumero(numeroFacture),
            CategorieId = categorieId, Timbre = Arrondi.Dinars(timbre), TotalFacture = totalFacture is { } t ? Arrondi.Dinars(t) : null,
            PayePar = payePar, EmployeId = payePar == PayePar.Employe ? employeId : null, ModePaiement = mode, Paye = paye,
            Statut = StatutAchat.AValider, Note = Texte.Facultatif(note, NoteMaximum, "La note"), CreePar = par, CreeLe = le,
        };
        for (var i = 0; i < lignes.Count; i++)
        {
            var l = lignes[i];
            achat.Lignes.Add(LigneAchat.Creer(achat.Id, i + 1, l.ProduitId, l.Libelle, l.Quantite, l.PrixUnitaireHt, l.TauxTva, l.Remise,
                l.LigneCommandeId));
        }
        achat.TotalHt = achat.Lignes.Sum(l => l.TotalHt);
        achat.TotalTva = achat.Lignes.Sum(l => l.TotalTva);
        achat.TotalTtc = achat.TotalHt + achat.TotalTva + achat.Timbre;
        return achat;
    }

    /// <summary>« fa-2026/015 » et « FA-2026/015 » sont le même numéro : comparaison sans espaces ni casse.</summary>
    public static string? NormaliserNumero(string? numero)
    {
        if (string.IsNullOrWhiteSpace(numero))
            return null;
        var n = string.Concat(numero.Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();
        return n.Length > 60 ? throw new ArgumentException("Le numéro de facture fait 60 caractères au maximum.") : n;
    }

    public void LierDepense(Guid depenseId) => DepenseId = depenseId;

    /// <summary>Facture « à payer » soldée par ses paiements au fournisseur (ou de nouveau à payer après l'annulation d'un paiement).</summary>
    public void ChangerEtatPaiement(bool paye)
    {
        if (PayePar != PayePar.Garage)
            throw new InvalidOperationException("Un achat payé de sa poche se règle par un remboursement.");
        Paye = paye;
    }

    public void Valider(Guid par, DateTimeOffset le)
    {
        if (Statut == StatutAchat.Annule)
            throw new InvalidOperationException("Cet achat est annulé.");
        Statut = StatutAchat.Valide;
        ValidePar = par;
        ValideLe = le;
    }

    public void Annuler(string? motif, Guid par, DateTimeOffset le)
    {
        if (Statut == StatutAchat.Annule)
            throw new InvalidOperationException("Cet achat est déjà annulé.");
        MotifAnnulation = Texte.Obligatoire(motif, MotifMaximum, "Expliquez pourquoi l'achat est annulé.", "Le motif");
        Statut = StatutAchat.Annule;
        AnnulePar = par;
        AnnuleLe = le;
    }
}

/// <summary>Facture, ticket ou autre justificatif d'un achat (photo ou PDF). Jamais supprimé.</summary>
public class PieceJointe
{
    public const long TailleMaximum = 10 * 1024 * 1024;
    public const int MaximumParAchat = 10;

    public Guid Id { get; set; }
    public Guid AchatId { get; set; }
    public string Fichier { get; set; } = "";
    public string TypeContenu { get; set; } = "";
    public long Octets { get; set; }

    /// <summary>SHA-256 en hexadécimal : le même fichier ne peut pas justifier deux achats.</summary>
    public string Empreinte { get; set; } = "";
    public Guid AjouteePar { get; set; }
    public DateTimeOffset AjouteeLe { get; set; }
}

internal static class Texte
{
    public static string Obligatoire(string? valeur, int maximum, string siVide, string nom)
    {
        if (string.IsNullOrWhiteSpace(valeur))
            throw new ArgumentException(siVide);
        var t = valeur.Trim();
        return t.Length > maximum ? throw new ArgumentException($"{nom} fait {maximum} caractères au maximum.") : t;
    }

    public static string? Facultatif(string? valeur, int maximum, string nom)
    {
        if (string.IsNullOrWhiteSpace(valeur))
            return null;
        var t = valeur.Trim();
        return t.Length > maximum ? throw new ArgumentException($"{nom} fait {maximum} caractères au maximum.") : t;
    }
}

public static class Arrondi
{
    public static decimal Dinars(decimal montant) => Math.Round(montant, 3, MidpointRounding.AwayFromZero);
    public static decimal Quantite(decimal quantite) => Math.Round(quantite, 3, MidpointRounding.AwayFromZero);
}

/// <summary>
/// Fiche de consommation : quantité d'un produit utilisée pour une voiture par un service du catalogue
/// (« Lavage complet » : 0,1 L de shampoing, soit 10 voitures par litre). Une ligne propre à une catégorie de véhicule
/// remplace la ligne « toutes catégories » du même produit.
/// </summary>
public class ConsommationService
{
    public const int NoteMaximum = 200;
    public const decimal QuantiteMaximum = 1000m;

    public Guid Id { get; private set; }
    public int ServiceId { get; private set; }
    public Guid ProduitId { get; private set; }

    /// <summary>null = toutes les catégories de véhicule.</summary>
    public int? CategorieVehiculeId { get; private set; }
    public decimal QuantiteParVoiture { get; private set; }
    public string? Note { get; private set; }

    private ConsommationService() { }

    public static ConsommationService Creer(int serviceId, Guid produitId, int? categorieVehiculeId, decimal quantiteParVoiture, string? note)
    {
        var c = new ConsommationService { Id = Guid.NewGuid(), ServiceId = serviceId, ProduitId = produitId, CategorieVehiculeId = categorieVehiculeId };
        c.Modifier(quantiteParVoiture, note);
        return c;
    }

    public void Modifier(decimal quantiteParVoiture, string? note)
    {
        var q = Arrondi.Quantite(quantiteParVoiture);
        if (q <= 0)
            throw new ArgumentException("Indiquez la quantité utilisée pour une voiture.");
        if (q > QuantiteMaximum)
            throw new ArgumentException("Quantité trop grande pour une seule voiture : vérifiez l'unité.");
        QuantiteParVoiture = q;
        Note = Texte.Facultatif(note, NoteMaximum, "La note");
    }

    /// <summary>
    /// Les quantités à sortir pour une voiture de cette catégorie : pour chaque produit, la ligne de la catégorie
    /// si elle existe, sinon la ligne « toutes catégories ».
    /// </summary>
    public static IReadOnlyList<ConsommationService> PourVoiture(IEnumerable<ConsommationService> fiche, int? categorieVehiculeId) =>
        fiche.GroupBy(c => c.ProduitId)
            .Select(g => g.FirstOrDefault(c => c.CategorieVehiculeId is not null && c.CategorieVehiculeId == categorieVehiculeId)
                         ?? g.FirstOrDefault(c => c.CategorieVehiculeId is null))
            .Where(c => c is not null)
            .Select(c => c!)
            .ToList();
}
