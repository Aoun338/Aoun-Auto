using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace AounAuto.Diagnostic.IA;

/// <summary>Ollama répond-il, et les modèles réglés sont-ils installés ? Affiché sur l'écran Diagnostic.</summary>
public sealed record VerificationOllama(string Url, bool Joignable, IReadOnlyList<string> ModelesInstalles, IReadOnlyList<string> ModelesManquants);

public sealed class EtatOllama(IHttpClientFactory http, IOptions<OptionsDiagnostic> options)
{
    public const string ClientHttp = "diagnostic-ollama-etat";

    public async Task<VerificationOllama> VerifierAsync(CancellationToken ct)
    {
        var o = options.Value;
        var attendus = new[] { o.ModeleOllama, o.ModeleVisionOllama }.Distinct().ToList();
        try
        {
            using var reponse = await http.CreateClient(ClientHttp).GetAsync(o.UrlOllama.TrimEnd('/') + "/api/tags", ct);
            reponse.EnsureSuccessStatusCode();
            var json = await reponse.Content.ReadFromJsonAsync<JsonElement>(ct);
            var installes = json.TryGetProperty("models", out var modeles) && modeles.ValueKind == JsonValueKind.Array
                ? modeles.EnumerateArray().Select(m => m.TryGetProperty("name", out var n) ? n.GetString() : null).OfType<string>().ToList()
                : [];
            return new(o.UrlOllama, true, installes, attendus.Where(a => !installes.Any(i => MemeModele(i, a))).ToList());
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return new(o.UrlOllama, false, [], attendus);
        }
    }

    /// <summary>« gemma4:e4b » = « gemma4:e4b » ; « llama3.1 » = « llama3.1:latest ».</summary>
    internal static bool MemeModele(string installe, string attendu)
    {
        static string Complet(string m) => m.Contains(':') ? m : m + ":latest";
        return string.Equals(Complet(installe), Complet(attendu), StringComparison.OrdinalIgnoreCase);
    }
}
