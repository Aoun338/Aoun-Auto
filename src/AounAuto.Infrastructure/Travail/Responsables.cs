using AounAuto.Domain.Comptes;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Comptes;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.WhatsApp;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AounAuto.Infrastructure.Travail;

public sealed record Remplacement(Guid CompteId, string Telephone, string Nom, DateOnly Du, DateOnly Au, bool AccepterRendezVous);

public static class Remplacements
{
    /// <summary>Le remplaçant de l'admin aujourd'hui (heure de Tunis) ; null sans absence en cours ou si son compte est désactivé.</summary>
    public static async Task<Remplacement?> EnCoursAsync(AounAutoDbContext db, DateTimeOffset maintenant, CancellationToken ct)
    {
        var jour = HeureTunisie.Jour(maintenant);
        return await db.AbsencesAdmin.AsNoTracking().Where(a => !a.Annulee && a.Du <= jour && a.Au >= jour)
            .Join(db.Users.Where(u => u.LockoutEnd == null || u.LockoutEnd <= maintenant), a => a.RemplacantId, u => u.Id,
                (a, u) => new Remplacement(u.Id, u.UserName!, u.NomAffiche, a.Du, a.Au, a.AccepterRendezVous))
            .FirstOrDefaultAsync(ct);
    }
}

/// <summary>Prévient sur WhatsApp ceux qui peuvent débloquer l'atelier : gérants actifs, admin et son remplaçant du jour.</summary>
public sealed class AlerteResponsables(AounAutoDbContext db, IEnvoiWhatsApp envoi, UserManager<Utilisateur> utilisateurs, IConfiguration configuration,
    TimeProvider horloge, ILogger<AlerteResponsables> journal)
{
    /// <summary>Un envoi raté est seulement noté : la demande reste visible dans l'appli.</summary>
    public async Task EnvoyerAsync(string modele, IReadOnlyList<string> parametres, CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        var numeros = (await utilisateurs.GetUsersInRoleAsync(Roles.Gerant))
            .Where(u => u.LockoutEnd is null || u.LockoutEnd <= maintenant).Select(u => u.UserName).OfType<string>().ToList();
        if (NumeroTelephone.TryNormaliser(configuration["Comptes:TelephoneGerant"], out var admin))
            numeros.Add(admin);
        if (await Remplacements.EnCoursAsync(db, maintenant, ct) is { } remplacant)
            numeros.Add(remplacant.Telephone);
        foreach (var numero in numeros.Distinct())
        {
            try
            {
                await envoi.EnvoyerModeleAsync(numero, modele, "fr", parametres, ct);
            }
            catch (ErreurWhatsApp e)
            {
                journal.LogError(e, "Alerte {Modele} non envoyée ; elle reste visible dans l'appli", modele);
            }
        }
    }
}
