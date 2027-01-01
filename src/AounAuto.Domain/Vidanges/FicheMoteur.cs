using AounAuto.Domain.Travail;

namespace AounAuto.Domain.Vidanges;

public enum TypeCarburant
{
    Essence = 1,
    Diesel = 2,
}

public enum TypeFiltreHuile
{
    /// <summary>Pas encore connu : le technicien regarde sur la voiture.</summary>
    Inconnu = 0,
    /// <summary>Élément en papier dans un boîtier fermé par un couvercle, souvent en plastique : il faut la bonne douille.</summary>
    Cartouche = 1,
    /// <summary>Filtre métallique complet, vissé sur le moteur.</summary>
    Visse = 2,
}

/// <summary>
/// Tout ce qu'il faut savoir pour vidanger un moteur. Un champ vide veut dire « pas trouvé » : l'appli le dit, elle n'invente rien.
/// Recopié sur chaque voiture au moment de la vidange, comme preuve.
/// </summary>
public class ValeursVidange
{
    public const int CourtMaximum = 60, TexteMaximum = 300;
    /// <summary>Au-delà, c'est une faute de frappe pour les voitures et utilitaires légers du garage.</summary>
    public const decimal LitresMaximum = 15m;

    /// <summary>« 5W-30 ».</summary>
    public string? Viscosite { get; private set; }
    /// <summary>Norme du constructeur écrite sur le bidon (« RN0720 »). La viscosité seule ne suffit pas.</summary>
    public string? Norme { get; private set; }
    /// <summary>Litres avec changement de filtre.</summary>
    public decimal? Litres { get; private set; }
    /// <summary>Ce qui fait varier la quantité (deux carters possibles, sources qui ne disent pas la même chose).</summary>
    public string? NoteLitres { get; private set; }
    /// <summary>D'où vient la quantité ; null si elle n'est pas connue. C'est la donnée qui peut abîmer un moteur.</summary>
    public NiveauSource? NiveauLitres { get; private set; }

    public string? FiltreHuile { get; private set; }
    public string? FiltreAir { get; private set; }
    public string? FiltreHabitacle { get; private set; }
    public string? FiltreCarburant { get; private set; }

    public TypeFiltreHuile TypeFiltre { get; private set; }
    /// <summary>« Douille de 27 mm » pour un couvercle, « cloche ou sangle » pour un filtre vissé.</summary>
    public string? OutilFiltre { get; private set; }
    /// <summary>Couple en N·m ; pour un filtre vissé, laissé vide si le fabricant demande un serrage à la main.</summary>
    public decimal? CoupleFiltre { get; private set; }
    public string? OutilBouchon { get; private set; }
    public decimal? CoupleBouchon { get; private set; }
    /// <summary>Le joint du bouchon : « cuivre de 16 mm, neuf », « intégré au bouchon ».</summary>
    public string? JointBouchon { get; private set; }
    /// <summary>Autres outils, séparés par des virgules.</summary>
    public string? AutresOutils { get; private set; }
    /// <summary>Le piège de ce moteur, lu avant de commencer.</summary>
    public string? Attention { get; private set; }

    private ValeursVidange() { }

    public static ValeursVidange Vide() => new();

    public static ValeursVidange Creer(string? viscosite, string? norme, decimal? litres, string? noteLitres, string? filtreHuile, string? filtreAir,
        string? filtreHabitacle, string? filtreCarburant, TypeFiltreHuile typeFiltre, string? outilFiltre, decimal? coupleFiltre, string? outilBouchon,
        decimal? coupleBouchon, string? jointBouchon, string? autresOutils, string? attention, NiveauSource? niveauLitres = null)
    {
        if (litres is { } l && (l <= 0 || l > LitresMaximum))
            throw new ArgumentException($"La quantité d'huile doit être entre 0 et {LitresMaximum:0} litres.");
        if (coupleFiltre is <= 0 or > 200 || coupleBouchon is <= 0 or > 200)
            throw new ArgumentException("Un couple de serrage doit être entre 1 et 200 N·m.");
        if (!Enum.IsDefined(typeFiltre))
            throw new ArgumentException("Type de filtre inconnu.");
        if (niveauLitres is { } n && !Enum.IsDefined(n))
            throw new ArgumentException("Source de la quantité inconnue.");
        return new ValeursVidange
        {
            Viscosite = Textes.Facultatif(viscosite, CourtMaximum, "La viscosité")?.ToUpperInvariant(),
            Norme = Textes.Facultatif(norme, 120, "La norme"),
            Litres = litres,
            // Sans précision, une quantité n'est pas officielle.
            NiveauLitres = litres is null ? null : niveauLitres ?? NiveauSource.NonOfficiel,
            NoteLitres = Textes.Facultatif(noteLitres, TexteMaximum, "La note sur la quantité"),
            FiltreHuile = Textes.Facultatif(filtreHuile, CourtMaximum, "La référence du filtre à huile"),
            FiltreAir = Textes.Facultatif(filtreAir, CourtMaximum, "La référence du filtre à air"),
            FiltreHabitacle = Textes.Facultatif(filtreHabitacle, CourtMaximum, "La référence du filtre d'habitacle"),
            FiltreCarburant = Textes.Facultatif(filtreCarburant, CourtMaximum, "La référence du filtre à carburant"),
            TypeFiltre = typeFiltre,
            OutilFiltre = Textes.Facultatif(outilFiltre, 120, "L'outil du filtre"),
            CoupleFiltre = coupleFiltre,
            OutilBouchon = Textes.Facultatif(outilBouchon, 120, "L'outil du bouchon"),
            CoupleBouchon = coupleBouchon,
            JointBouchon = Textes.Facultatif(jointBouchon, 120, "Le joint du bouchon"),
            AutresOutils = Textes.Facultatif(autresOutils, TexteMaximum, "La liste des outils"),
            Attention = Textes.Facultatif(attention, 500, "Le point d'attention"),
        };
    }

    /// <summary>Copie : chaque voiture garde ses propres valeurs.</summary>
    public ValeursVidange Copier() => (ValeursVidange)MemberwiseClone();

    public bool MemesValeurs(ValeursVidange a) =>
        (Viscosite, Norme, Litres, NoteLitres, FiltreHuile, FiltreAir, FiltreHabitacle, FiltreCarburant)
            == (a.Viscosite, a.Norme, a.Litres, a.NoteLitres, a.FiltreHuile, a.FiltreAir, a.FiltreHabitacle, a.FiltreCarburant)
        && (TypeFiltre, OutilFiltre, CoupleFiltre, OutilBouchon, CoupleBouchon, JointBouchon, AutresOutils, Attention)
            == (a.TypeFiltre, a.OutilFiltre, a.CoupleFiltre, a.OutilBouchon, a.CoupleBouchon, a.JointBouchon, a.AutresOutils, a.Attention)
        && NiveauLitres == a.NiveauLitres;
}

/// <summary>
/// Fiche technique d'un moteur dans une voiture (« Dacia Dokker 1.5 dCi 90 »). L'admin ajoute les autres marques au fil du temps.
/// Une fiche venue d'internet reste « à vérifier » tant qu'un responsable n'a pas comparé ses valeurs au carnet de la voiture.
/// </summary>
public class FicheMoteur
{
    public int Id { get; private set; }
    public string Marque { get; private set; } = "";
    public string Modele { get; private set; } = "";
    public string Moteur { get; private set; } = "";
    /// <summary>« K9K », « DV6 » : il départage deux moteurs du même nom.</summary>
    public string? CodeMoteur { get; private set; }
    public TypeCarburant Carburant { get; private set; }
    public int? AnneeDebut { get; private set; }
    public int? AnneeFin { get; private set; }
    public ValeursVidange Valeurs { get; private set; } = ValeursVidange.Vide();
    /// <summary>D'où viennent les valeurs.</summary>
    public string? Sources { get; private set; }
    /// <summary>Ce que chaque source donne, avec son lien.</summary>
    public List<SourceFiche> SourcesLues { get; private set; } = [];
    public bool Actif { get; private set; } = true;
    public string? VerifieePar { get; private set; }
    public DateTimeOffset? VerifieeLe { get; private set; }

    public bool Verifiee => VerifieeLe is not null;
    public string Nom => NomComplet(Marque, Modele, Moteur);

    private FicheMoteur() { }

    public static FicheMoteur Creer(string? marque, string? modele, string? moteur, string? codeMoteur, TypeCarburant carburant, int? anneeDebut, int? anneeFin,
        ValeursVidange valeurs, string? sources)
    {
        var fiche = new FicheMoteur();
        fiche.Modifier(marque, modele, moteur, codeMoteur, carburant, anneeDebut, anneeFin, valeurs, sources, true);
        return fiche;
    }

    /// <summary>Changer une valeur technique ou la voiture concernée remet la fiche « à vérifier ».</summary>
    public void Modifier(string? marque, string? modele, string? moteur, string? codeMoteur, TypeCarburant carburant, int? anneeDebut, int? anneeFin,
        ValeursVidange valeurs, string? sources, bool actif)
    {
        if (!Enum.IsDefined(carburant))
            throw new ArgumentException("Choisissez essence ou diesel.");
        if (anneeDebut is < 1980 or > 2100 || anneeFin is < 1980 or > 2100 || anneeFin < anneeDebut)
            throw new ArgumentException("Vérifiez les années.");
        var avant = (Marque, Modele, Moteur, CodeMoteur, Carburant, AnneeDebut, AnneeFin);
        Marque = Textes.Obligatoire(marque, 60, "Indiquez la marque");
        Modele = Textes.Obligatoire(modele, 80, "Indiquez le modèle");
        Moteur = Textes.Obligatoire(moteur, 80, "Indiquez le moteur");
        CodeMoteur = Textes.Facultatif(codeMoteur, 60, "Le code moteur");
        Carburant = carburant;
        AnneeDebut = anneeDebut;
        AnneeFin = anneeFin;
        if (avant != (Marque, Modele, Moteur, CodeMoteur, Carburant, AnneeDebut, AnneeFin) || !Valeurs.MemesValeurs(valeurs))
            (VerifieePar, VerifieeLe) = (null, null);
        Valeurs = valeurs.Copier();
        Sources = Textes.Facultatif(sources, 1000, "Les sources");
        Actif = actif;
    }

    public void RemplacerSources(IEnumerable<SourceFiche> sources)
    {
        SourcesLues.Clear();
        SourcesLues.AddRange(sources);
    }

    public void Verifier(string? par, DateTimeOffset le)
    {
        if (Valeurs.Litres is null || Valeurs.Viscosite is null || Valeurs.Norme is null)
            throw new ArgumentException("Complétez d'abord l'huile, sa norme et la quantité.");
        (VerifieePar, VerifieeLe) = (Textes.Nom(par), le);
    }

    public static string NomComplet(string marque, string modele, string moteur) => $"{marque} {modele} {moteur}".Trim();
}
