using AounAuto.Domain.Comptes;
using AounAuto.Domain.Machines;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Comptes;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.WhatsApp;
using Hangfire;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Machines;

/// <summary>Alertes WhatsApp des machines. Un envoi raté est seulement noté : tout reste visible dans l'appli.</summary>
public sealed class AlerteMachines(AounAutoDbContext db, IEnvoiWhatsApp envoi, UserManager<Utilisateur> utilisateurs, IConfiguration configuration,
    TimeProvider horloge, ILogger<AlerteMachines> journal)
{
    /// <summary>Modèle Meta à faire valider (Utilité) : « Machine à voir au garage : {{1}}, signalée par {{2}}. Problème : {{3}}. Ouvrez l'appli pour voir le technicien à appeler. »</summary>
    public const string ModelePanne = "machine_en_panne";

    /// <summary>Modèle Meta à faire valider (Utilité) : « Entretien en retard au garage ({{1}}) : {{2}}. Ouvrez l'appli pour voir le calendrier. »</summary>
    public const string ModeleRetard = "entretien_en_retard";

    /// <summary>Prévient l'admin et les gérants actifs, sauf la personne qui vient de signaler la panne.</summary>
    public async Task PanneAsync(Machine machine, PanneMachine panne, string? auteur, CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        var numeros = (await utilisateurs.GetUsersInRoleAsync(Roles.Gerant))
            .Where(u => u.LockoutEnd is null || u.LockoutEnd <= maintenant).Select(u => u.UserName).OfType<string>().ToList();
        if (Admin() is { } admin)
            numeros.Add(admin);
        foreach (var numero in numeros.Distinct().Where(n => n != auteur))
            await EnvoyerAsync(numero, ModelePanne, [machine.Nom, panne.SignaleePar, Ligne(panne.Description)], ct);
    }

    /// <summary>Chaque matin d'ouverture : un seul message à l'admin avec les nouveaux retards ; un retard n'est annoncé qu'une fois.</summary>
    [AutomaticRetry(Attempts = 0)]
    public async Task RetardsAsync(CancellationToken ct)
    {
        if (!await db.ModuleActifAsync(Modules.Machines, ct) || Admin() is not { } admin)
            return;
        var jour = HeureTunisie.Jour(horloge.GetUtcNow());
        var fermeture = (await db.Reglages.AsNoTracking().SingleAsync(ct)).JoursFermeture;
        if (fermeture.Contains(jour.DayOfWeek))
            return;
        var machines = await db.Machines.AsNoTracking().Where(m => m.Active).ToDictionaryAsync(m => m.Id, m => m.Nom, ct);
        var retards = (await db.TachesEntretien.Where(t => t.Active && t.Prochaine < jour).ToListAsync(ct))
            .Where(t => machines.ContainsKey(t.MachineId) && t.RetardAnnonce != t.Prochaine && t.Etat(jour, fermeture) == EtatTache.EnRetard)
            .OrderBy(t => t.Prochaine).ToList();
        if (retards.Count == 0)
            return;
        var textes = retards.Take(3).Select(t => $"{machines[t.MachineId]}, {t.Libelle.ToLowerInvariant()}").ToList();
        if (retards.Count > 3)
            textes.Add($"et {retards.Count - 3} autre(s)");
        if (!await EnvoyerAsync(admin, ModeleRetard, [retards.Count.ToString(), string.Join(" ; ", textes)], ct))
            return; // nouvel essai demain matin
        foreach (var t in retards)
            t.RetardAnnonce = t.Prochaine;
        await db.SaveChangesAsync(ct);
    }

    private string? Admin() => NumeroTelephone.TryNormaliser(configuration["Comptes:TelephoneGerant"], out var admin) ? admin : null;

    /// <summary>Meta refuse les retours à la ligne dans un paramètre de modèle.</summary>
    private static string Ligne(string texte) => string.Join(' ', texte.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private async Task<bool> EnvoyerAsync(string numero, string modele, IReadOnlyList<string> parametres, CancellationToken ct)
    {
        try
        {
            await envoi.EnvoyerModeleAsync(numero, modele, "fr", parametres, ct);
            return true;
        }
        catch (ErreurWhatsApp e)
        {
            journal.LogError(e, "Alerte {Modele} non envoyée ; elle reste visible dans l'appli", modele);
            return false;
        }
    }
}
