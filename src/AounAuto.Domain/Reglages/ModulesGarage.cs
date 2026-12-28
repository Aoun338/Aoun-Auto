using AounAuto.Domain.Catalogue;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Garage;

namespace AounAuto.Domain.Reglages;

/// <summary>Une activité (lavage, vidange…) ou un module (caisse, stock…) que l'on allume ou éteint pour tout le garage.</summary>
/// <param name="Droits">Accès de <see cref="Modules"/> qui disparaissent quand le module est éteint.</param>
public sealed record ElementGarage(string Cle, string Nom, string Description, string Groupe, string[] Droits);

/// <summary>
/// L'appli contient tout ; chaque garage n'allume que ce dont il a besoin (page « Modules du garage »). C'est le premier filtre :
/// un module éteint n'existe pour personne, admin compris ; ensuite « Accès des profils » dit qui voit les modules allumés.
/// Éteindre ne supprime rien : tout revient quand on rallume.
/// L'état est gardé dans FeatureFlags sous la clé « module:… » ; pas de ligne = allumé. Un nouvel accès de <see cref="Modules"/>
/// a donc tout de suite son interrupteur, sans rien ajouter ici ; il ne reste qu'à le regrouper si besoin.
/// </summary>
public static class ModulesGarage
{
    public const string PrefixeCle = "module:";
    public const string GroupeActivites = "Activités du garage";
    public const string GroupeModules = "Modules";

    // Activités
    public const string Lavage = "lavage";
    public const string Detailing = "detailing";
    public const string Vidange = "vidange";
    public const string Mecanique = "mecanique";

    // Modules qui ne portent pas le nom d'un accès, ou qui en regroupent plusieurs.
    public const string Offres = "offres";
    public const string AchatsStock = "achats-stock";
    public const string Postes = "postes";

    private static readonly (string Cle, Categorie Categorie)[] CategoriesActivites =
        [(Lavage, Categorie.Lavage), (Detailing, Categorie.Detailing), (Vidange, Categorie.Vidange), (Mecanique, Categorie.Mecanique)];

    /// <summary>L'atelier est le cœur de l'appli : sans lui, plus rien ne fonctionne.</summary>
    private static readonly string[] ToujoursAllumes = [Modules.Atelier];

    private static readonly ElementGarage[] Regroupes =
    [
        new(Lavage, "Lavage", "Prestations de lavage", GroupeActivites, []),
        new(Detailing, "Detailing", "Polissage, céramique, nettoyage en profondeur", GroupeActivites, []),
        new(Vidange, "Vidange", "Vidange et filtres", GroupeActivites, []),
        new(Mecanique, "Mécanique", "Diagnostic, freins et autres réparations", GroupeActivites, []),
        new(Postes, "Mon poste", "L'écran des lavagistes et techniciens : leurs voitures, sans les montants", GroupeModules,
            [Modules.Postes, Modules.AccesMecanique]),
        new(AchatsStock, "Achats et stock", "Factures fournisseurs, stock, remboursements, produits utilisés par voiture", GroupeModules,
            [.. Modules.Tous.Where(m => m.Groupe == Modules.GroupeAchats).Select(m => m.Cle)]),
        new(Offres, "Offres et fidélité", "Carte fidélité, bons, promos et messages d'anniversaire", GroupeModules, []),
    ];

    public static readonly IReadOnlyList<ElementGarage> Tous = Construire();

    private static List<ElementGarage> Construire()
    {
        var regroupes = Regroupes.SelectMany(e => e.Droits).Concat(ToujoursAllumes).ToHashSet();
        return
        [
            .. Regroupes.Where(e => e.Groupe == GroupeActivites),
            .. Modules.Tous.Where(m => !regroupes.Contains(m.Cle)).Select(m => new ElementGarage(m.Cle, m.Nom, m.Description, GroupeModules, [m.Cle])),
            .. Regroupes.Where(e => e.Groupe != GroupeActivites),
        ];
    }

    public static bool Existe(string? cle) => Tous.Any(e => e.Cle == cle);

    internal static Categorie[] Categories(Func<string, bool> actif) =>
        [.. CategoriesActivites.Where(a => actif(a.Cle)).Select(a => a.Categorie)];
}

/// <summary>Ce qui est allumé dans ce garage.</summary>
public sealed class EtatModules
{
    private readonly HashSet<string> _eteints;

    /// <param name="eteints">Clés de <see cref="ModulesGarage"/>, sans préfixe.</param>
    public EtatModules(IEnumerable<string> eteints)
    {
        _eteints = [.. eteints];
        Categories = ModulesGarage.Categories(Actif);
        Postes = [.. new[] { TypePoste.Lavage, TypePoste.Detailing, TypePoste.Mecanique }
            .Where(p => Categories.Any(c => Garage.Postes.Pour(c) == p))];
    }

    /// <summary>Catégories de services proposées.</summary>
    public Categorie[] Categories { get; }

    /// <summary>Postes utilisés, dans l'ordre des écrans. La vidange se fait sur le poste mécanique.</summary>
    public TypePoste[] Postes { get; }

    public bool Actif(string cle) => !_eteints.Contains(cle);

    /// <summary>L'accès d'un profil dépend d'un module allumé. L'accès mécanique demande aussi un poste mécanique.</summary>
    public bool DroitOuvert(string droit) =>
        (droit != Modules.AccesMecanique || Postes.Contains(TypePoste.Mecanique))
        && (ModulesGarage.Tous.FirstOrDefault(e => e.Droits.Contains(droit)) is not { } module || Actif(module.Cle));

    /// <summary>Nom du poste pour ce garage : « Vidange » quand le poste mécanique ne fait que des vidanges.</summary>
    public string NomPoste(TypePoste poste) => poste switch
    {
        TypePoste.Lavage => "Lavage",
        TypePoste.Detailing => "Detailing",
        _ => Actif(ModulesGarage.Vidange) && !Actif(ModulesGarage.Mecanique) ? "Vidange" : "Mécanique",
    };

    /// <summary>Noms des activités proposées : « Lavage », « Detailing », « Vidange ».</summary>
    public IReadOnlyList<string> NomsActivites() =>
        [.. ModulesGarage.Tous.Where(e => e.Groupe == ModulesGarage.GroupeActivites && Actif(e.Cle)).Select(e => e.Nom)];

    /// <summary>L'état après ce changement, pour le vérifier avant de l'enregistrer.</summary>
    public EtatModules Avec(string cle, bool actif) => new(actif ? _eteints.Where(e => e != cle) : _eteints.Append(cle));
}
