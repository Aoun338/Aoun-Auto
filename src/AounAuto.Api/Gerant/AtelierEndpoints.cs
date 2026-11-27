using System.Globalization;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Messagerie;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.WhatsApp;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Gerant;

public sealed record PassageDto(
    Guid Id, string? Client, string Telephone, string Immatriculation, string? Modele, string Travaux,
    EtapePassage Etape, decimal? MontantTtc, DateTimeOffset RecueLe);

public sealed record NouveauPassage(string? Telephone, string? Nom, string? Immatriculation, string? Modele, string? Travaux, decimal? MontantTtc);

public sealed record ChangementEtape(EtapePassage Etape, decimal? MontantTtc);

/// <summary>Voitures au garage : réception, avancement, « voiture prête » envoyé au client sur WhatsApp.</summary>
public static class AtelierEndpoints
{
    /// <summary>Modèle Meta à faire valider : « Bonjour {{1}}, votre voiture {{2}} est prête. Montant : {{3}} DT. »</summary>
    public const string ModeleVoiturePrete = "voiture_prete";

    public static IEndpointRouteBuilder MapAtelier(this IEndpointRouteBuilder app)
    {
        var groupe = app.MapGroup("/api/gerant/passages").RequireAuthorization("Gerant").WithTags("Atelier");

        groupe.MapGet("", async (AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            var debutJour = new DateTimeOffset(horloge.GetUtcNow().UtcDateTime.Date, TimeSpan.Zero);
            var passages = await db.Passages.AsNoTracking().Include(p => p.Client).Include(p => p.Vehicule)
                .Where(p => p.Etape != EtapePassage.Payee || p.PayeeLe >= debutJour)
                .ToListAsync(ct);
            return passages.OrderBy(p => p.Etape).ThenBy(p => p.RecueLe).Select(Dto).ToList();
        });

        groupe.MapPost("", async (NouveauPassage n, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            if (!NumeroTelephone.TryNormaliser(n.Telephone, out var telephone))
                return Results.BadRequest(new { erreur = "Numéro de téléphone tunisien invalide." });
            if (string.IsNullOrWhiteSpace(n.Immatriculation) || string.IsNullOrWhiteSpace(n.Travaux))
                return Results.BadRequest(new { erreur = "L'immatriculation et les travaux sont obligatoires." });
            if (n.MontantTtc < 0)
                return Results.BadRequest(new { erreur = "Le montant ne peut pas être négatif." });

            var maintenant = horloge.GetUtcNow();
            var client = await db.Clients.SingleOrDefaultAsync(c => c.Telephone == telephone, ct);
            if (client is null)
            {
                client = new Client { Telephone = telephone, Nom = Nettoyer(n.Nom), CreeLe = maintenant };
                db.Clients.Add(client);
            }
            else if (client.Nom is null)
            {
                client.Nom = Nettoyer(n.Nom);
            }

            var immatriculation = n.Immatriculation.Trim().ToUpperInvariant();
            var vehicule = await db.Vehicules.SingleOrDefaultAsync(v => v.ClientId == client.Id && v.Immatriculation == immatriculation, ct);
            if (vehicule is null)
            {
                vehicule = new Vehicule { Client = client, Immatriculation = immatriculation, Modele = Nettoyer(n.Modele) };
                db.Vehicules.Add(vehicule);
            }

            var passage = new Passage
            {
                Client = client,
                Vehicule = vehicule,
                Travaux = n.Travaux.Trim(),
                MontantTtc = n.MontantTtc,
                RecueLe = maintenant,
            };
            db.Passages.Add(passage);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/gerant/passages/{passage.Id}", new { passage.Id });
        });

        groupe.MapPut("/{id:guid}/etape", async (Guid id, ChangementEtape changement, AounAutoDbContext db, IEnvoiWhatsApp envoi,
            TimeProvider horloge, ILogger<PassageDto> journal, CancellationToken ct) =>
        {
            if (!Enum.IsDefined(changement.Etape))
                return Results.BadRequest(new { erreur = "Étape inconnue." });
            var passage = await db.Passages.Include(p => p.Client).Include(p => p.Vehicule).SingleOrDefaultAsync(p => p.Id == id, ct);
            if (passage is null)
                return Results.NotFound();
            if (changement.MontantTtc <= 0)
                return Results.BadRequest(new { erreur = "Le montant doit être positif." });
            // Une fois « prête » annoncée au client, le montant ne change plus : le client a déjà reçu ce prix.
            if (changement.MontantTtc is { } nouveau && nouveau != passage.MontantTtc && passage.Etape >= EtapePassage.Prete)
                return Results.BadRequest(new { erreur = "Le montant a déjà été annoncé au client ; il ne peut plus être modifié ici." });
            var montant = changement.MontantTtc ?? passage.MontantTtc;
            if (changement.Etape == EtapePassage.Prete && montant is null)
                return Results.BadRequest(new { erreur = "Indiquez le montant avant d'annoncer la voiture prête." });

            var maintenant = horloge.GetUtcNow();
            if (changement.Etape == EtapePassage.Prete)
            {
                // Passage à « prête » en une seule requête SQL : un double clic n'envoie qu'un message.
                var annonce = await db.Passages
                    .Where(p => p.Id == id && (p.Etape == EtapePassage.Recue || p.Etape == EtapePassage.EnCours))
                    .ExecuteUpdateAsync(p => p
                        .SetProperty(x => x.Etape, EtapePassage.Prete)
                        .SetProperty(x => x.MontantTtc, montant)
                        .SetProperty(x => x.PreteLe, maintenant), ct);
                if (annonce == 0)
                    return Results.Ok(new { envoiWhatsApp = (string?)null }); // déjà annoncée
                passage.MontantTtc = montant;
                return Results.Ok(new { envoiWhatsApp = await AnnoncerVoiturePreteAsync(passage, db, envoi, maintenant, journal, ct) });
            }

            passage.MontantTtc = montant;
            passage.Etape = changement.Etape;
            if (changement.Etape == EtapePassage.Payee)
                passage.PayeeLe = maintenant;
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { envoiWhatsApp = (string?)null });
        });

        return app;
    }

    /// <summary>Texte libre si le client a écrit dans les 24 h, sinon modèle validé par Meta.</summary>
    private static async Task<string> AnnoncerVoiturePreteAsync(Passage passage, AounAutoDbContext db, IEnvoiWhatsApp envoi,
        DateTimeOffset maintenant, ILogger journal, CancellationToken ct)
    {
        var conversation = await db.Conversations.SingleOrDefaultAsync(c => c.ClientId == passage.ClientId, ct);
        var nomGarage = await db.Reglages.AsNoTracking().Select(r => r.Nom).SingleAsync(ct);
        var nom = passage.Client.Nom ?? "cher client";
        var montant = passage.MontantTtc!.Value.ToString("0.000", CultureInfo.InvariantCulture).Replace('.', ',');
        var fenetreOuverte = conversation?.DernierMessageClientLe is { } dernier && maintenant - dernier < ConversationsEndpoints.FenetreReponse;

        string texte;
        string? idMeta;
        try
        {
            if (fenetreOuverte)
            {
                texte = $"Bonjour {nom}, votre voiture {passage.Vehicule.Immatriculation} est prête. Montant : {montant} DT. À tout à l'heure chez {nomGarage} !";
                idMeta = await envoi.EnvoyerTexteAsync(passage.Client.Telephone, texte, ct);
            }
            else
            {
                texte = $"[Modèle voiture_prete] {nom} · {passage.Vehicule.Immatriculation} · {montant} DT";
                idMeta = await envoi.EnvoyerModeleAsync(passage.Client.Telephone, ModeleVoiturePrete, "fr",
                    [nom, passage.Vehicule.Immatriculation, montant], ct);
            }
        }
        catch (ErreurWhatsApp e)
        {
            journal.LogError(e, "Message « voiture prête » non envoyé à {Telephone}", passage.Client.Telephone);
            return $"échec : {e.Message}";
        }

        // Le message apparaît dans la conversation du client, côté gérant. Si un message du client crée
        // la conversation au même moment, on la relit et on recommence (le WhatsApp est déjà parti).
        for (var essai = 1; ; essai++)
        {
            conversation ??= await db.Conversations.SingleOrDefaultAsync(c => c.ClientId == passage.ClientId, ct);
            if (conversation is null)
            {
                conversation = new Conversation { ClientId = passage.ClientId, Statut = StatutConversation.Agent, DernierMessageLe = maintenant };
                db.Conversations.Add(conversation);
            }
            conversation.DernierMessageLe = maintenant;
            db.Messages.Add(new MessageWhatsApp
            {
                ConversationId = conversation.Id,
                Sens = SensMessage.Sortant,
                Auteur = AuteurMessage.Gerant,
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
                conversation = null;
            }
        }
    }

    private static string? Nettoyer(string? texte) => string.IsNullOrWhiteSpace(texte) ? null : texte.Trim();

    private static PassageDto Dto(Passage p) => new(p.Id, p.Client.Nom, p.Client.Telephone, p.Vehicule.Immatriculation,
        p.Vehicule.Modele, p.Travaux, p.Etape, p.MontantTtc, p.RecueLe);
}
