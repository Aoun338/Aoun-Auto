using System.Text.Json;
using AounAuto.Infrastructure.Agent;
using AounAuto.Infrastructure.WhatsApp;

namespace AounAuto.Tests.Agent;

/// <summary>Modèle d'agent scripté : chaque appel exécute l'étape suivante du script.</summary>
public sealed class ModeleFactice(params Func<IReadOnlyList<MessageAgent>, MessageAssistant>[] script) : IModeleAgent
{
    private int _tour;

    public int Appels => _tour;
    public List<IReadOnlyList<MessageAgent>> Historiques { get; } = [];
    public IReadOnlyList<OutilDefinition>? Outils { get; private set; }

    public Task<MessageAssistant> RepondreAsync(string consignes, IReadOnlyList<MessageAgent> historique,
        IReadOnlyList<OutilDefinition> outils, CancellationToken ct)
    {
        Historiques.Add(historique.ToList());
        Outils = outils;
        var etape = script[Math.Min(_tour, script.Length - 1)];
        _tour++;
        return Task.FromResult(etape(historique));
    }

    public static MessageAssistant Texte(string texte) => new(texte, []);

    public static MessageAssistant Outil(string nom, object? entree = null) =>
        new(null, [new AppelOutil($"appel-{Guid.NewGuid():N}", nom, JsonSerializer.SerializeToElement(entree ?? new { }))]);

    /// <summary>Le contenu du dernier résultat d'outil reçu par le modèle.</summary>
    public static string DernierResultat(IReadOnlyList<MessageAgent> historique) =>
        historique.OfType<ResultatsOutils>().Last().Resultats.Last().Contenu;
}

/// <summary>WhatsApp refuse tous les messages.</summary>
public sealed class EnvoiEnPanne : IEnvoiWhatsApp
{
    public Task<string?> EnvoyerTexteAsync(string telephoneE164, string texte, CancellationToken ct) =>
        throw new ErreurWhatsApp("numéro non autorisé");

    public Task<string?> EnvoyerModeleAsync(string telephoneE164, string modele, string langue, IReadOnlyList<string> parametres, CancellationToken ct) =>
        throw new ErreurWhatsApp("numéro non autorisé");

    public Task<string?> EnvoyerModeleAvecBoutonsAsync(string telephoneE164, string modele, string langue, IReadOnlyList<string> parametres,
        IReadOnlyList<string> charges, CancellationToken ct) => throw new ErreurWhatsApp("numéro non autorisé");

    public Task<string?> EnvoyerCodeConnexionAsync(string telephoneE164, string modele, string langue, string code, CancellationToken ct) =>
        throw new ErreurWhatsApp("numéro non autorisé");
}

/// <summary>Envoi WhatsApp factice : garde les messages « envoyés ».</summary>
public sealed class EnvoiFactice : IEnvoiWhatsApp
{
    public List<(string Telephone, string Texte)> Envoyes { get; } = [];
    public List<(string Telephone, string Modele, IReadOnlyList<string> Parametres)> Modeles { get; } = [];

    public Task<string?> EnvoyerModeleAsync(string telephoneE164, string modele, string langue, IReadOnlyList<string> parametres, CancellationToken ct)
    {
        Modeles.Add((telephoneE164, modele, parametres));
        return Task.FromResult<string?>($"wamid.modele-{Guid.NewGuid():N}");
    }

    public List<(string Telephone, string Modele, IReadOnlyList<string> Parametres, IReadOnlyList<string> Charges)> Boutons { get; } = [];

    public Task<string?> EnvoyerModeleAvecBoutonsAsync(string telephoneE164, string modele, string langue, IReadOnlyList<string> parametres,
        IReadOnlyList<string> charges, CancellationToken ct)
    {
        Boutons.Add((telephoneE164, modele, parametres, charges));
        return Task.FromResult<string?>($"wamid.boutons-{Guid.NewGuid():N}");
    }

    public List<(string Telephone, string Modele, string Code)> Codes { get; } = [];

    public Task<string?> EnvoyerCodeConnexionAsync(string telephoneE164, string modele, string langue, string code, CancellationToken ct)
    {
        Codes.Add((telephoneE164, modele, code));
        return Task.FromResult<string?>($"wamid.code-{Guid.NewGuid():N}");
    }

    public Task<string?> EnvoyerTexteAsync(string telephoneE164, string texte, CancellationToken ct)
    {
        Envoyes.Add((telephoneE164, texte));
        return Task.FromResult<string?>($"wamid.test-{Guid.NewGuid():N}");
    }
}
