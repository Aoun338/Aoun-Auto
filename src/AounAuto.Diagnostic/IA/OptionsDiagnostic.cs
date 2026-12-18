namespace AounAuto.Diagnostic.IA;

/// <summary>Réglages du module (section « Diagnostic » de la configuration). Aucune clé d'API ici : elles restent dans les secrets.</summary>
public sealed class OptionsDiagnostic
{
    /// <summary>
    /// « simulation » (aucune IA appelée, défaut du code et de la production tant qu'aucune IA n'est installée),
    /// « ollama » (gratuit, local ; réglé en développement) ou « claude » (payant, crédit API de la Console Anthropic).
    /// </summary>
    public string Fournisseur { get; set; } = "simulation";

    /// <summary>Garage courant. Un seul garage aujourd'hui ; le module est prêt pour plusieurs.</summary>
    public Guid GarageId { get; set; } = new("00000000-0000-0000-0000-000000000001");

    public string UrlOllama { get; set; } = "http://localhost:11434";
    /// <summary>Un seul modèle par défaut pour le texte et les photos (gemma4:e4b lit aussi les images) : un seul téléchargement.</summary>
    public string ModeleOllama { get; set; } = "gemma4:e4b";
    public string ModeleVisionOllama { get; set; } = "gemma4:e4b";

    /// <summary>Raisonnement du diagnostic.</summary>
    public string ModeleClaude { get; set; } = "claude-sonnet-5-5";

    /// <summary>Lecture des photos (carte grise) : un modèle rapide et bon marché suffit.</summary>
    public string ModeleClaudeVision { get; set; } = "claude-haiku-5-5";

    /// <summary>Plafond de dépense IA par mois et par garage, en dollars. Au-delà, les appels payants sont refusés.</summary>
    public decimal BudgetMensuelUsd { get; set; } = 20m;

    /// <summary>Appels IA (analyse, lecture de carte grise) permis par compte et par heure.</summary>
    public int AppelsParHeure { get; set; } = 30;

    /// <summary>Prix en dollars par million de jetons (entrée, sortie). Tarifs Anthropic publiés au 03/11/2026, à tenir à jour.</summary>
    public Dictionary<string, PrixModele> Prix { get; set; } = new()
    {
        ["claude-haiku-5-5"] = new() { Entree = 0.10m, Sortie = 0.50m },
        ["claude-sonnet-5-5"] = new() { Entree = 2m, Sortie = 10m },
        ["claude-opus-5-5"] = new() { Entree = 4m, Sortie = 20m },
    };

    /// <summary>Banc de comparaison : préparé, coupé par défaut.</summary>
    public OptionsComparaison Comparaison { get; set; } = new();

    public decimal Cout(string modele, int entree, int sortie) =>
        Prix.TryGetValue(modele, out var p) ? (entree * p.Entree + sortie * p.Sortie) / 1_000_000m : 0m;
}

public sealed class PrixModele
{
    public decimal Entree { get; set; }
    public decimal Sortie { get; set; }
}

/// <summary>
/// Les mêmes dossiers, anonymisés, rejoués sur d'autres modèles (par exemple des modèles chinois payants par API
/// compatible OpenAI, ou gratuits via Ollama) pour comparer. Les réponses sont gardées à côté du dossier, jamais montrées comme réponse.
/// </summary>
public sealed class OptionsComparaison
{
    public bool Actif { get; set; }
    public List<FournisseurComparaison> Fournisseurs { get; set; } = [];
}

public sealed class FournisseurComparaison
{
    /// <summary>Nom affiché dans le banc (ex. « modèle local », « fournisseur X »).</summary>
    public string Nom { get; set; } = "";

    /// <summary>« ollama » ou « openai » (toute API compatible /chat/completions).</summary>
    public string Type { get; set; } = "ollama";

    public string Url { get; set; } = "";
    public string Modele { get; set; } = "";

    /// <summary>Nom de la clé de configuration (secret) qui contient la clé d'API, jamais la clé elle-même.</summary>
    public string? CleApiConfig { get; set; }

    public decimal PrixEntree { get; set; }
    public decimal PrixSortie { get; set; }
}
