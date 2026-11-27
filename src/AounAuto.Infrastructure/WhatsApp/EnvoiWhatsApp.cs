using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AounAuto.Infrastructure.WhatsApp;

/// <summary>Réglages WhatsApp (section « WhatsApp » ; jetons dans les user-secrets ou l'environnement).</summary>
public sealed class OptionsWhatsApp
{
    /// <summary>Vrai par défaut : rien n'est envoyé à Meta, les messages sont seulement journalisés.</summary>
    public bool Simulation { get; set; } = true;
    public string? IdNumero { get; set; }
    public string? Jeton { get; set; }
    public string? SecretApp { get; set; }
    public string? JetonVerification { get; set; }
    public string VersionGraph { get; set; } = "v23.0";

    public bool EnvoiReel => !Simulation && !string.IsNullOrEmpty(Jeton) && !string.IsNullOrEmpty(IdNumero);
}

/// <summary>Envoi d'un message WhatsApp ; renvoie l'identifiant du message chez Meta.</summary>
public interface IEnvoiWhatsApp
{
    Task<string?> EnvoyerTexteAsync(string telephoneE164, string texte, CancellationToken ct);
}

public sealed class ErreurWhatsApp(string message) : Exception(message);

/// <summary>Envoi réel par l'API WhatsApp Cloud de Meta.</summary>
public sealed class EnvoiWhatsAppMeta(HttpClient http, IOptions<OptionsWhatsApp> options) : IEnvoiWhatsApp
{
    public async Task<string?> EnvoyerTexteAsync(string telephoneE164, string texte, CancellationToken ct)
    {
        var o = options.Value;
        using var requete = new HttpRequestMessage(HttpMethod.Post,
            $"https://graph.facebook.com/{o.VersionGraph}/{o.IdNumero}/messages")
        {
            Content = JsonContent.Create(new
            {
                messaging_product = "whatsapp",
                to = telephoneE164.TrimStart('+'),
                type = "text",
                text = new { body = texte },
            }),
        };
        requete.Headers.Authorization = new AuthenticationHeaderValue("Bearer", o.Jeton);

        using var reponse = await http.SendAsync(requete, ct);
        using var json = JsonDocument.Parse(await reponse.Content.ReadAsStringAsync(ct));
        if (!reponse.IsSuccessStatusCode)
        {
            var message = json.RootElement.TryGetProperty("error", out var erreur) && erreur.TryGetProperty("message", out var m)
                ? m.GetString()
                : null;
            throw new ErreurWhatsApp(message ?? $"Erreur Meta {(int)reponse.StatusCode}");
        }
        return json.RootElement.GetProperty("messages")[0].GetProperty("id").GetString();
    }
}

/// <summary>Mode simulation : n'envoie rien, écrit le message dans le journal.</summary>
public sealed class EnvoiWhatsAppSimulation(ILogger<EnvoiWhatsAppSimulation> journal) : IEnvoiWhatsApp
{
    public Task<string?> EnvoyerTexteAsync(string telephoneE164, string texte, CancellationToken ct)
    {
        journal.LogInformation("[WhatsApp simulé] vers {Telephone} : {Texte}", telephoneE164, texte);
        return Task.FromResult<string?>($"sim-{Guid.NewGuid():N}");
    }
}
