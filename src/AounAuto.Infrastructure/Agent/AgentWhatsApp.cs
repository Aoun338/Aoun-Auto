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
            .OrderByDescending(m => m.RecuLe).ThenByDescending(m => m.Id)
            .Take(TailleHistorique)
            .ToListAsync(ct);
        messages.Reverse();

        // Messages du client arrivés depuis la dernière réponse de l'agent (même si une réponse
        // à un message précédent a été enregistrée entre-temps).
        var dejaTraite = conversation.DernierEntrantTraiteLe ?? DateTimeOffset.MinValue;
        var nouveaux = messages.Where(m => m.Sens == SensMessage.Entrant && m.RecuLe > dejaTraite).ToList();
        if (nouveaux.Count == 0)
            return;
        conversation.DernierEntrantTraiteLe = nouveaux[^1].RecuLe;
        // Historique : ce qui est déjà traité dans l'ordre, puis les nouveaux messages du client à la fin.
        messages = [.. messages.Except(nouveaux), .. nouveaux];
        var dernier = nouveaux[^1];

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
            // Garde-fou : un prix absent du catalogue n'est jamais envoyé au client.
            if (await PrixInconnuAsync(reponse, conversation.ClientId, ct) is { } prix)
            {
                journal.LogWarning("Prix non vérifié ({Prix}) bloqué pour la conversation {Conversation}", prix, conversationId);
                reponse = Secours(conversation, $"Prix non vérifié dans la réponse de l'agent : {prix}");
            }
            // Garde-fou : seul le gérant confirme un rendez-vous.
            else if (Confirmation().IsMatch(reponse))
            {
                journal.LogWarning("Confirmation de rendez-vous inventée, bloquée pour la conversation {Conversation}", conversationId);
                reponse = Secours(conversation, "L'agent allait annoncer un rendez-vous confirmé sans votre validation");
            }
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            // Y compris un délai dépassé (TaskCanceledException) : seul l'arrêt du serveur interrompt l'agent.
            journal.LogError(e, "Échec de l'agent sur la conversation {Conversation}", conversationId);
            reponse = Secours(conversation, "Erreur de l'agent");
        }
        await RepondreAsync(conversation, reponse, ct);
    }

    private async Task<string?> BoucleAsync(Conversation conversation, List<MessageAgent> historique, CancellationToken ct)
    {
        var nomGarage = await db.Reglages.AsNoTracking().Select(r => r.Nom).SingleAsync(ct);
        var consignes = PromptAgent.Consignes(nomGarage, horloge.GetUtcNow());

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
            if (outils.ReponseImposee is { } imposee)
                return imposee;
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
            RecuLe = maintenant,
        });
        conversation.DernierMessageLe = maintenant;
        // Une raison trop longue (texte du modèle) ne doit pas empêcher d'enregistrer le message envoyé.
        if (conversation.RaisonATraiter is { Length: > Conversation.LongueurRaisonMax } raison)
            conversation.RaisonATraiter = raison[..Conversation.LongueurRaisonMax];
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Renvoie le premier montant en dinars de la réponse qui n'est pas un prix du catalogue, sinon null.</summary>
    private async Task<string?> PrixInconnuAsync(string reponse, Guid clientId, CancellationToken ct)
    {
        var montants = Montants().Matches(reponse);
        if (montants.Count == 0)
            return null;

        var connus = await outils.MontantsConnusAsync(clientId, ct);
        foreach (Match montant in montants)
        {
            var texte = (montant.Groups["avant"].Success ? montant.Groups["avant"] : montant.Groups["apres"]).Value.Replace(',', '.');
            if (!decimal.TryParse(texte, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var valeur)
                || !connus.Contains(valeur))
                return montant.Value.Trim();
        }
        return null;
    }

    // « est confirmé », « a bien été réservé », « تم تأكيد »… mais pas « sera confirmé » ni « n'est pas confirmé ».
    [GeneratedRegex(@"\b(?:est|a|été|sont)\s+(?:bien\s+|été\s+)*(?:confirmé|réservé|validé)|تم\s+(?:تأكيد|حجز|الحجز)|مؤكد", RegexOptions.IgnoreCase)]
    private static partial Regex Confirmation();

    [GeneratedRegex(@"^\[[^\]]+\]$")]
    private static partial Regex NonTexte();

    // Montant avant l'unité : « 35 DT », « 35dt », « 35 D.T », « 35,000 dinars », « 20.000 TND », « 35 دينار », « 35د.ت »
    // ou après : « DT 35 », « TND 20.000 ». Les chiffres arabes (٣٥) échouent à la lecture et sont donc bloqués.
    [GeneratedRegex(@"(?<avant>\d+(?:[.,]\d{1,3})?)\s*(?:D\.?\s?T\.?|TND|dinars?|دينار|دنانير|د\.?ت)|(?:\bD\.?\s?T\.?|\bTND)\s*(?<apres>\d+(?:[.,]\d{1,3})?)", RegexOptions.IgnoreCase)]
    private static partial Regex Montants();
}
