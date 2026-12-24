using AounAuto.Domain.Messagerie;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AounAuto.Infrastructure.WhatsApp;

/// <summary>
/// Prévient un client à l'initiative du garage : texte libre s'il a écrit dans les 24 h,
/// sinon modèle validé par Meta. Le message est enregistré dans sa conversation.
/// </summary>
public sealed class MessagesClient(DbContextOptions<AounAutoDbContext> options, IEnvoiWhatsApp envoi, TimeProvider horloge, ILogger<MessagesClient> journal)
{
    public static readonly TimeSpan FenetreReponse = TimeSpan.FromHours(24);

    /// <param name="charges">Charges des boutons du modèle, s'il en a (le texte libre n'a pas de bouton).</param>
    /// <returns>« texte », « modele » ou « échec : … ».</returns>
    public async Task<string> PrevenirAsync(Client client, string texteLibre, string modele, IReadOnlyList<string> parametres,
        AuteurMessage auteur, CancellationToken ct, IReadOnlyList<string>? charges = null)
    {
        // Contexte à part : les nouveaux essais ci-dessous ne touchent pas au travail en cours de l'appelant.
        await using var db = new AounAutoDbContext(options);
        var maintenant = horloge.GetUtcNow();
        var clientId = client.Id;
        var dernier = await db.Conversations.AsNoTracking().Where(c => c.ClientId == clientId)
            .Select(c => c.DernierMessageClientLe).SingleOrDefaultAsync(ct);
        var fenetreOuverte = dernier is { } d && maintenant - d < FenetreReponse;

        string? idMeta;
        try
        {
            idMeta = fenetreOuverte
                ? await envoi.EnvoyerTexteAsync(client.Telephone, texteLibre, ct)
                : charges is null
                    ? await envoi.EnvoyerModeleAsync(client.Telephone, modele, "fr", parametres, ct)
                    : await envoi.EnvoyerModeleAvecBoutonsAsync(client.Telephone, modele, "fr", parametres, charges, ct);
        }
        catch (ErreurWhatsApp e)
        {
            journal.LogError(e, "Message {Modele} non envoyé à {Telephone}", modele, client.Telephone);
            return $"échec : {e.Message}";
        }

        var texte = fenetreOuverte ? texteLibre : $"[Modèle {modele}] {string.Join(" · ", parametres)}";
        // Si un message du client crée la conversation au même moment, on la relit et on recommence
        // (le WhatsApp est déjà parti : il doit apparaître dans la conversation).
        for (var essai = 1; ; essai++)
        {
            var conversation = await db.Conversations.SingleOrDefaultAsync(c => c.ClientId == clientId, ct);
            if (conversation is null)
            {
                conversation = new Conversation { ClientId = clientId };
                db.Conversations.Add(conversation);
            }
            conversation.DernierMessageLe = maintenant;
            db.Messages.Add(new MessageWhatsApp
            {
                ConversationId = conversation.Id,
                Sens = SensMessage.Sortant,
                Auteur = auteur,
                Texte = texte,
                IdMeta = idMeta,
                Le = maintenant,
                RecuLe = maintenant,
            });
            try
            {
                await db.SaveChangesAsync(ct);
                return fenetreOuverte ? "texte" : "modele";
            }
            catch (DbUpdateException) when (essai < 3)
            {
                db.ChangeTracker.Clear();
            }
        }
    }
}
