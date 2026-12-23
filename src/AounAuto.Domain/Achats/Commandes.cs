using System.Globalization;
using System.Text;

namespace AounAuto.Domain.Achats;

public enum StatutCommande
{
    /// <summary>Préparée (par l'appli ou l'équipe), à valider. Les lignes se modifient encore.</summary>
    AValider = 1,
    /// <summary>Validée, pas encore envoyée au fournisseur.</summary>
    Validee = 2,
    /// <summary>Envoyée au fournisseur, rien reçu.</summary>
    Envoyee = 3,
    /// <summary>Une partie est arrivée (achats enregistrés depuis la commande).</summary>
    RecueEnPartie = 4,
    /// <summary>Tout est arrivé, ou le reste ne viendra pas.</summary>
    Recue = 5,
    Annulee = 6,
}

/// <summary>Une ligne de commande : un produit suivi en stock, ou un libellé libre (pièce pour une voiture).</summary>
public class LigneCommande
{
    public const int LibelleMaximum = 160;
    public const decimal QuantiteMaximum = 100_000m;

    public Guid Id { get; private set; }
    public Guid CommandeId { get; private set; }
    public Guid? ProduitId { get; private set; }
    public string Libelle { get; private set; } = "";
    public decimal Quantite { get; private set; }

    /// <summary>Déjà reçu : somme des achats non annulés enregistrés depuis cette ligne.</summary>
    public decimal QuantiteRecue { get; private set; }

    /// <summary>Prix TTC d'une unité au dernier achat ; null = jamais acheté, prix à demander.</summary>
    public decimal? PrixEstime { get; private set; }

    /// <summary>Quantité calculée par l'appli : elle suit le stock tant que personne ne l'a modifiée.</summary>
    public bool Automatique { get; private set; }

    public decimal Reste => Math.Max(0, Quantite - QuantiteRecue);

    private LigneCommande() { }

    internal static LigneCommande Creer(Guid commandeId, Guid? produitId, string? libelle, decimal quantite, decimal? prixEstime, bool automatique)
    {
        var l = new LigneCommande
        {
            Id = Guid.NewGuid(), CommandeId = commandeId, ProduitId = produitId, PrixEstime = prixEstime, Automatique = automatique,
            Libelle = Texte.Obligatoire(libelle, LibelleMaximum, "Indiquez la pièce ou le produit à commander.", "Le libellé"),
        };
        l.Fixer(quantite);
        return l;
    }

    internal void Fixer(decimal quantite)
    {
        var q = Arrondi.Quantite(quantite);
        if (q <= 0)
            throw new ArgumentException("La quantité à commander doit être positive.");
        if (q > QuantiteMaximum)
            throw new ArgumentException("Quantité trop grande : vérifiez l'unité.");
        Quantite = q;
    }

    internal void Modifier(decimal quantite)
    {
        Fixer(quantite);
        Automatique = false;
    }

    internal void Recevoir(decimal total) => QuantiteRecue = total;
}

/// <summary>
/// Commande à un fournisseur : préparée quand un produit passe sous son seuil, validée par l'admin, envoyée, puis reçue.
/// Elle ne change jamais le stock : c'est l'achat enregistré à la livraison qui le fait.
/// </summary>
public class CommandeFournisseur
{
    public const int NoteMaximum = 300;
    public const int MotifMaximum = 300;
    public const int LignesMaximum = 60;

    public Guid Id { get; private set; }

    /// <summary>Numéro court à donner au fournisseur, tiré d'une séquence.</summary>
    public int Numero { get; private set; }

    /// <summary>null = les produits n'ont pas de fournisseur habituel : à choisir avant de valider.</summary>
    public Guid? FournisseurId { get; private set; }
    public StatutCommande Statut { get; private set; } = StatutCommande.AValider;
    public string? Note { get; private set; }

    /// <summary>null = préparée par l'appli.</summary>
    public Guid? CreePar { get; private set; }
    public DateTimeOffset CreeLe { get; private set; }
    public Guid? ValideePar { get; private set; }
    public DateTimeOffset? ValideeLe { get; private set; }
    public Guid? EnvoyeePar { get; private set; }
    public DateTimeOffset? EnvoyeeLe { get; private set; }

    /// <summary>Date annoncée par le fournisseur (facultatif).</summary>
    public DateOnly? LivraisonPrevue { get; private set; }
    public DateTimeOffset? TermineeLe { get; private set; }

    /// <summary>Motif de l'annulation, ou de la clôture d'une commande arrivée en partie.</summary>
    public string? Motif { get; private set; }

    /// <summary>Jeton de concurrence : validée et modifiée au même instant, une seule des deux passe.</summary>
    public int Version { get; private set; }
    public List<LigneCommande> Lignes { get; private set; } = [];

    /// <summary>Marchandise attendue : un produit déjà commandé n'est pas proposé une deuxième fois.</summary>
    public bool EnCours => Statut is StatutCommande.AValider or StatutCommande.Validee or StatutCommande.Envoyee or StatutCommande.RecueEnPartie;

    /// <summary>L'achat de la livraison peut être enregistré (le garage a pu aller chercher les pièces sans noter l'envoi).</summary>
    public bool PeutRecevoir => Statut is StatutCommande.Validee or StatutCommande.Envoyee or StatutCommande.RecueEnPartie;

    /// <summary>Total TTC estimé des lignes dont le prix est connu.</summary>
    public decimal TotalEstime => Arrondi.Dinars(Lignes.Sum(l => l.Quantite * (l.PrixEstime ?? 0)));

    private CommandeFournisseur() { }

    public static CommandeFournisseur Creer(Guid? fournisseurId, Guid? par, DateTimeOffset le) =>
        new() { Id = Guid.NewGuid(), FournisseurId = fournisseurId, CreePar = par, CreeLe = le };

    /// <summary>Ajoute une ligne ; un produit déjà présent voit sa quantité remplacée par la plus grande des deux.</summary>
    public LigneCommande Ajouter(Guid? produitId, string? libelle, decimal quantite, decimal? prixEstime, bool automatique)
    {
        ExigerModifiable();
        if (produitId is not null && Lignes.FirstOrDefault(l => l.ProduitId == produitId) is { } deja)
        {
            var q = Math.Max(deja.Quantite, Arrondi.Quantite(quantite));
            if (automatique)
                deja.Fixer(q);
            else
                deja.Modifier(q);
            Version++;
            return deja;
        }
        if (Lignes.Count >= LignesMaximum)
            throw new ArgumentException($"{LignesMaximum} lignes au maximum par commande.");
        var ligne = LigneCommande.Creer(Id, produitId, libelle, quantite, prixEstime, automatique);
        Lignes.Add(ligne);
        Version++;
        return ligne;
    }

    public void ModifierQuantite(Guid ligneId, decimal quantite)
    {
        ExigerModifiable();
        Ligne(ligneId).Modifier(quantite);
        Version++;
    }

    /// <summary>L'appli met à jour une quantité que personne n'a touchée (le stock a encore baissé).</summary>
    public void Recalculer(Guid ligneId, decimal quantite)
    {
        var ligne = Ligne(ligneId);
        if (Statut != StatutCommande.AValider || !ligne.Automatique || ligne.Quantite == Arrondi.Quantite(quantite))
            return;
        ligne.Fixer(quantite);
        Version++;
    }

    public LigneCommande Retirer(Guid ligneId)
    {
        ExigerModifiable();
        var ligne = Ligne(ligneId);
        Lignes.Remove(ligne);
        Version++;
        return ligne;
    }

    public void Annoter(string? note)
    {
        ExigerModifiable();
        Note = Texte.Facultatif(note, NoteMaximum, "La note");
        Version++;
    }

    public void Valider(Guid par, DateTimeOffset le)
    {
        ExigerModifiable();
        if (FournisseurId is null)
            throw new InvalidOperationException("Choisissez d'abord le fournisseur de chaque produit.");
        if (Lignes.Count == 0)
            throw new InvalidOperationException("Cette commande est vide.");
        Statut = StatutCommande.Validee;
        ValideePar = par;
        ValideeLe = le;
        Version++;
    }

    public void MarquerEnvoyee(DateOnly? livraisonPrevue, Guid par, DateTimeOffset le)
    {
        if (Statut != StatutCommande.Validee)
            throw new InvalidOperationException(Statut == StatutCommande.AValider
                ? "La commande doit d'abord être validée."
                : "Cette commande est déjà envoyée ou terminée.");
        Statut = StatutCommande.Envoyee;
        LivraisonPrevue = livraisonPrevue;
        EnvoyeePar = par;
        EnvoyeeLe = le;
        Version++;
    }

    /// <summary>
    /// Reçu par ligne, recalculé depuis les achats non annulés. Une commande annulée ne change plus ;
    /// une commande dont le reste a été abandonné reste terminée.
    /// </summary>
    public void MettreAJourReception(IReadOnlyDictionary<Guid, decimal> recuParLigne, DateTimeOffset le)
    {
        if (Statut is StatutCommande.AValider or StatutCommande.Annulee)
            return;
        foreach (var l in Lignes)
            l.Recevoir(recuParLigne.GetValueOrDefault(l.Id));
        Version++;
        if (Statut == StatutCommande.Recue && Motif is not null)
            return;
        Statut = Lignes.All(l => l.Reste == 0) ? StatutCommande.Recue
            : Lignes.Any(l => l.QuantiteRecue > 0) ? StatutCommande.RecueEnPartie
            : EnvoyeeLe is null ? StatutCommande.Validee
            : StatutCommande.Envoyee;
        TermineeLe = Statut == StatutCommande.Recue ? TermineeLe ?? le : null;
    }

    /// <summary>Le reste d'une commande arrivée en partie ne viendra pas.</summary>
    public void Clore(string? motif, DateTimeOffset le)
    {
        if (Statut != StatutCommande.RecueEnPartie)
            throw new InvalidOperationException("Seule une commande arrivée en partie se termine ainsi.");
        Motif = Texte.Obligatoire(motif, MotifMaximum, "Expliquez pourquoi le reste ne viendra pas.", "Le motif");
        Statut = StatutCommande.Recue;
        TermineeLe = le;
        Version++;
    }

    public void Annuler(string? motif, DateTimeOffset le)
    {
        if (Statut is not (StatutCommande.AValider or StatutCommande.Validee or StatutCommande.Envoyee))
            throw new InvalidOperationException(Statut == StatutCommande.RecueEnPartie
                ? "Une partie est déjà arrivée : terminez la commande au lieu de l'annuler."
                : "Cette commande est déjà terminée.");
        Motif = Texte.Obligatoire(motif, MotifMaximum, "Expliquez pourquoi la commande est annulée.", "Le motif");
        Statut = StatutCommande.Annulee;
        TermineeLe = le;
        Version++;
    }

    /// <summary>Message prêt à envoyer au fournisseur. Aucun prix : c'est au fournisseur de confirmer le sien.</summary>
    public string MessageFournisseur(string garage, IReadOnlyDictionary<Guid, Produit> produits)
    {
        var texte = new StringBuilder().Append($"Bonjour, ici {garage}. Je souhaite commander (commande n° {Numero}) :");
        foreach (var l in Lignes.OrderBy(l => l.Libelle, StringComparer.OrdinalIgnoreCase))
        {
            var p = l.ProduitId is { } id ? produits.GetValueOrDefault(id) : null;
            var unite = p?.Unite switch
            {
                UniteProduit.Litre => " L", UniteProduit.Kilogramme => " kg", UniteProduit.Metre => " m", _ => "",
            };
            texte.Append($"\n- {l.Quantite.ToString("0.###", CultureInfo.InvariantCulture).Replace('.', ',')}{unite} x {l.Libelle}");
            if (p?.Marque is { } marque)
                texte.Append($", {marque}");
            if (p?.Reference is { } reference)
                texte.Append($", réf. {reference}");
        }
        if (Note is { } note)
            texte.Append('\n').Append(note);
        return texte.Append("\nMerci de me confirmer la disponibilité, le prix et le délai.").ToString();
    }

    private LigneCommande Ligne(Guid id) =>
        Lignes.FirstOrDefault(l => l.Id == id) ?? throw new ArgumentException("Cette ligne n'est plus dans la commande.");

    private void ExigerModifiable()
    {
        if (Statut != StatutCommande.AValider)
            throw new InvalidOperationException("Cette commande est déjà validée ou terminée : elle ne se modifie plus.");
    }
}

/// <summary>Combien commander quand un produit est sous son seuil.</summary>
public static class QuantiteACommander
{
    /// <summary>
    /// La quantité habituelle de la fiche produit si elle est réglée, sinon de quoi remonter au double du seuil.
    /// La commande ramène toujours le stock au-dessus du seuil ; les pièces se commandent entières.
    /// </summary>
    public static decimal Pour(Produit p)
    {
        var seuil = p.SeuilMinimum ?? 0;
        var stock = Math.Max(0, p.Quantite);
        var entier = p.Unite == UniteProduit.Piece;
        decimal quantite;
        if (p.QuantiteCommande is { } habituelle)
        {
            // Plusieurs lots (bidons, cartons) si un seul ne suffit pas à repasser au-dessus du seuil.
            var lots = Math.Floor((seuil - stock) / habituelle) + 1;
            quantite = habituelle * Math.Max(1, lots);
        }
        else
            quantite = Math.Max(2 * seuil - stock, 0);
        if (quantite <= 0)
            quantite = 1;
        return entier ? Math.Ceiling(quantite) : Arrondi.Quantite(quantite);
    }
}
