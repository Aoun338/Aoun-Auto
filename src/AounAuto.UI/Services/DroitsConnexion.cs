namespace AounAuto.UI.Services;

/// <summary>
/// Les modules ouverts au profil connecté (réglés par l'admin), lus une fois par connexion.
/// Les clés sont celles de l'API (<c>AounAuto.Domain.Comptes.Modules</c>).
/// </summary>
public sealed class DroitsConnexion(ClientApi api)
{
    private Task<HashSet<string>>? _modules;

    public Task<HashSet<string>> ModulesAsync() => _modules ??= ChargerAsync();

    /// <summary>Connexion ou déconnexion : les modules seront relus (appelé par la mise en page).</summary>
    public void Oublier() => _modules = null;

    private async Task<HashSet<string>> ChargerAsync()
    {
        try
        {
            return (await api.MesModulesAsync() ?? []).ToHashSet();
        }
        catch (ErreurApi)
        {
            _modules = null; // nouvel essai à la prochaine page
            return [];
        }
    }

    /// <summary>Module dont dépend une page, d'après son adresse (« a|b » : l'un des deux suffit) ; null = page sans module (accueil, pages de l'admin…).</summary>
    public static string? ModuleDe(string chemin)
    {
        if (chemin == "/matin") return "matin";
        if (chemin == "/rendez-vous") return "rendez-vous";
        if (chemin == "/messages" || chemin.StartsWith("/messages/")) return "messages";
        if (chemin == "/atelier" || chemin.StartsWith("/atelier/") || chemin == "/vehicules" || chemin.StartsWith("/vehicules/")) return "atelier";
        if (chemin == "/caisse") return "caisse";
        if (chemin == "/personnel") return "personnel";
        if (chemin == "/routines") return "routines";
        if (chemin == "/poste" || chemin.StartsWith("/poste/")) return "postes";
        if (chemin == "/qualite") return "qualite";
        // Un technicien contrôle la vidange d'un collègue ; l'API vérifie voiture par voiture.
        if (chemin.StartsWith("/qualite/") && chemin != "/qualite/points") return "qualite|postes";
        if (chemin == "/acces-mecanique") return "acces-mecanique";
        if (chemin == "/achats/tableau-de-bord") return "achats-tous";
        if (chemin == "/achats" || chemin.StartsWith("/achats/")) return "achats";
        if (chemin.StartsWith("/stock/voitures/")) return "stock-sortir";
        if (chemin == "/stock" || chemin.StartsWith("/stock/")) return "stock";
        if (chemin == "/fournisseurs") return "produits-fournisseurs";
        if (chemin == "/remboursements") return "achats";
        return null;
    }
}
