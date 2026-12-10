using System.Globalization;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.Offres;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.WhatsApp;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Infrastructure.Offres;

public sealed record ApercuEnvoiDto(int Destinataires, decimal CoutEstimeUsd);

/// <summary>Envoi d'une promo (campagne) sur WhatsApp, seulement aux clients qui ont accepté, une fois par client.</summary>
public sealed class ServicePromos(AounAutoDbContext db, MessagesClient messages, TimeProvider horloge)
{
    /// <summary>Modèle Meta marketing à faire valider : « Bonjour {{1}}, {{2}} chez {{3}} jusqu'au {{4}}. »</summary>
    public const string Modele = "offre_promo";

    private IQueryable<Client> Destinataires(int offreId) =>
        db.Clients.Where(c => c.AccepteOffres && !db.EnvoisOffres.Any(e => e.OffreId == offreId && e.ClientId == c.Id));

    public async Task<ApercuEnvoiDto> ApercuAsync(int offreId, CancellationToken ct)
    {
        var nombre = await Destinataires(offreId).CountAsync(ct);
        var cout = await db.Reglages.AsNoTracking().Select(r => r.CoutMessageMarketingUsd).SingleAsync(ct);
        return new ApercuEnvoiDto(nombre, Math.Round(nombre * cout, 4, MidpointRounding.AwayFromZero));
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
            envoi.Resultat = await messages.PrevenirAsync(client,
                $"Bonjour {nom}, {description} chez {nomGarage} jusqu'au {fin}. Répondez STOP pour ne plus recevoir d'offres.",
                Modele, [nom, description, nomGarage, fin], AuteurMessage.Gerant, ct);
            await db.SaveChangesAsync(ct);
        }
    }
}
