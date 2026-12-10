namespace AounAuto.Domain.Catalogue;

/// <summary>
/// Catégorie (taille de carrosserie) d'un véhicule : le prix d'une prestation en dépend.
/// Liste en base, modifiable par l'admin (renommer, réordonner, désactiver, ajouter).
/// </summary>
public class CategorieVehicule
{
    /// <summary>Illustrations SVG connues de l'interface ; une clé inconnue retombe sur « berline ».</summary>
    public static readonly IReadOnlyList<string> Silhouettes = ["citadine", "compacte", "berline", "suv", "grand-suv", "utilitaire"];

    public int Id { get; private set; }
    public string Nom { get; private set; } = "";
    public string Silhouette { get; private set; } = "berline";
    public int Ordre { get; private set; }
    public bool Actif { get; private set; } = true;

    private CategorieVehicule() { }

    public static CategorieVehicule Creer(string nom, string silhouette, int ordre)
    {
        var categorie = new CategorieVehicule();
        categorie.Modifier(nom, silhouette, ordre, true);
        return categorie;
    }

    public void Modifier(string nom, string silhouette, int ordre, bool actif)
    {
        if (string.IsNullOrWhiteSpace(nom))
            throw new ArgumentException("Le nom de la catégorie est obligatoire.");
        Nom = nom.Trim();
        Silhouette = Silhouettes.Contains(silhouette) ? silhouette : "berline";
        Ordre = ordre;
        Actif = actif;
    }
}

/// <summary>Modèle de référence (marque + modèle) rangé dans une catégorie, avec une photo d'illustration facultative.</summary>
public class ModeleVehicule
{
    public int Id { get; set; }
    public string Marque { get; set; } = "";
    public string Modele { get; set; } = "";
    public int CategorieVehiculeId { get; set; }
    public CategorieVehicule Categorie { get; set; } = null!;

    /// <summary>Chemin de la photo d'illustration (sans extension de taille), ex. « img/vehicules/bmw-serie-3 » ; null = silhouette.</summary>
    public string? Photo { get; set; }

    public string NomComplet => $"{Marque} {Modele}";
}

/// <summary>
/// Une cellule de la grille prestation × catégorie. Pas de cellule = « prix à confirmer ».
/// </summary>
public class TarifService
{
    public int Id { get; private set; }
    public int ServiceId { get; private set; }
    public int CategorieVehiculeId { get; private set; }

    /// <summary>Prix TTC en dinars (3 décimales) ; null quand la cellule est « sur devis ».</summary>
    public decimal? PrixTtc { get; private set; }

    public bool SurDevis { get; private set; }

    private TarifService() { }

    public static TarifService Prix(int serviceId, int categorieId, decimal prixTtc)
    {
        var tarif = new TarifService { ServiceId = serviceId, CategorieVehiculeId = categorieId };
        tarif.DefinirPrix(prixTtc);
        return tarif;
    }

    public static TarifService SurDevisPour(int serviceId, int categorieId) =>
        new() { ServiceId = serviceId, CategorieVehiculeId = categorieId, SurDevis = true };

    public void DefinirPrix(decimal prixTtc)
    {
        if (prixTtc < 0)
            throw new ArgumentException("Un prix ne peut pas être négatif.");
        PrixTtc = Math.Round(prixTtc, 3, MidpointRounding.AwayFromZero);
        SurDevis = false;
    }

    public void DefinirSurDevis()
    {
        PrixTtc = null;
        SurDevis = true;
    }
}

public enum StatutTarif
{
    /// <summary>Un prix est fixé pour cette prestation et cette catégorie.</summary>
    Prix = 1,

    /// <summary>Le garage fait un devis.</summary>
    SurDevis = 2,

    /// <summary>Le prix n'est pas encore fixé (ou la catégorie du véhicule est inconnue).</summary>
    AConfirmer = 3,
}

public readonly record struct ResultatTarif(StatutTarif Statut, decimal? PrixTtc);

/// <summary>Règle de prix : seule source de vérité, appliquée côté serveur.</summary>
public static class GrilleTarifaire
{
    public static ResultatTarif Calculer(Service service, CategorieVehicule? categorie, IEnumerable<TarifService> tarifs)
    {
        // Un service « sur devis » (ni forfait ni prix) le reste quelle que soit la taille du véhicule.
        if (!service.EstForfait && service.PrixTtc is null)
            return new(StatutTarif.SurDevis, null);
        if (categorie is null || !categorie.Actif)
            return new(StatutTarif.AConfirmer, null);

        var cellule = tarifs.FirstOrDefault(t => t.ServiceId == service.Id && t.CategorieVehiculeId == categorie.Id);
        return cellule switch
        {
            null => new(StatutTarif.AConfirmer, null),
            { SurDevis: true } => new(StatutTarif.SurDevis, null),
            { PrixTtc: { } prix } => new(StatutTarif.Prix, prix),
            _ => new(StatutTarif.AConfirmer, null),
        };
    }
}

/// <summary>Reconnaît un modèle de référence dans le texte saisi au comptoir (« vw golf 8 gti » → Golf 8).</summary>
public static class ReconnaissanceModele
{
    public static ModeleVehicule? Trouver(string? saisie, IEnumerable<ModeleVehicule> modeles)
    {
        if (string.IsNullOrWhiteSpace(saisie))
            return null;
        var texte = $" {Normaliser(saisie)} ";
        return modeles.FirstOrDefault(m => texte.Contains($" {Normaliser(m.Modele)} ", StringComparison.Ordinal));
    }

    // Table d'accents fixe (TexteSimple) : marche aussi sans cultures (Docker, tests).
    private static string Normaliser(string texte) =>
        string.Join(' ', new string(Commun.TexteSimple.Simplifier(texte).Select(c => char.IsLetterOrDigit(c) ? c : ' ').ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
