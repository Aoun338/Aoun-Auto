using System.Globalization;
using System.Text.RegularExpressions;
using AounAuto.Domain.Travail;

namespace AounAuto.Domain.Vidanges;

/// <summary>
/// La vidange d'une voiture : le moteur choisi à la réception, les filtres demandés, les valeurs de la fiche recopiées,
/// puis ce que le technicien a vraiment mis.
/// </summary>
public class VidangePassage
{
    /// <summary>Écart avec la fiche à partir duquel l'appli demande de relire (un oubli ou une faute de frappe).</summary>
    public const decimal EcartLitres = 0.5m;

    public Guid PassageId { get; private set; }
    /// <summary>Null : ce moteur n'a pas encore de fiche.</summary>
    public int? FicheMoteurId { get; private set; }
    public string Moteur { get; private set; } = "";
    public TypeCarburant Carburant { get; private set; }
    /// <summary>La fiche avait été vérifiée par un responsable le jour de la vidange.</summary>
    public bool FicheVerifiee { get; private set; }
    public ValeursVidange Valeurs { get; private set; } = ValeursVidange.Vide();

    /// <summary>Le filtre à huile se change toujours ; les autres selon la demande du client.</summary>
    public bool AvecFiltreAir { get; private set; }
    public bool AvecFiltreHabitacle { get; private set; }
    public bool AvecFiltreCarburant { get; private set; }

    public decimal? LitresVerses { get; private set; }
    public string? HuileUtilisee { get; private set; }
    public string? FiltresPoses { get; private set; }
    public Guid? ParId { get; private set; }
    public string? Par { get; private set; }
    public DateTimeOffset? Le { get; private set; }

    public bool Remplie => LitresVerses is not null;

    private VidangePassage() { }

    public static VidangePassage Creer(Guid passageId) => new() { PassageId = passageId };

    /// <summary>Choisit le moteur dans les fiches, ou l'écrit à la main s'il n'y est pas encore.</summary>
    public void Choisir(FicheMoteur? fiche, string? moteurLibre, TypeCarburant? carburant, bool air, bool habitacle, bool filtreCarburant)
    {
        if (fiche is null)
        {
            if (carburant is not { } c || !Enum.IsDefined(c))
                throw new ArgumentException("Choisissez essence ou diesel.");
            Moteur = Textes.Obligatoire(moteurLibre, 200, "Écrivez la marque, le modèle et le moteur");
            Carburant = c;
        }
        else
        {
            Moteur = fiche.Nom;
            Carburant = fiche.Carburant;
        }
        FicheMoteurId = fiche?.Id;
        FicheVerifiee = fiche?.Verifiee == true;
        Valeurs = fiche?.Valeurs.Copier() ?? ValeursVidange.Vide();
        (AvecFiltreAir, AvecFiltreHabitacle, AvecFiltreCarburant) = (air, habitacle, filtreCarburant);
    }

    /// <summary>Ce que le technicien a mis dans la voiture ; null si la quantité est normale, sinon la question à lui poser.</summary>
    public string? Remplir(decimal? litres, string? huile, string? filtres, bool confirmer, Guid parId, string? par, DateTimeOffset le)
    {
        if (litres is not { } l || l <= 0 || l > ValeursVidange.LitresMaximum)
            throw new ArgumentException("Notez les litres d'huile versés.");
        var nomHuile = Textes.Obligatoire(huile, 120, "Notez l'huile versée (marque et viscosité)");
        var refs = Textes.Obligatoire(filtres, 300, "Notez la référence du filtre à huile posé");
        if (!confirmer && Valeurs.Litres is { } prevus && Math.Abs(prevus - l) > EcartLitres)
            return $"La fiche prévoit {Nombre(prevus)} L et vous notez {Nombre(l)} L. Vérifiez à la jauge, puis cochez « La quantité est juste ».";
        (LitresVerses, HuileUtilisee, FiltresPoses, ParId, Par, Le) = (l, nomHuile, refs, parId, Textes.Nom(par), le);
        return null;
    }

    public string ResumeTravaux()
    {
        var filtres = new List<string> { "filtre à huile" };
        if (AvecFiltreAir) filtres.Add("filtre à air");
        if (AvecFiltreHabitacle) filtres.Add("filtre d'habitacle");
        if (AvecFiltreCarburant) filtres.Add("filtre à carburant");
        return $"Vidange moteur, joint de bouchon neuf, {string.Join(", ", filtres)}";
    }

    public string ResumePieces() => $"Huile {HuileUtilisee} : {Nombre(LitresVerses ?? 0)} L. Filtres : {FiltresPoses}";

    public static string Nombre(decimal valeur) => valeur.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',');
}

/// <summary>
/// Écrit les vraies valeurs du moteur dans les étapes de la méthode. L'admin écrit « {litres} » dans une étape, le technicien lit « 4,5 L ».
/// Une étape qui parle d'un filtre non demandé, ou de l'autre type de filtre à huile, n'est pas montrée.
/// </summary>
public static partial class EtapesVidange
{
    /// <summary>Les repères utilisables dans une étape, avec ce qu'ils deviennent.</summary>
    public static readonly IReadOnlyList<(string Repere, string Role)> Reperes =
    [
        ("{huile}", "viscosité et norme"), ("{litres}", "quantité d'huile"), ("{filtre-huile}", "référence du filtre à huile"),
        ("{bouchon}", "outil du bouchon"), ("{couple-bouchon}", "couple du bouchon"), ("{joint}", "joint du bouchon"),
        ("{couvercle}", "outil du couvercle (moteurs à cartouche seulement)"), ("{filtre-visse}", "outil du filtre vissé (moteurs à filtre vissé seulement)"),
        ("{couple-filtre}", "serrage du filtre"), ("{outils}", "tous les outils"),
        ("{filtre-air}", "référence, étape cachée si non demandé"), ("{filtre-habitacle}", "référence, étape cachée si non demandé"),
        ("{filtre-carburant}", "référence, étape cachée si non demandé"),
    ];

    public static List<EtapeTravail> Personnaliser(IEnumerable<EtapeTravail> etapes, VidangePassage? vidange) =>
        etapes.Where(e => vidange is null || Concerne(e, vidange))
            // Filtre inconnu : les étapes des deux types sont montrées, celle qui ne va pas doit pouvoir être écartée.
            .Select(e => e.Avec(Remplacer(e.Libelle, vidange), e.Consigne is null ? null : Remplacer(e.Consigne, vidange),
                e.Securite && !((vidange is null || vidange.Valeurs.TypeFiltre == TypeFiltreHuile.Inconnu) && DependDuFiltre(e)))).ToList();

    private static bool DependDuFiltre(EtapeTravail e) => (e.Libelle + e.Consigne) is var t && (t.Contains("{couvercle}") || t.Contains("{filtre-visse}"));

    private static bool Concerne(EtapeTravail e, VidangePassage v)
    {
        var texte = e.Libelle + e.Consigne;
        return !(texte.Contains("{filtre-air}") && !v.AvecFiltreAir)
            && !(texte.Contains("{filtre-habitacle}") && !v.AvecFiltreHabitacle)
            && !(texte.Contains("{filtre-carburant}") && !v.AvecFiltreCarburant)
            && !(texte.Contains("{couvercle}") && v.Valeurs.TypeFiltre == TypeFiltreHuile.Visse)
            && !(texte.Contains("{filtre-visse}") && v.Valeurs.TypeFiltre == TypeFiltreHuile.Cartouche);
    }

    private static string Remplacer(string texte, VidangePassage? passage)
    {
        var v = passage?.Valeurs ?? ValeursVidange.Vide();
        return Repere().Replace(texte, m => m.Value switch
        {
            "{huile}" => Huile(v) ?? "huile du carnet constructeur",
            "{litres}" => v.Litres switch
            {
                null => "la quantité du carnet, à la jauge",
                { } l when passage!.FicheVerifiee => $"{VidangePassage.Nombre(l)} L",
                // Tant que personne n'a comparé au carnet, ce n'est pas un ordre : la jauge décide.
                { } l => $"environ {VidangePassage.Nombre(l)} L, à confirmer à la jauge",
            },
            "{filtre-huile}" => Reference(v.FiltreHuile),
            "{filtre-air}" => Reference(v.FiltreAir),
            "{filtre-habitacle}" => Reference(v.FiltreHabitacle),
            "{filtre-carburant}" => Reference(v.FiltreCarburant),
            "{bouchon}" => v.OutilBouchon ?? "la clé exacte",
            "{couple-bouchon}" => v.CoupleBouchon is { } c ? $"{VidangePassage.Nombre(c)} N·m" : "au couple du constructeur",
            "{joint}" => v.JointBouchon ?? "neuf, de la bonne taille",
            "{couvercle}" => v.OutilFiltre ?? "la douille exacte",
            "{filtre-visse}" => v.OutilFiltre ?? "la cloche ou la sangle",
            "{couple-filtre}" => v.CoupleFiltre is { } c ? $"{VidangePassage.Nombre(c)} N·m"
                : v.TypeFiltre == TypeFiltreHuile.Visse ? "à la main, comme écrit sur le filtre" : "au couple écrit sur le couvercle",
            "{outils}" => string.Join(", ", Outils(v)),
            _ => m.Value,
        });
    }

    public static string? Huile(ValeursVidange v) => v.Viscosite is null && v.Norme is null ? null : $"{v.Viscosite} {v.Norme}".Trim();

    private static string Reference(string? reference) => reference is null ? "référence à chercher au catalogue" : $"MISFAT {reference}";

    /// <summary>Ce qu'il faut poser à côté de la voiture avant de commencer.</summary>
    public static List<string> Outils(ValeursVidange v)
    {
        var outils = new List<string>
        {
            $"Bouchon de vidange : {v.OutilBouchon ?? "clé à vérifier sur la voiture"}",
            v.TypeFiltre switch
            {
                TypeFiltreHuile.Cartouche => $"Couvercle du filtre : {v.OutilFiltre ?? "douille à vérifier sur la voiture"}",
                TypeFiltreHuile.Visse => $"Filtre vissé : {v.OutilFiltre ?? "cloche ou sangle"}",
                _ => "Filtre à huile : outil à vérifier sur la voiture",
            },
            "Clé dynamométrique",
        };
        outils.AddRange((v.AutresOutils ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
        return outils;
    }

    [GeneratedRegex(@"\{[a-z-]+\}")]
    private static partial Regex Repere();
}
