using System.Text.Json;
using Anthropic;
using Anthropic.Models.Messages;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace AounAuto.Infrastructure.Agent;

/// <summary>
/// Modèle Claude (production). Clé dans « Anthropic:CleApi » (user-secrets ou variable d'environnement).
/// Réflexion coupée et effort bas : réponses courtes de chat, moins chères et plus rapides.
/// </summary>
public sealed class ModeleClaude(IOptions<OptionsAgent> options, IConfiguration configuration) : IModeleAgent
{
    private readonly Lazy<AnthropicClient> _client = new(() => new AnthropicClient
    {
        ApiKey = configuration["Anthropic:CleApi"]
            ?? throw new InvalidOperationException("Anthropic:CleApi manquante : dotnet user-secrets set \"Anthropic:CleApi\" \"...\" -p src/AounAuto.Api"),
    });

    public async Task<MessageAssistant> RepondreAsync(string consignes, IReadOnlyList<MessageAgent> historique,
        IReadOnlyList<OutilDefinition> outils, CancellationToken ct)
    {
        var parametres = new MessageCreateParams
        {
            Model = options.Value.ModeleClaude,
            MaxTokens = 1024,
            System = consignes,
            Thinking = new ThinkingConfigDisabled(),
            OutputConfig = new OutputConfig { Effort = Effort.Low },
            Tools = outils.Select(Outil).ToList(),
            Messages = historique.Select(Message).ToList(),
        };

        var reponse = await _client.Value.Messages.Create(parametres, cancellationToken: ct);
        if (reponse.StopReason == "refusal")
            return new MessageAssistant(null, []); // l'agent passe alors en message de secours

        var textes = new List<string>();
        var appels = new List<AppelOutil>();
        foreach (var bloc in reponse.Content)
        {
            if (bloc.TryPickText(out var texte))
                textes.Add(texte.Text);
            else if (bloc.TryPickToolUse(out var appel))
                appels.Add(new AppelOutil(appel.ID, appel.Name, JsonSerializer.SerializeToElement(appel.Input)));
        }
        var tout = string.Join("\n", textes).Trim();
        return new MessageAssistant(tout.Length == 0 ? null : tout, appels);
    }

    private static ToolUnion Outil(OutilDefinition outil)
    {
        var schema = outil.SchemaEntree;
        return new Tool
        {
            Name = outil.Nom,
            Description = outil.Description,
            InputSchema = new()
            {
                Properties = schema.TryGetProperty("properties", out var proprietes)
                    ? proprietes.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone())
                    : [],
                Required = schema.TryGetProperty("required", out var requis)
                    ? requis.EnumerateArray().Select(r => r.GetString()!).ToList()
                    : [],
            },
        };
    }

    private static MessageParam Message(MessageAgent message) => message switch
    {
        MessageUtilisateur u => new UserMessageParam { Content = u.Texte },
        MessageAssistant a => new AssistantMessageParam { Content = BlocsAssistant(a) },
        ResultatsOutils r => new UserMessageParam
        {
            Content = r.Resultats.Select(x => (ContentBlockParam)new ToolResultBlockParam { ToolUseID = x.IdAppel, Content = x.Contenu }).ToList(),
        },
        _ => throw new ArgumentOutOfRangeException(nameof(message)),
    };

    private static List<ContentBlockParam> BlocsAssistant(MessageAssistant a)
    {
        var blocs = new List<ContentBlockParam>();
        if (!string.IsNullOrWhiteSpace(a.Texte))
            blocs.Add(new TextBlockParam { Text = a.Texte });
        foreach (var appel in a.Appels)
            blocs.Add(new ToolUseBlockParam
            {
                ID = appel.Id,
                Name = appel.Nom,
                Input = appel.Entree.ValueKind == JsonValueKind.Object
                    ? appel.Entree.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone())
                    : [],
            });
        return blocs;
    }
}
