using System.Text.Json;
using System.Text.Json.Nodes;
using Anthropic;
using Anthropic.Models.Messages;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace AounAuto.Diagnostic.IA;

/// <summary>
/// Claude : Sonnet pour le raisonnement, Haiku pour lire les photos. La réponse passe par un outil dont le schéma est
/// celui de <see cref="PromptDiagnostic"/>, pour obtenir un JSON exploitable. Clé dans « Anthropic:CleApi » (secret).
/// </summary>
public sealed class ModeleClaudeDiagnostic(IOptions<OptionsDiagnostic> options, IConfiguration configuration) : IModeleDiagnostic
{
    private const string OutilAnalyse = "rendre_analyse";
    private const string OutilCarteGrise = "rendre_lecture";

    private readonly Lazy<AnthropicClient> _client = new(() => new AnthropicClient
    {
        ApiKey = configuration["Anthropic:CleApi"] is { Length: > 0 } cle
            ? cle
            : throw new ErreurModele("Clé Claude absente : réglez « Anthropic:CleApi » (secret) ou repassez en simulation."),
    });

    public string Fournisseur => "claude";
    public bool Payant => true;

    public Task<SortieModele> AnalyserAsync(DossierPreuves dossier, CancellationToken ct) =>
        AppelerAsync(options.Value.ModeleClaude, PromptDiagnostic.Consignes, OutilAnalyse, PromptDiagnostic.SchemaAnalyse(),
            [new TextBlockParam { Text = PromptDiagnostic.Message(dossier) }], vision: false, ct);

    public Task<SortieModele> LireCarteGriseAsync(byte[] image, string typeMime, CancellationToken ct)
    {
        var media = typeMime switch
        {
            "image/png" => MediaType.ImagePng,
            "image/webp" => MediaType.ImageWebP,
            _ => MediaType.ImageJpeg,
        };
        return AppelerAsync(options.Value.ModeleClaudeVision, PromptDiagnostic.ConsignesCarteGrise, OutilCarteGrise, PromptDiagnostic.SchemaCarteGrise(),
            [
                new ImageBlockParam { Source = new Base64ImageSource { Data = Convert.ToBase64String(image), MediaType = media } },
                new TextBlockParam { Text = "Lis cette carte grise." },
            ], vision: true, ct);
    }

    private async Task<SortieModele> AppelerAsync(string modele, string consignes, string nomOutil, JsonObject schema,
        List<ContentBlockParam> contenu, bool vision, CancellationToken ct)
    {
        var parametres = new MessageCreateParams
        {
            Model = modele,
            MaxTokens = 8000,
            System = consignes + $"\nRends ta réponse en appelant l'outil « {nomOutil} ».",
            OutputConfig = new OutputConfig { Effort = vision ? Effort.Low : Effort.Medium },
            Tools = [Outil(nomOutil, schema)],
            Messages = [new UserMessageParam { Content = contenu }],
        };
        if (vision)
            parametres = parametres with { Thinking = new ThinkingConfigDisabled() };

        Message reponse;
        try
        {
            reponse = await _client.Value.Messages.Create(parametres, cancellationToken: ct);
        }
        catch (ErreurModele)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new ErreurModele("Claude ne répond pas pour le moment.", ex);
        }
        if (reponse.StopReason == "refusal")
            throw new ErreurModele("Claude a refusé de répondre à cette demande.");

        string? texte = null;
        foreach (var bloc in reponse.Content)
        {
            if (bloc.TryPickToolUse(out var appel) && appel.Name == nomOutil)
                texte = JsonSerializer.Serialize(appel.Input);
            else if (texte is null && bloc.TryPickText(out var t))
                texte = t.Text;
        }
        var entree = (int)reponse.Usage.InputTokens;
        var sortie = (int)reponse.Usage.OutputTokens;
        return new(texte ?? "", Fournisseur, modele, entree, sortie, options.Value.Cout(modele, entree, sortie));
    }

    private static ToolUnion Outil(string nom, JsonObject schema) => new Tool
    {
        Name = nom,
        Description = "Rend la réponse structurée.",
        InputSchema = new()
        {
            Properties = schema["properties"]!.AsObject().ToDictionary(p => p.Key, p => JsonSerializer.SerializeToElement(p.Value)),
            Required = schema["required"]!.AsArray().Select(r => r!.GetValue<string>()).ToList(),
        },
    };
}
