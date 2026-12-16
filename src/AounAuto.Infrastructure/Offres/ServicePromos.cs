using System.Globalization;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.Offres;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.Notifications;
using AounAuto.Infrastructure.WhatsApp;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Infrastructure.Offres;

/// <summary>Destinataires d'une promo : par notification du navigateur (gratuit) ou, à défaut, par WhatsApp (payant).</summary>
public sealed record ApercuEnvoiDto(int Destinataires, decimal CoutEstimeUsd, int ParNotification = 0, int ParWhatsApp = 0);

/// <summary>
/// Envoi d'une promo (campagne), seulement aux clients qui ont accepté, une fois par client : par notification
/// du navigateur quand le client l'a activée (gratuit), sinon sur WhatsApp.
/// </summary>
public sealed class ServicePromos(AounAutoDbContext db, MessagesClient messages, ServiceNotifications notifications, TimeProvider horloge)
{
    /// <summary>Modèle Meta marketing à faire valider : « Bonjour {{1}}, {{2}} chez {{3}} jusqu'au {{4}}. »</summary>
    public const string Modele = "offre_promo";

    private IQueryable<Client> Destinataires(int offreId) =>
        db.Clients.Where(c => c.AccepteOffres && !db.EnvoisOffres.Any(e => e.OffreId == offreId && e.ClientId == c.Id));

    public async Task<ApercuEnvoiDto> ApercuAsync(int offreId, CancellationToken ct)
    {
        var nombre = await Destinataires(offreId).CountAsync(ct);
        var parNotification = await Destinataires(offreId).CountAsync(c => db.AbonnementsPush.Any(a => a.ClientId == c.Id), ct);
        var parWhatsApp = nombre - parNotification;
        var cout = await db.Reglages.AsNoTracking().Select(r => r.CoutMessageMarketingUsd).SingleAsync(ct);
        return new ApercuEnvoiDto(nombre, Math.Round(parWhatsApp * cout, 4, MidpointRounding.AwayFromZero), parNotification, parWhatsApp);
    }

    /// <summary>Envoie la promo un client à la fois ; relancé, il ne renvoie rien à qui l'a déjà reçue.</summary>
    public async Task EnvoyerAsync(int offreId, CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        var offre = await db.Offres.AsNoTracking().SingleOrDefaultAsync(o => o.Id == offreId, ct);
        if (offre is not { Declencheur: TypeDeclencheur.Campagne } || !offre.EstEnCours(maintenant))
            return;
        var nomGarage = await db.Reglages.AsNoTracking().Select(r => r.Nom).SingleAsync(ct);
        var fin = offre.FinLe is { } f ? HeureTunisie.DernierJour(f).ToString("dd/MM", CultureInfo.InvariantCulture) : "";
        var description = offre.Description ?? offre.Nom;
        foreach (var client in await Destinataires(offreId).AsNoTracking().ToListAsync(ct))
        {
            // La trace est écrite avant l'envoi : l'index unique empêche un second message.
            var envoi = new EnvoiOffre { OffreId = offreId, ClientId = client.Id, Annee = 0, Le = horloge.GetUtcNow(), Resultat = "en cours" };
            db.EnvoisOffres.Add(envoi);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                db.ChangeTracker.Clear();
                continue;
            }
            var nom = client.Nom ?? "cher client";
            var atteints = await notifications.EnvoyerAuClientAsync(client.Id,
                new Notification(offre.Nom, $"{description} chez {nomGarage} jusqu'au {fin}.", "/fidelite"), ct);
            if (atteints > 0)
            {
                envoi.Resultat = $"notification ({atteints} appareil{(atteints > 1 ? "s" : "")})";
                await db.SaveChangesAsync(ct);
                continue;
            }
            envoi.Resultat = await messages.PrevenirAsync(client,
                $"Bonjour {nom}, {description} chez {nomGarage} jusqu'au {fin}. Répondez STOP pour ne plus recevoir d'offres.",
                Modele, [nom, description, nomGarage, fin], AuteurMessage.Gerant, ct);
            await db.SaveChangesAsync(ct);
        }
    }
}
