using System.Globalization;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Avis;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.Notifications;
using AounAuto.Infrastructure.WhatsApp;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AounAuto.Infrastructure.Avis;

public enum EtatReponse
{
    Enregistree,
    Introuvable,
    Expiree,
    /// <summary>Le garage a déjà rappelé le client pour cet avis : il ne change plus.</summary>
    DejaTraitee,
}

/// <summary>
/// Avis des clients : demande le lendemain de la visite, réponse par un lien personnel, alerte au gérant si la note est basse.
/// Le lien Google est donné à tous, quelle que soit la note (règle de Google sur les avis).
/// </summary>
public sealed class ServiceAvis(AounAutoDbContext db, MessagesClient messages, ServiceNotifications notifications, IEnvoiWhatsApp envoi,
    IConfiguration configuration, TimeProvider horloge, ILogger<ServiceAvis> journal)
{
    /// <summary>
    /// Modèle Meta à faire valider (Utilité : il parle d'une visite précise et ne contient aucune promotion) :
    /// « Bonjour {{1}}, comment s'est passée votre visite du {{2}} chez {{3}} ? Donnez votre note ici : {{4}} … ».
    /// </summary>
    public const string ModeleDemande = "demande_avis";

    /// <summary>Modèle Meta à faire valider (Utilité) : « Avis de {{1}} : {{2}} sur 5, visite du {{3}}. Commentaire : {{4}}. Ouvrez l'appli pour le rappeler. »</summary>
    public const string ModeleAlerte = "alerte_avis_client";

    /// <summary>Visites payées hier ou avant-hier : un matin manqué (serveur arrêté) est rattrapé le lendemain.</summary>
    private const int JoursRattrapage = 2;

    private const int CommentaireAlerteMaximum = 300;

    /// <summary>Adresse publique du site client (celle du lien envoyé), sans « / » final ; null si elle n'est pas réglée.</summary>
    public string? OrigineSite =>
        (configuration["SiteClient:Origine"] is { Length: > 0 } o ? o : configuration["GoogleWallet:Origine"]) is { Length: > 0 } origine
            ? origine.TrimEnd('/')
            : null;

    /// <summary>Tâche du matin : une demande par client, pour sa dernière visite payée. Relancée, elle ne renvoie rien.</summary>
    public async Task DemanderAsync(CancellationToken ct)
    {
        var reglages = await db.ReglagesAvis.AsNoTracking().SingleAsync(ct);
        if (!reglages.Actif)
            return;
        if (OrigineSite is not { } origine)
        {
            journal.LogWarning("SiteClient:Origine manquant : aucune demande d'avis envoyée");
            return;
        }

        var maintenant = horloge.GetUtcNow();
        var aujourdhui = HeureTunisie.Jour(maintenant);
        var debut = HeureTunisie.DebutJourUtc(aujourdhui.AddDays(-JoursRattrapage));
        var fin = HeureTunisie.DebutJourUtc(aujourdhui);
        var limite = maintenant.AddDays(-reglages.JoursEntreDemandes);
        var passages = await db.Passages.AsNoTracking().Include(p => p.Client)
            .Where(p => p.Etape == EtapePassage.Payee && p.PayeeLe >= debut && p.PayeeLe < fin && !p.Client.RefuseDemandesAvis
                        && !db.DemandesAvis.Any(d => d.PassageId == p.Id)
                        // Une demande qui n'est pas partie ne compte pas : le client n'a rien reçu.
                        && !db.DemandesAvis.Any(d => d.ClientId == p.ClientId && d.DemandeLe > limite
                                                     && !d.Resultat.StartsWith(DemandeAvis.PrefixeEchec)))
            .ToListAsync(ct);
        var nomGarage = await db.Reglages.AsNoTracking().Select(r => r.Nom).SingleAsync(ct);
        foreach (var passage in passages.GroupBy(p => p.ClientId).Select(g => g.MaxBy(p => p.PayeeLe)!))
            await DemanderAsync(passage, nomGarage, origine, ct);
    }

    private async Task DemanderAsync(Passage passage, string nomGarage, string origine, CancellationToken ct)
    {
        // La trace est écrite avant l'envoi : l'index unique empêche une seconde demande pour la même visite.
        var demande = new DemandeAvis
        {
            PassageId = passage.Id, ClientId = passage.ClientId, Jeton = DemandeAvis.NouveauJeton(),
            DemandeLe = horloge.GetUtcNow(), Resultat = "en cours",
        };
        db.DemandesAvis.Add(demande);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            return;
        }

        var chemin = $"/avis/{demande.Jeton}";
        var jour = JourVisite(passage);
        var atteints = await notifications.EnvoyerAuClientAsync(passage.ClientId,
            new Notification("Comment s'est passée votre visite ?", $"Votre visite du {jour} chez {nomGarage} : donnez votre note en 10 secondes.", chemin), ct);
        if (atteints > 0)
        {
            demande.Resultat = $"notification ({atteints} appareil{(atteints > 1 ? "s" : "")})";
        }
        else
        {
            var nom = passage.Client.Nom ?? "cher client";
            var lien = origine + chemin;
            var resultat = await messages.PrevenirAsync(passage.Client,
                $"Bonjour {nom}, comment s'est passée votre visite du {jour} chez {nomGarage} ? Donnez votre note ici : {lien}\n"
                + "Répondez STOP pour ne plus recevoir ces messages.",
                ModeleDemande, [nom, jour, nomGarage, lien], AuteurMessage.Gerant, ct);
            demande.Resultat = Couper(resultat, DemandeAvis.ResultatMaximum);
        }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Enregistre la note du client ; prévient le gérant si elle est basse. Le client peut la corriger tant que le lien est ouvert.</summary>
    public async Task<EtatReponse> RepondreAsync(string jeton, int note, string? commentaire, CancellationToken ct)
    {
        var demande = await db.DemandesAvis.SingleOrDefaultAsync(d => d.Jeton == jeton, ct);
        if (demande is null)
            return EtatReponse.Introuvable;
        var maintenant = horloge.GetUtcNow();
        if (!demande.EstOuverte(maintenant))
            return EtatReponse.Expiree;
        if (demande.TraiteeLe is not null)
            return EtatReponse.DejaTraitee;

        demande.Note = note;
        demande.Commentaire = string.IsNullOrWhiteSpace(commentaire) ? null : commentaire.Trim();
        demande.RepondueLe = maintenant;
        await db.SaveChangesAsync(ct);

        var seuil = await db.ReglagesAvis.AsNoTracking().Select(r => r.NoteAlerte).SingleAsync(ct);
        // En une seule requête SQL : un double clic n'envoie qu'une alerte.
        if (note <= seuil && await db.DemandesAvis.Where(d => d.Id == demande.Id && d.AlerteLe == null)
                .ExecuteUpdateAsync(d => d.SetProperty(x => x.AlerteLe, maintenant), ct) == 1)
            await AlerterAsync(demande, ct);
        return EtatReponse.Enregistree;
    }

    private async Task AlerterAsync(DemandeAvis demande, CancellationToken ct)
    {
        if (!NumeroTelephone.TryNormaliser(configuration["Comptes:TelephoneGerant"], out var gerant))
        {
            journal.LogWarning("Comptes:TelephoneGerant manquant : avis {Id} visible seulement dans l'appli", demande.Id);
            return;
        }
        var passage = await db.Passages.AsNoTracking().Include(p => p.Client).Include(p => p.Vehicule).SingleAsync(p => p.Id == demande.PassageId, ct);
        var qui = $"{passage.Client.Nom ?? passage.Client.Telephone} ({passage.Vehicule.Modele ?? passage.Vehicule.Immatriculation})";
        try
        {
            await envoi.EnvoyerModeleAsync(gerant, ModeleAlerte, "fr",
                [qui, demande.Note!.Value.ToString(CultureInfo.InvariantCulture), JourVisite(passage),
                    Couper(demande.Commentaire ?? "aucun", CommentaireAlerteMaximum)], ct);
        }
        catch (ErreurWhatsApp e)
        {
            journal.LogError(e, "Alerte de l'avis {Id} non envoyée ; il reste visible dans l'appli", demande.Id);
        }
    }

    private static string JourVisite(Passage passage) =>
        HeureTunisie.Jour(passage.PayeeLe ?? passage.RecueLe).ToString("dd/MM", CultureInfo.InvariantCulture);

    private static string Couper(string texte, int maximum) => texte.Length <= maximum ? texte : texte[..(maximum - 1)] + "…";
}
