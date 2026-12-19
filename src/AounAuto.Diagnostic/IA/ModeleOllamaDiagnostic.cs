using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace AounAuto.Diagnostic.IA;

/// <summary>
/// Modèle gratuit et local via Ollama (API /api/chat, sortie contrainte par schéma JSON). Rien ne sort du PC ou du serveur.
/// La lecture de carte grise demande un modèle de vision (<see cref="OptionsDiagnostic.ModeleVisionOllama"/>).
/// </summary>
public sealed class ModeleOllamaDiagnostic(HttpClient http, IOptions<OptionsDiagnostic> options) : IModeleDiagnostic
{
    public string Fournisseur => "ollama";
    public bool Payant => false;

    public Task<SortieModele> AnalyserAsync(DossierPreuves dossier, CancellationToken ct) =>
        AppelerAsync(options.Value.UrlOllama, options.Value.ModeleOllama, PromptDiagnostic.Consignes, PromptDiagnostic.Message(dossier),
            null, PromptDiagnostic.SchemaAnalyse(), http, Fournisseur, ct);

    public Task<SortieModele> LireCarteGriseAsync(byte[] image, string typeMime, CancellationToken ct) =>
        AppelerAsync(options.Value.UrlOllama, options.Value.ModeleVisionOllama, PromptDiagnostic.ConsignesCarteGrise,
            "Lis cette carte grise.", Convert.ToBase64String(image), PromptDiagnostic.SchemaCarteGrise(), http, Fournisseur, ct);

    internal static async Task<SortieModele> AppelerAsync(string url, string modele, string consignes, string message, string? imageBase64,
        JsonObject schema, HttpClient http, string fournisseur, CancellationToken ct)
    {
        var utilisateur = new JsonObject { ["role"] = "user", ["content"] = message };
        if (imageBase64 is not null)
            utilisateur["images"] = new JsonArray(imageBase64);
        var corps = new JsonObject
        {
            ["model"] = modele,
            ["stream"] = false,
            ["format"] = schema,
            // Contexte assez grand pour les consignes, le dossier et le schéma ; réponse bornée pour garder un temps raisonnable.
            ["options"] = new JsonObject { ["temperature"] = 0, ["num_ctx"] = 8192, ["num_predict"] = 2048 },
            ["messages"] = new JsonArray(new JsonObject { ["role"] = "system", ["content"] = consignes }, utilisateur),
        };
        try
        {
            using var reponse = await http.PostAsJsonAsync(url.TrimEnd('/') + "/api/chat", corps, ct);
            reponse.EnsureSuccessStatusCode();
            var json = await reponse.Content.ReadFromJsonAsync<JsonElement>(ct);
            var texte = json.GetProperty("message").GetProperty("content").GetString() ?? "";
            var entree = json.TryGetProperty("prompt_eval_count", out var e) && e.TryGetInt32(out var ie) ? ie : 0;
            var sortie = json.TryGetProperty("eval_count", out var s) && s.TryGetInt32(out var isortie) ? isortie : 0;
            return new(texte, fournisseur, modele, entree, sortie, 0m);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new ErreurModele($"Ollama ne répond pas ({url}, modèle {modele}). Est-il lancé et le modèle installé ?", ex);
        }
    }
}

/// <summary>
/// Toute API compatible « /chat/completions » (beaucoup de fournisseurs, dont des modèles chinois, proposent ce format).
/// Utilisée seulement par le banc de comparaison, avec un dossier anonymisé.
/// </summary>
public sealed class ModeleCompatibleOpenAI(HttpClient http, FournisseurComparaison reglage, string? cleApi) : IModeleDiagnostic
{
    public string Fournisseur => reglage.Nom;
    public bool Payant => reglage.PrixEntree > 0 || reglage.PrixSortie > 0;

    public async Task<SortieModele> AnalyserAsync(DossierPreuves dossier, CancellationToken ct)
    {
        var corps = new JsonObject
        {
            ["model"] = reglage.Modele,
            ["temperature"] = 0,
            ["response_format"] = new JsonObject { ["type"] = "json_object" },
            ["messages"] = new JsonArray(
                new JsonObject { ["role"] = "system", ["content"] = PromptDiagnostic.Consignes + "\nFormat (schéma JSON) : " + PromptDiagnostic.SchemaAnalyse().ToJsonString() },
                new JsonObject { ["role"] = "user", ["content"] = PromptDiagnostic.Message(dossier) }),
        };
        using var requete = new HttpRequestMessage(HttpMethod.Post, reglage.Url.TrimEnd('/') + "/chat/completions") { Content = JsonContent.Create(corps) };
        if (!string.IsNullOrEmpty(cleApi))
            requete.Headers.Authorization = new("Bearer", cleApi);
        try
        {
            using var reponse = await http.SendAsync(requete, ct);
            reponse.EnsureSuccessStatusCode();
            var json = await reponse.Content.ReadFromJsonAsync<JsonElement>(ct);
            var texte = json.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? "";
            var usage = json.TryGetProperty("usage", out var u) ? u : default;
            var entree = usage.ValueKind == JsonValueKind.Object && usage.TryGetProperty("prompt_tokens", out var p) ? p.GetInt32() : 0;
            var sortie = usage.ValueKind == JsonValueKind.Object && usage.TryGetProperty("completion_tokens", out var c) ? c.GetInt32() : 0;
            var cout = (entree * reglage.PrixEntree + sortie * reglage.PrixSortie) / 1_000_000m;
            return new(texte, Fournisseur, reglage.Modele, entree, sortie, cout);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new ErreurModele($"Le fournisseur « {reglage.Nom} » ne répond pas.", ex);
        }
    }

    public Task<SortieModele> LireCarteGriseAsync(byte[] image, string typeMime, CancellationToken ct) =>
        throw new ErreurModele("Le banc de comparaison ne lit pas les cartes grises.");
}
