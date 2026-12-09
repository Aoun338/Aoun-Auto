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

    /// <summary>Envoie un modèle validé par Meta (seul envoi permis hors de la fenêtre de 24 h).</summary>
    Task<string?> EnvoyerModeleAsync(string telephoneE164, string modele, string langue, IReadOnlyList<string> parametres, CancellationToken ct);

    /// <summary>Modèle avec boutons de réponse rapide ; la charge de chaque bouton revient dans le webhook.</summary>
    Task<string?> EnvoyerModeleAvecBoutonsAsync(string telephoneE164, string modele, string langue, IReadOnlyList<string> parametres,
        IReadOnlyList<string> charges, CancellationToken ct);

    /// <summary>Modèle Meta de catégorie « authentification » : le code dans le texte et dans le bouton « Copier le code ».</summary>
    Task<string?> EnvoyerCodeConnexionAsync(string telephoneE164, string modele, string langue, string code, CancellationToken ct);
}

public sealed class ErreurWhatsApp(string message) : Exception(message);

/// <summary>Envoi réel par l'API WhatsApp Cloud de Meta.</summary>
public sealed class EnvoiWhatsAppMeta(HttpClient http, IOptions<OptionsWhatsApp> options) : IEnvoiWhatsApp
{
    public Task<string?> EnvoyerTexteAsync(string telephoneE164, string texte, CancellationToken ct) =>
        EnvoyerAsync(new
        {
            messaging_product = "whatsapp",
            to = telephoneE164.TrimStart('+'),
            type = "text",
            text = new { body = texte },
        }, ct);

    public Task<string?> EnvoyerModeleAsync(string telephoneE164, string modele, string langue, IReadOnlyList<string> parametres, CancellationToken ct) =>
        EnvoyerModeleAvecBoutonsAsync(telephoneE164, modele, langue, parametres, [], ct);

    public Task<string?> EnvoyerModeleAvecBoutonsAsync(string telephoneE164, string modele, string langue, IReadOnlyList<string> parametres,
        IReadOnlyList<string> charges, CancellationToken ct) =>
        EnvoyerAsync(new
        {
            messaging_product = "whatsapp",
            to = telephoneE164.TrimStart('+'),
            type = "template",
            template = new
            {
                name = modele,
                language = new { code = langue },
                components = new object[] { new { type = "body", parameters = parametres.Select(p => new { type = "text", text = Parametre(p) }).ToArray() } }
                    .Concat(charges.Select((charge, i) => (object)new
                    {
                        type = "button",
                        sub_type = "quick_reply",
                        index = i.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        parameters = new[] { new { type = "payload", payload = charge } },
                    })).ToArray(),
            },
        }, ct);

    public Task<string?> EnvoyerCodeConnexionAsync(string telephoneE164, string modele, string langue, string code, CancellationToken ct) =>
        EnvoyerAsync(new
        {
            messaging_product = "whatsapp",
            to = telephoneE164.TrimStart('+'),
            type = "template",
            template = new
            {
                name = modele,
                language = new { code = langue },
                components = new object[]
                {
                    new { type = "body", parameters = new[] { new { type = "text", text = code } } },
                    new { type = "button", sub_type = "url", index = "0", parameters = new[] { new { type = "text", text = code } } },
                },
            },
        }, ct);

    /// <summary>Meta refuse les retours à la ligne, les tabulations, les suites d'espaces et les valeurs vides dans un modèle.</summary>
    private static string Parametre(string valeur)
    {
        var propre = string.Join(' ', valeur.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return propre.Length == 0 ? "-" : propre;
    }

    private async Task<string?> EnvoyerAsync(object corps, CancellationToken ct)
    {
        var o = options.Value;
        using var requete = new HttpRequestMessage(HttpMethod.Post,
            $"https://graph.facebook.com/{o.VersionGraph}/{o.IdNumero}/messages")
        {
            Content = JsonContent.Create(corps),
        };
        requete.Headers.Authorization = new AuthenticationHeaderValue("Bearer", o.Jeton);

        // Toute panne (réseau, délai, réponse illisible) devient une ErreurWhatsApp : l'appelant sait la traiter.
        try
        {
            using var reponse = await http.SendAsync(requete, ct);
            var corpsReponse = await reponse.Content.ReadAsStringAsync(ct);
            if (!reponse.IsSuccessStatusCode)
                throw new ErreurWhatsApp(MessageErreur(corpsReponse) ?? $"Erreur Meta {(int)reponse.StatusCode}");
            using var json = JsonDocument.Parse(corpsReponse);
            return json.RootElement.GetProperty("messages")[0].GetProperty("id").GetString();
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or KeyNotFoundException or IndexOutOfRangeException
                                       || (e is TaskCanceledException && !ct.IsCancellationRequested))
        {
            throw new ErreurWhatsApp($"WhatsApp injoignable : {e.Message}");
        }
    }

    private static string? MessageErreur(string texte)
    {
        try
        {
            using var json = JsonDocument.Parse(texte);
            return json.RootElement.TryGetProperty("error", out var erreur) && erreur.TryGetProperty("message", out var m)
                ? m.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null; // page HTML d'erreur, etc.
        }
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

    public Task<string?> EnvoyerModeleAsync(string telephoneE164, string modele, string langue, IReadOnlyList<string> parametres, CancellationToken ct)
    {
        journal.LogInformation("[WhatsApp simulé] modèle {Modele} ({Langue}) vers {Telephone} : {Parametres}",
            modele, langue, telephoneE164, string.Join(" | ", parametres));
        return Task.FromResult<string?>($"sim-{Guid.NewGuid():N}");
    }

    public Task<string?> EnvoyerModeleAvecBoutonsAsync(string telephoneE164, string modele, string langue, IReadOnlyList<string> parametres,
        IReadOnlyList<string> charges, CancellationToken ct)
    {
        journal.LogInformation("[WhatsApp simulé] modèle {Modele} vers {Telephone} : {Parametres} ; boutons : {Boutons}",
            modele, telephoneE164, string.Join(" | ", parametres), string.Join(" | ", charges));
        return Task.FromResult<string?>($"sim-{Guid.NewGuid():N}");
    }

    /// <summary>Le code n'apparaît que dans le journal du serveur : seul l'administrateur du serveur peut le lire.</summary>
    public Task<string?> EnvoyerCodeConnexionAsync(string telephoneE164, string modele, string langue, string code, CancellationToken ct)
    {
        journal.LogWarning("[WhatsApp simulé] code de connexion pour {Telephone} : {Code}", telephoneE164, code);
        return Task.FromResult<string?>($"sim-{Guid.NewGuid():N}");
    }
}
