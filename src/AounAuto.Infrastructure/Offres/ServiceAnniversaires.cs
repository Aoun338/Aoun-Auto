using System.Globalization;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.Offres;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.WhatsApp;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Infrastructure.Offres;

/// <summary>
/// Chaque matin : bon d'anniversaire pour les clients nés ce mois-ci, et message WhatsApp le jour même
/// aux clients qui ont accepté les offres (une fois par an).
/// </summary>
public sealed class ServiceAnniversaires(AounAutoDbContext db, ServiceOffres offres, MessagesClient messages, TimeProvider horloge)
{
    /// <summary>Modèle Meta marketing à faire valider : « Joyeux anniversaire {{1}} ! {{2}} vous offre {{3}} jusqu'au {{4}}. »</summary>
    public const string Modele = "anniversaire";

    public async Task ExecuterAsync(CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        var aujourdhui = HeureTunisie.Jour(maintenant);
        var offre = (await db.Offres.AsNoTracking().Where(o => o.Etat == EtatOffre.Active && o.Declencheur == TypeDeclencheur.Anniversaire)
            .OrderBy(o => o.Id).ToListAsync(ct)).FirstOrDefault(o => o.EstEnCours(maintenant));
        if (offre is null)
            return;

        var clients = await db.Clients.AsNoTracking()
            .Where(c => c.DateNaissance != null && c.DateNaissance.Value.Month == aujourdhui.Month).ToListAsync(ct);
        var nomGarage = await db.Reglages.AsNoTracking().Select(r => r.Nom).SingleAsync(ct);
        foreach (var client in clients)
        {
            // Sans effet si le bon de l'année existe déjà : rattrape aussi un client inscrit en cours de mois.
            await offres.CreerBonAnniversaireAsync(client.Id, ct);
            if (client.AccepteOffres && EstLeJour(client.DateNaissance!.Value, aujourdhui))
                await SouhaiterAsync(client, offre, nomGarage, aujourdhui, ct);
        }
    }

    /// <summary>Né un 29 février : fêté le 28 les années non bissextiles.</summary>
    private static bool EstLeJour(DateOnly naissance, DateOnly aujourdhui) =>
        aujourdhui.Day == Math.Min(naissance.Day, DateTime.DaysInMonth(aujourdhui.Year, naissance.Month));

    private async Task SouhaiterAsync(Client client, Offre offre, string nomGarage, DateOnly aujourdhui, CancellationToken ct)
    {
        // La trace est écrite avant l'envoi : si la tâche repasse, l'index unique empêche un second message.
        var envoi = new EnvoiOffre { OffreId = offre.Id, ClientId = client.Id, Annee = aujourdhui.Year, Le = horloge.GetUtcNow(), Resultat = "en cours" };
        db.EnvoisOffres.Add(envoi);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            return;
        }

        var nom = client.Nom ?? "cher client";
        var finMois = new DateOnly(aujourdhui.Year, aujourdhui.Month, DateTime.DaysInMonth(aujourdhui.Year, aujourdhui.Month))
            .ToString("dd/MM", CultureInfo.InvariantCulture);
        envoi.Resultat = await messages.PrevenirAsync(client,
            $"Joyeux anniversaire {nom} ! {nomGarage} vous offre : {offre.Nom}, jusqu'au {finMois}.",
            Modele, [nom, nomGarage, offre.Nom, finMois], AuteurMessage.Gerant, ct);
        await db.SaveChangesAsync(ct);
    }
}
