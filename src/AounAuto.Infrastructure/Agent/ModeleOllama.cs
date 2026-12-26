using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace AounAuto.Infrastructure.Agent;

/// <summary>Réglages de l'agent (section « Agent »).</summary>
public sealed class OptionsAgent
{
    /// <summary>« ollama » (gratuit, sur le PC, pour développer) ou « claude » (production).</summary>
    public string Modele { get; set; } = "ollama";
    public string ModeleClaude { get; set; } = "claude-haiku-5-5";
    public string ModeleOllama { get; set; } = "llama3.1";

    /// <summary>Attente maximum d'une réponse dans le chat du site ; au-delà, le visiteur est invité à laisser son numéro.</summary>
    public int DelaiSiteSecondes { get; set; } = 25;

    /// <summary>Plafond de réponses de l'IA par jour dans le chat du site (tous visiteurs confondus) : borne le coût.</summary>
    public int ReponsesSiteParJour { get; set; } = 500;
    public string UrlOllama { get; set; } = "http://localhost:11434";
}

/// <summary>Modèle local Ollama (API /api/chat avec outils).</summary>
public sealed class ModeleOllama(HttpClient http, IOptions<OptionsAgent> options) : IModeleAgent
{
    public async Task<MessageAssistant> RepondreAsync(string consignes, IReadOnlyList<MessageAgent> historique,
        IReadOnlyList<OutilDefinition> outils, CancellationToken ct)
    {
        var o = options.Value;
        var messages = new JsonArray { new JsonObject { ["role"] = "system", ["content"] = consignes } };
        foreach (var message in historique)
        {
            switch (message)
            {
                case MessageUtilisateur u:
                    messages.Add(new JsonObject { ["role"] = "user", ["content"] = u.Texte });
                    break;
                case MessageAssistant a:
                    var assistant = new JsonObject { ["role"] = "assistant", ["content"] = a.Texte ?? "" };
                    if (a.Appels.Count > 0)
                        assistant["tool_calls"] = new JsonArray(a.Appels.Select(appel => (JsonNode)new JsonObject
                        {
                            ["function"] = new JsonObject
                            {
                                ["name"] = appel.Nom,
                                ["arguments"] = JsonNode.Parse(appel.Entree.GetRawText()),
                            },
                        }).ToArray());
                    messages.Add(assistant);
                    break;
                case ResultatsOutils r:
                    foreach (var resultat in r.Resultats)
                        messages.Add(new JsonObject { ["role"] = "tool", ["content"] = resultat.Contenu });
                    break;
            }
        }

        var corps = new JsonObject
        {
            ["model"] = o.ModeleOllama,
            ["stream"] = false,
            ["messages"] = messages,
            ["tools"] = new JsonArray(outils.Select(outil => (JsonNode)new JsonObject
            {
                ["type"] = "function",
                ["function"] = new JsonObject
                {
                    ["name"] = outil.Nom,
                    ["description"] = outil.Description,
                    ["parameters"] = JsonNode.Parse(outil.SchemaEntree.GetRawText()),
                },
            }).ToArray()),
        };

        using var reponse = await http.PostAsJsonAsync($"{o.UrlOllama.TrimEnd('/')}/api/chat", corps, ct);
        reponse.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await reponse.Content.ReadAsStringAsync(ct));
        var recu = json.RootElement.GetProperty("message");

        var appels = new List<AppelOutil>();
        if (recu.TryGetProperty("tool_calls", out var toolCalls))
        {
            var n = 0;
            foreach (var appel in toolCalls.EnumerateArray())
            {
                var fonction = appel.GetProperty("function");
                var arguments = fonction.TryGetProperty("arguments", out var a) ? a.Clone() : JsonSerializer.SerializeToElement(new { });
                appels.Add(new AppelOutil($"appel-{++n}", fonction.GetProperty("name").GetString()!, arguments));
            }
        }
        var texte = recu.TryGetProperty("content", out var contenu) ? contenu.GetString() : null;
        return new MessageAssistant(string.IsNullOrWhiteSpace(texte) ? null : texte, appels);
    }
}
