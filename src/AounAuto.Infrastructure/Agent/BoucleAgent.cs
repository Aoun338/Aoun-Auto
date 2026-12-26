using AounAuto.Domain.Messagerie;
using AounAuto.Infrastructure.Donnees;
using Microsoft.Extensions.Logging;

namespace AounAuto.Infrastructure.Agent;

/// <summary>
/// Boucle « modèle → outils → modèle », commune à WhatsApp et au chat du site. Le texte écrit par le modèle
/// ne part que s'il passe le filtre ; dès qu'un outil a répondu, c'est sa fiche qui part.
/// </summary>
public sealed class BoucleAgent(AounAutoDbContext db, IModeleAgent modele, OutilsAgent outils, TimeProvider horloge, ILogger journal)
{
    public const int ToursMaximum = 5;

    /// <returns>Le message pour le client, ou null si l'agent n'a pas su répondre (la raison peut être notée dans l'échange).</returns>
    public async Task<string?> RepondreAsync(IEchangeAgent echange, Guid? clientId, string consignes, IReadOnlyList<OutilDefinition> definitions,
        List<MessageAgent> historique, CancellationToken ct)
    {
        var dejaCorrige = false;
        for (var tour = 0; tour < ToursMaximum; tour++)
        {
            var reponse = await modele.RepondreAsync(consignes, historique, definitions, ct);
            if (reponse.Appels.Count == 0)
            {
                // Le code a préparé la réponse à partir de la base : le texte du modèle n'est pas envoyé.
                if (outils.Reponse is { } fiches)
                    return fiches;

                var texte = reponse.Texte?.Trim();
                if (string.IsNullOrEmpty(texte))
                    return null;
                if (FiltreTexteLibre.PremierProbleme(texte, await outils.NomsArticlesAsync(ct)) is not { } interdit)
                    return texte;

                journal.LogWarning("Texte du modèle refusé ({Passage}) pour la conversation {Conversation}", interdit, echange.Id);
                if (dejaCorrige)
                {
                    echange.RaisonATraiter ??= $"Réponse de l'agent bloquée, passage non vérifié ({interdit}) : {texte}";
                    return null;
                }

                // Une seule chance de passer par un outil ; sinon le gérant prend le relais.
                dejaCorrige = true;
                historique.Add(new MessageAssistant(texte, []));
                historique.Add(new MessageUtilisateur(
                    $"[Contrôle automatique, pas un message du client] Ta réponse n'a pas été envoyée à cause de « {interdit} ». "
                    + "N'écris jamais toi-même un prix, une durée, un horaire ou l'état d'un rendez-vous : "
                    + "appelle l'outil qui convient, il l'envoie au client. Ne parle pas de ce contrôle."));
                continue;
            }

            historique.Add(reponse);
            var resultats = new List<ResultatOutil>();
            foreach (var appel in reponse.Appels)
            {
                // Un outil qui n'a pas été proposé (nom inventé par le modèle) n'est jamais exécuté.
                var sortie = definitions.Any(d => d.Nom == appel.Nom)
                    ? await outils.ExecuterAsync(appel.Nom, appel.Entree, echange, clientId, ct)
                    : $"Outil inconnu : {appel.Nom}.";
                db.JournalAgent.Add(new JournalAgent
                {
                    ConversationId = echange.Id,
                    Outil = appel.Nom,
                    Entree = appel.Entree.GetRawText(),
                    Sortie = sortie,
                    Le = horloge.GetUtcNow(),
                });
                resultats.Add(new ResultatOutil(appel.Id, sortie));
            }
            await db.SaveChangesAsync(ct);
            if (outils.DemandeEnregistree)
                return outils.Reponse;
            historique.Add(new ResultatsOutils(resultats));
        }
        return null; // trop de tours : on arrête là
    }
}
