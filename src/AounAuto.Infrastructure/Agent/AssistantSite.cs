using System.Text.Json;
using System.Threading.RateLimiting;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.Reglages;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AounAuto.Infrastructure.Agent;

/// <summary>Boutons du chat : la réponse vient de la base, sans appeler l'IA (gratuit, et marche même si elle est coupée).</summary>
public enum RaccourciChat
{
    Prix = 1,
    Adresse = 2,
    Rdv = 3,
    Devis = 4,
}

/// <summary>Plafond quotidien de réponses de l'IA sur le site : une personne malveillante ne peut pas faire monter la facture.</summary>
public sealed class QuotaAssistantSite(IOptions<OptionsAgent> options) : IDisposable
{
    private readonly FixedWindowRateLimiter? _limiteur = options.Value.ReponsesSiteParJour <= 0 ? null : new(new FixedWindowRateLimiterOptions
    {
        PermitLimit = options.Value.ReponsesSiteParJour,
        Window = TimeSpan.FromDays(1),
        QueueLimit = 0,
    });

    public bool Prendre()
    {
        using var bail = _limiteur?.AttemptAcquire();
        return bail?.IsAcquired == true;
    }

    public void Dispose() => _limiteur?.Dispose();
}

/// <summary>
/// Répond dans la fenêtre de chat du site, avec le même modèle et les mêmes garde-fous que l'agent WhatsApp :
/// les faits viennent des outils, et ce qu'il ne sait pas faire passe au garage.
/// </summary>
public sealed class AssistantSite(AounAutoDbContext db, IModeleAgent modele, OutilsAgent outils, QuotaAssistantSite quota,
    IOptions<OptionsAgent> options, TimeProvider horloge, ILogger<AssistantSite> journal)
{
    private const int TailleHistorique = 16;

    public const string DemandeCoordonnees = "Laissez votre prénom et votre numéro : le garage vous répond.";
    public const string Transmis = "Votre message est transmis au garage, il vous répond ici ou par téléphone.";
    public const string PhotoSansNumero = "Photo bien reçue. Dites-nous ce que vous voulez faire et laissez votre numéro : le garage vous répond avec un prix.";
    public const string PhotoTransmise = "Photo bien reçue, elle est transmise au garage.";

    public static string Libelle(RaccourciChat raccourci) => raccourci switch
    {
        RaccourciChat.Prix => "Vos prestations et vos prix ?",
        RaccourciChat.Adresse => "Adresse et horaires ?",
        RaccourciChat.Rdv => "Je veux un rendez-vous",
        _ => "Je veux un devis",
    };

    /// <summary>Répond au dernier message, déjà enregistré. Le gérant aux commandes : l'assistant se tait.</summary>
    public async Task RepondreAsync(DiscussionSite discussion, RaccourciChat? raccourci, Guid? clientId, CancellationToken ct)
    {
        if (discussion.Statut == StatutConversation.Gerant)
        {
            discussion.AttendReponse = true;
            await db.SaveChangesAsync(ct);
            return;
        }

        var (texte, action) = raccourci is { } bouton
            ? await RaccourciAsync(bouton, discussion, ct)
            : await AvecIaAsync(discussion, clientId, ct);
        Ajouter(discussion, texte, action);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Message de l'assistant, à enregistrer par l'appelant.</summary>
    public void Ajouter(DiscussionSite discussion, string texte, ActionChat? action = null)
    {
        var maintenant = horloge.GetUtcNow();
        db.MessagesSite.Add(new MessageSite
        {
            DiscussionId = discussion.Id, Auteur = AuteurMessage.Agent, Texte = texte, Action = action, Le = maintenant,
        });
        discussion.DernierMessageLe = maintenant;
    }

    private async Task<(string, ActionChat?)> RaccourciAsync(RaccourciChat raccourci, DiscussionSite discussion, CancellationToken ct)
    {
        if (raccourci == RaccourciChat.Devis)
            return ("Dites-nous ce que vous voulez faire sur la voiture. Une photo aide le garage à vous donner un prix.", ActionChat.Coordonnees);

        var outil = raccourci switch
        {
            RaccourciChat.Prix => OutilsAgent.PrixSite,
            RaccourciChat.Adresse => OutilsAgent.InfosGarage,
            _ => OutilsAgent.ReserverEnLigne,
        };
        await outils.ExecuterAsync(outil, JsonSerializer.SerializeToElement(new { }), discussion, null, ct);
        return (outils.Reponse!, outils.ReservationProposee ? ActionChat.Reserver : null);
    }

    private async Task<(string, ActionChat?)> AvecIaAsync(DiscussionSite discussion, Guid? clientId, CancellationToken ct)
    {
        var avantStatut = discussion.Statut;
        var avantRaison = discussion.RaisonATraiter;
        (discussion.Statut, discussion.RaisonATraiter) = (StatutConversation.Agent, null);

        string? reponse = null;
        var raison = "L'assistant n'a pas su répondre";
        if (!await db.FonctionsActivables.AnyAsync(f => f.Cle == FonctionActivable.AssistantSite && f.Active, ct))
            raison = "Assistant du site coupé";
        else if (!quota.Prendre())
        {
            raison = "Plafond de réponses de l'assistant atteint pour aujourd'hui";
            journal.LogWarning("Chat du site : plafond quotidien de l'assistant atteint");
        }
        else
        {
            outils.MessagePasserLaMain = discussion.Telephone is null ? DemandeCoordonnees : Transmis;
            using var delai = CancellationTokenSource.CreateLinkedTokenSource(ct);
            delai.CancelAfter(TimeSpan.FromSeconds(options.Value.DelaiSiteSecondes));
            try
            {
                var nomGarage = await db.Reglages.AsNoTracking().Select(r => r.Nom).SingleAsync(ct);
                reponse = await new BoucleAgent(db, modele, outils, horloge, journal).RepondreAsync(discussion, clientId,
                    PromptAgent.ConsignesSite(nomGarage, horloge.GetUtcNow(), clientId is not null),
                    OutilsAgent.DefinitionsSite(clientId is not null), await HistoriqueAsync(discussion.Id, ct), delai.Token);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                // Modèle absent, en panne ou trop lent : le visiteur peut toujours laisser son numéro.
                journal.LogError(e, "Échec de l'assistant du site sur la discussion {Discussion}", discussion.Id);
                raison = "Erreur de l'assistant";
            }
        }

        if (reponse is not null && discussion.Statut == StatutConversation.Agent)
        {
            // Réponse trouvée : une demande déjà en attente au garage le reste.
            (discussion.Statut, discussion.RaisonATraiter) = (avantStatut, avantRaison);
            return (reponse, outils.ReservationProposee ? ActionChat.Reserver : null);
        }
        discussion.PasserAuGarage(discussion.RaisonATraiter ?? raison);
        return discussion.Telephone is null
            ? (reponse ?? "Je préfère laisser le garage vous répondre. " + DemandeCoordonnees, ActionChat.Coordonnees)
            : (reponse ?? Transmis, null);
    }

    /// <summary>Derniers messages en tours alternés, en commençant par le visiteur.</summary>
    private async Task<List<MessageAgent>> HistoriqueAsync(Guid discussionId, CancellationToken ct)
    {
        var messages = await db.MessagesSite.AsNoTracking().Where(m => m.DiscussionId == discussionId)
            .OrderByDescending(m => m.Numero).Take(TailleHistorique).ToListAsync(ct);
        messages.Reverse();
        var tours = new List<(bool Client, string Texte)>();
        foreach (var m in messages.SkipWhile(m => m.Auteur != AuteurMessage.Client))
        {
            var client = m.Auteur == AuteurMessage.Client;
            var texte = m.PhotoFichier is null ? m.Texte : "[Photo de la voiture]";
            if (tours.Count > 0 && tours[^1].Client == client)
                tours[^1] = (client, $"{tours[^1].Texte}\n{texte}");
            else
                tours.Add((client, texte));
        }
        return tours.Select(t => t.Client ? (MessageAgent)new MessageUtilisateur(t.Texte) : new MessageAssistant(t.Texte, [])).ToList();
    }
}
