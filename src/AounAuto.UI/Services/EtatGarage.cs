namespace AounAuto.UI.Services;

/// <summary>
/// Ce que ce garage utilise : activités, modules et postes allumés sur « Modules du garage ».
/// Chargé par la mise en page avant le premier écran, relu quand l'admin change un module.
/// </summary>
public sealed class EtatGarage(ClientApi api)
{
    private static readonly PosteGarage[] TousLesPostes = [new("Lavage", "Lavage"), new("Detailing", "Detailing"), new("Mecanique", "Mécanique")];

    private GarageAffiche? _garage;

    /// <summary>Un module, une couleur ou une image vient de changer.</summary>
    public event Action? Change;

    public async Task ChargerAsync()
    {
        try
        {
            _garage = await api.GarageAsync() ?? _garage;
        }
        catch (Exception e) when (e is ErreurApi or HttpRequestException)
        {
            // Sans réponse, tout reste affiché : l'API refuse de toute façon ce qui est éteint.
        }
    }

    public async Task RechargerAsync()
    {
        await ChargerAsync();
        Change?.Invoke();
    }

    public string Nom => _garage?.Nom ?? "Garage";

    /// <summary>« Lavage, detailing et vidange ».</summary>
    public string Activites
    {
        get
        {
            var noms = (_garage?.Activites ?? []).Select((a, i) => i == 0 ? a : a.ToLowerInvariant()).ToArray();
            return noms.Length < 2 ? string.Concat(noms) : $"{string.Join(", ", noms[..^1])} et {noms[^1]}";
        }
    }

    public CouleursGarage? Couleurs => _garage?.Identite?.Couleurs;

    /// <summary>Image envoyée par l'admin pour cet emplacement, ou null.</summary>
    public string? Image(string emplacement) => _garage?.Identite?.Images.GetValueOrDefault(emplacement);

    /// <summary>Logo pour fond sombre ; null = écrire le nom. Le logo fourni avec l'appli ne sert qu'à Aoun Auto.</summary>
    public string? Logo => Image("logo") ?? (_garage?.Identite?.AounAuto == true ? "img/logo/aoun-auto-logo-fond-sombre.svg" : null);

    /// <summary>Variables CSS (app.css) remplacées par les couleurs du garage.</summary>
    public string? StyleCouleurs
    {
        get
        {
            if (Couleurs is not { } c)
                return null;
            var variables = new (string Nom, string? Valeur)[]
            {
                ("nuit", c.Barre), ("primaire", c.BarreClaire), ("action", c.Action), ("action-fonce", c.ActionFonce), ("action-texte", c.ActionTexte),
            };
            return ":root{" + string.Concat(variables.Where(v => v.Valeur is not null).Select(v => $"--aa-{v.Nom}:{v.Valeur} !important;")) + "}";
        }
    }

    public bool Actif(string module) => _garage is null || _garage.Modules.Contains(module);

    /// <summary>Postes utilisés par ce garage, avec leur nom (« Vidange » pour le poste mécanique d'un garage sans mécanique).</summary>
    public IReadOnlyList<PosteGarage> Postes => _garage?.Postes ?? TousLesPostes;

    public bool PosteActif(string poste) => Postes.Any(p => p.Cle == poste);

    /// <summary>Les postes à proposer, plus celui déjà enregistré même s'il n'est plus utilisé : il ne disparaît pas de l'écran.</summary>
    public IEnumerable<PosteGarage> PostesAvec(params string?[] enregistres) => TousLesPostes
        .Where(p => PosteActif(p.Cle) || enregistres.Contains(p.Cle)).Select(p => new PosteGarage(p.Cle, NomPoste(p.Cle)));

    /// <summary>Nom d'un poste, d'une catégorie de service ou d'une colonne de caisse.</summary>
    public string NomPoste(string poste) =>
        Postes.Concat(TousLesPostes).FirstOrDefault(p => p.Cle == poste)?.Nom ?? poste;

    public string NomPosteMinuscule(string poste) => NomPoste(poste).ToLowerInvariant();

    /// <summary>Module dont dépend une page de l'admin qui n'a pas d'accès par profil ; null = page toujours là.</summary>
    public static string? ModuleDe(string chemin) => chemin switch
    {
        "/offres" => "offres",
        "/demandes" => "caisse",
        "/qualite/points" => "qualite",
        _ => null,
    };
}
