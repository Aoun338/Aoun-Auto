using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Messagerie;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.Relances;
using AounAuto.Infrastructure.RendezVous;
using AounAuto.Infrastructure.Travail;
using AounAuto.Infrastructure.WhatsApp;
using Microsoft.EntityFrameworkCore;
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
            FileMessagesEntrants file, ServiceRendezVous rendezVous, ServiceRelances relances, MessagesClient messages, IEnvoiWhatsApp envoi, IConfiguration configuration, AounAutoDbContext db, TimeProvider horloge,
            ILogger<ReceptionWhatsApp> journal, CancellationToken ct) =>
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
                if (message.Charge?.StartsWith("rdv:", StringComparison.Ordinal) == true)
                {
                    // Seuls le téléphone de l'admin et celui de son remplaçant du jour peuvent décider d'un rendez-vous.
                    if (NumeroTelephone.TryNormaliser(configuration["Comptes:TelephoneGerant"], out var gerant) && gerant == telephone
                        || (await Remplacements.EnCoursAsync(db, horloge.GetUtcNow(), ct))?.Telephone == telephone)
                        await DeciderAsync(message.Charge, telephone, rendezVous, envoi, journal, ct);
                    else
                        journal.LogWarning("Bouton de rendez-vous ignoré : {Telephone} n'est pas le gérant", telephone);
                    continue;
                }
                if (message.Charge?.StartsWith(ServiceRelances.Prefixe, StringComparison.Ordinal) == true)
                {
                    await RepondreRelanceAsync(message, telephone, reception, relances, messages, file, db, horloge, ct);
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

    /// <summary>
    /// Bouton d'un rappel d'entretien (« Réserver », « Autre jour », « STOP ») : le code répond lui-même, sans passer par le modèle d'IA.
    /// Un bouton qui n'est pas à ce client est traité comme un message ordinaire.
    /// </summary>
    private static async Task RepondreRelanceAsync(MessageRecu message, string telephone, ReceptionWhatsApp reception, ServiceRelances relances,
        MessagesClient messages, FileMessagesEntrants file, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct)
    {
        // « STOP » coupe les messages marketing, quel que soit le texte écrit sur le bouton.
        var texte = message.Charge!.StartsWith(ServiceRelances.Prefixe + "stop:", StringComparison.Ordinal) ? "STOP" : message.Texte;
        if (await reception.EnregistrerAsync(telephone, message.Nom, message.IdMeta, texte, message.Le, ct) is not { } conversationId)
            return; // Meta a renvoyé le même message
        if (await relances.RepondreAuBoutonAsync(message.Charge, telephone, ct) is not { } reponse)
        {
            file.Ajouter(conversationId);
            return;
        }
        var maintenant = horloge.GetUtcNow();
        await db.Conversations.Where(c => c.Id == conversationId)
            .ExecuteUpdateAsync(c => c.SetProperty(x => x.DernierEntrantTraiteLe, maintenant).SetProperty(x => x.DernierMessageClientLe, maintenant), ct);
        var client = await db.Clients.AsNoTracking().SingleAsync(c => c.Telephone == telephone, ct);
        // Le client vient d'écrire : la réponse part en texte libre, le modèle ne sert jamais ici.
        await messages.PrevenirAsync(client, reponse, ServiceRelances.Modele, [], AuteurMessage.Agent, ct);
    }

    private static async Task DeciderAsync(string charge, string gerant, ServiceRendezVous rendezVous, IEnvoiWhatsApp envoi,
        ILogger journal, CancellationToken ct)
    {
        var valider = charge.StartsWith(ServiceRendezVous.PrefixeValider, StringComparison.Ordinal);
        var prefixe = valider ? ServiceRendezVous.PrefixeValider : ServiceRendezVous.PrefixeRefuser;
        if (!charge.StartsWith(prefixe, StringComparison.Ordinal) || !Guid.TryParse(charge[prefixe.Length..], out var id))
            return;

        var resultat = await rendezVous.DeciderAsync(id, valider, ct);
        var accuse = resultat.Etat switch
        {
            EtatDecision.Faite when resultat.EnvoiClient?.StartsWith("échec", StringComparison.Ordinal) == true =>
                $"Rendez-vous {(valider ? "validé" : "refusé")}, mais le message au client n'est pas parti ({resultat.EnvoiClient}). Appelez-le.",
            EtatDecision.Faite => valider ? "Rendez-vous validé, le client est prévenu." : "Rendez-vous refusé. Appelez le client pour fixer un autre créneau.",
            EtatDecision.PosteOccupe => "Une voiture à l'atelier occupe le poste à cette heure. Mettez à jour sa durée dans Atelier, ou refusez la demande.",
            EtatDecision.CreneauPasse => "Ce créneau est déjà passé : refusez la demande et appelez le client.",
            EtatDecision.DejaTraitee => "Cette demande a déjà été traitée.",
            _ => "Cette demande n'existe plus.",
        };
        try
        {
            // Le gérant vient d'appuyer sur un bouton : la réponse libre est permise.
            await envoi.EnvoyerTexteAsync(gerant, accuse, ct);
        }
        catch (ErreurWhatsApp e)
        {
            journal.LogError(e, "Accusé de décision non envoyé au gérant (demande {Id})", id);
        }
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

    private sealed record MessageRecu(string De, string? Nom, string IdMeta, string Texte, DateTimeOffset Le, string? Charge);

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
                messages.Add(new MessageRecu(de, noms.GetValueOrDefault(de), m.GetProperty("id").GetString()!, Texte(m), le, Charge(m)));
            }
        }
        return messages;
    }

    /// <summary>Charge d'un bouton de modèle (« rdv:valider:… »), sinon null.</summary>
    private static string? Charge(JsonElement message) =>
        message.TryGetProperty("button", out var bouton) && bouton.TryGetProperty("payload", out var charge) ? charge.GetString() : null;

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
