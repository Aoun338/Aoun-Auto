using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AounAuto.Domain.Comptes;
using AounAuto.Infrastructure.WhatsApp;
using Microsoft.Extensions.Options;

namespace AounAuto.Api.WhatsApp;

/// <summary>Webhook de l'API WhatsApp Cloud (Meta) : vérification et réception des messages.</summary>
public static class WebhookEndpoints
{
    public static IEndpointRouteBuilder MapWebhookWhatsApp(this IEndpointRouteBuilder app)
    {
        var groupe = app.MapGroup("/api/whatsapp/webhook").WithTags("WhatsApp").ExcludeFromDescription();

        // Meta vérifie l'adresse une fois, lors de la configuration du webhook.
        groupe.MapGet("", (HttpRequest requete, IOptions<OptionsWhatsApp> options) =>
        {
            var jetonAttendu = options.Value.JetonVerification;
            return requete.Query["hub.mode"] == "subscribe"
                   && !string.IsNullOrEmpty(jetonAttendu)
                   && requete.Query["hub.verify_token"] == jetonAttendu
                ? Results.Text(requete.Query["hub.challenge"].ToString())
                : Results.StatusCode(StatusCodes.Status403Forbidden);
        });

        groupe.MapPost("", async (HttpRequest requete, IOptions<OptionsWhatsApp> options, ReceptionWhatsApp reception,
            FileMessagesEntrants file, ILogger<ReceptionWhatsApp> journal, CancellationToken ct) =>
        {
            using var lecteur = new StreamReader(requete.Body, Encoding.UTF8);
            var corps = await lecteur.ReadToEndAsync(ct);
            if (!SignatureValide(corps, requete.Headers["X-Hub-Signature-256"].ToString(), options.Value.SecretApp))
                return Results.Unauthorized();

            foreach (var message in LireMessages(corps))
            {
                if (!NumeroTelephone.TryNormaliser("+" + message.De, out var telephone))
                {
                    journal.LogWarning("Message WhatsApp d'un numéro non tunisien ignoré : {Numero}", message.De);
                    continue;
                }
                var conversationId = await reception.EnregistrerAsync(telephone, message.Nom, message.IdMeta, message.Texte, message.Le, ct);
                if (conversationId is { } id)
                    file.Ajouter(id);
            }
            // Réponse immédiate : l'agent traite la conversation en arrière-plan.
            return Results.Ok();
        });

        return app;
    }

    private static bool SignatureValide(string corps, string entete, string? secret)
    {
        if (string.IsNullOrEmpty(secret) || !entete.StartsWith("sha256=", StringComparison.Ordinal))
            return false;
        byte[] recue;
        try
        {
            recue = Convert.FromHexString(entete["sha256=".Length..]);
        }
        catch (FormatException)
        {
            return false;
        }
        var attendue = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(corps));
        return CryptographicOperations.FixedTimeEquals(attendue, recue);
    }

    private sealed record MessageRecu(string De, string? Nom, string IdMeta, string Texte, DateTimeOffset Le);

    private static List<MessageRecu> LireMessages(string corps)
    {
        var messages = new List<MessageRecu>();
        using var json = JsonDocument.Parse(corps);
        if (!json.RootElement.TryGetProperty("entry", out var entrees))
            return messages;

        foreach (var entree in entrees.EnumerateArray())
        foreach (var changement in entree.GetProperty("changes").EnumerateArray())
        {
            var valeur = changement.GetProperty("value");
            if (!valeur.TryGetProperty("messages", out var liste))
                continue; // statuts de livraison, etc.

            var noms = new Dictionary<string, string?>();
            if (valeur.TryGetProperty("contacts", out var contacts))
                foreach (var contact in contacts.EnumerateArray())
                    noms[contact.GetProperty("wa_id").GetString()!] =
                        contact.TryGetProperty("profile", out var profil) ? profil.GetProperty("name").GetString() : null;

            foreach (var m in liste.EnumerateArray())
            {
                // Une réaction (👍 sur un message) n'appelle pas de réponse.
                if (m.TryGetProperty("type", out var type) && type.GetString() == "reaction")
                    continue;
                var de = m.GetProperty("from").GetString()!;
                var le = long.TryParse(m.GetProperty("timestamp").GetString(), out var secondes)
                    ? DateTimeOffset.FromUnixTimeSeconds(secondes)
                    : DateTimeOffset.UtcNow;
                messages.Add(new MessageRecu(de, noms.GetValueOrDefault(de), m.GetProperty("id").GetString()!, Texte(m), le));
            }
        }
        return messages;
    }

    private static string Texte(JsonElement message) => message.GetProperty("type").GetString() switch
    {
        "text" => message.GetProperty("text").GetProperty("body").GetString() ?? "",
        "image" => "[image]",
        "audio" => "[audio]",
        "video" => "[vidéo]",
        "document" => "[document]",
        "location" => "[position]",
        "button" => message.GetProperty("button").GetProperty("text").GetString() ?? "[bouton]",
        "interactive" => message.GetProperty("interactive").TryGetProperty("button_reply", out var b)
            ? b.GetProperty("title").GetString() ?? "[bouton]"
            : "[autre]",
        _ => "[autre]",
    };
}
