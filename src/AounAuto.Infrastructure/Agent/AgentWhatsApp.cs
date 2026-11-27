using System.Text.RegularExpressions;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.Reglages;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.WhatsApp;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AounAuto.Infrastructure.Agent;

/// <summary>
/// Répond à une conversation WhatsApp : boucle « modèle → outils → modèle », avec les règles
/// de silence (gérant aux commandes, agent coupé) et un message de secours en cas d'échec.
/// </summary>
public sealed partial class AgentWhatsApp(
    AounAutoDbContext db, IModeleAgent modele, OutilsAgent outils, IEnvoiWhatsApp envoi,
    TimeProvider horloge, ILogger<AgentWhatsApp> journal)
{
    public const string MessageSecours = "Merci pour votre message ! Un conseiller du garage vous répond très vite.";
    public const int ToursMaximum = 5;
    private const int TailleHistorique = 20;

    public async Task TraiterAsync(Guid conversationId, CancellationToken ct)
    {
        var conversation = await db.Conversations.Include(c => c.Client).SingleAsync(c => c.Id == conversationId, ct);
        if (conversation.Statut == StatutConversation.Gerant)
            return; // le gérant a repris la main : l'agent se tait

        var agentActif = await db.FonctionsActivables.AnyAsync(f => f.Cle == FonctionActivable.AgentWhatsApp && f.Active, ct);
        if (!agentActif)
        {
            conversation.Statut = StatutConversation.ATraiter;
            conversation.RaisonATraiter ??= "Agent coupé";
            await db.SaveChangesAsync(ct);
            return;
        }

        var messages = await db.Messages.AsNoTracking()
            .Where(m => m.ConversationId == conversationId)
            .OrderByDescending(m => m.Le).ThenByDescending(m => m.Id)
            .Take(TailleHistorique)
            .ToListAsync(ct);
        messages.Reverse();
        var dernier = messages.LastOrDefault();
        if (dernier is null || dernier.Sens != SensMessage.Entrant)
            return;

        // Image, audio, position… : l'agent ne sait pas les lire, le gérant prend le relais.
        if (NonTexte().IsMatch(dernier.Texte))
        {
            conversation.Statut = StatutConversation.ATraiter;
            conversation.RaisonATraiter = $"Le client a envoyé {dernier.Texte}";
            await RepondreAsync(conversation, MessageSecours, ct);
            return;
        }

        string reponse;
        try
        {
            reponse = await BoucleAsync(conversation, Historique(messages), ct) ?? Secours(conversation, "L'agent n'a pas su répondre");
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            journal.LogError(e, "Échec de l'agent sur la conversation {Conversation}", conversationId);
            reponse = Secours(conversation, "Erreur de l'agent");
        }
        await RepondreAsync(conversation, reponse, ct);
    }

    private async Task<string?> BoucleAsync(Conversation conversation, List<MessageAgent> historique, CancellationToken ct)
    {
        var nomGarage = await db.Reglages.AsNoTracking().Select(r => r.Nom).SingleAsync(ct);
        var consignes = PromptAgent.Consignes(nomGarage);

        for (var tour = 0; tour < ToursMaximum; tour++)
        {
            var reponse = await modele.RepondreAsync(consignes, historique, OutilsAgent.Definitions, ct);
            if (reponse.Appels.Count == 0)
                return string.IsNullOrWhiteSpace(reponse.Texte) ? null : reponse.Texte.Trim();

            historique.Add(reponse);
            var resultats = new List<ResultatOutil>();
            foreach (var appel in reponse.Appels)
            {
                var sortie = await outils.ExecuterAsync(appel.Nom, appel.Entree, conversation, ct);
                db.JournalAgent.Add(new JournalAgent
                {
                    ConversationId = conversation.Id,
                    Outil = appel.Nom,
                    Entree = appel.Entree.GetRawText(),
                    Sortie = sortie,
                    Le = horloge.GetUtcNow(),
                });
                resultats.Add(new ResultatOutil(appel.Id, sortie));
            }
            await db.SaveChangesAsync(ct);
            historique.Add(new ResultatsOutils(resultats));
        }
        return null; // trop de tours : on arrête là
    }

    /// <summary>Les messages en tours alternés, en commençant par le client.</summary>
    private static List<MessageAgent> Historique(List<MessageWhatsApp> messages)
    {
        var historique = new List<MessageAgent>();
        foreach (var m in messages.SkipWhile(m => m.Sens == SensMessage.Sortant))
        {
            if (m.Sens == SensMessage.Entrant)
                historique.Add(historique.LastOrDefault() is MessageUtilisateur precedent
                    ? Remplacer(historique, new MessageUtilisateur($"{precedent.Texte}\n{m.Texte}"))
                    : new MessageUtilisateur(m.Texte));
            else
                historique.Add(historique.LastOrDefault() is MessageAssistant { Texte: { } texte }
                    ? Remplacer(historique, new MessageAssistant($"{texte}\n{m.Texte}", []))
                    : new MessageAssistant(m.Texte, []));
        }
        return historique;
    }

    private static MessageAgent Remplacer(List<MessageAgent> historique, MessageAgent fusionne)
    {
        historique.RemoveAt(historique.Count - 1);
        return fusionne;
    }

    private static string Secours(Conversation conversation, string raison)
    {
        conversation.Statut = StatutConversation.ATraiter;
        conversation.RaisonATraiter ??= raison;
        return MessageSecours;
    }

    private async Task RepondreAsync(Conversation conversation, string texte, CancellationToken ct)
    {
        string? idMeta = null;
        try
        {
            idMeta = await envoi.EnvoyerTexteAsync(conversation.Client.Telephone, texte, ct);
        }
        catch (ErreurWhatsApp e)
        {
            journal.LogError(e, "Envoi WhatsApp impossible vers {Telephone}", conversation.Client.Telephone);
            conversation.Statut = StatutConversation.ATraiter;
            conversation.RaisonATraiter ??= $"Envoi WhatsApp impossible : {e.Message}";
        }

        var maintenant = horloge.GetUtcNow();
        db.Messages.Add(new MessageWhatsApp
        {
            ConversationId = conversation.Id,
            Sens = SensMessage.Sortant,
            Auteur = AuteurMessage.Agent,
            Texte = texte,
            IdMeta = idMeta,
            Le = maintenant,
        });
        conversation.DernierMessageLe = maintenant;
        await db.SaveChangesAsync(ct);
    }

    [GeneratedRegex(@"^\[[^\]]+\]$")]
    private static partial Regex NonTexte();
}
