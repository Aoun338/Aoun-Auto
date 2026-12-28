using AounAuto.Domain.Reglages;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.Offres;
using Hangfire;

namespace AounAuto.Api;

/// <summary>Tâche Hangfire du matin (8 h à Tunis). Pas de nouvel essai : le lendemain rattrape les bons ; un message manqué n'est pas renvoyé.</summary>
public sealed class AnniversairesDuJour(ServiceAnniversaires service, AounAutoDbContext db)
{
    [AutomaticRetry(Attempts = 0)]
    public async Task ExecuterAsync(CancellationToken ct)
    {
        if (await db.ModuleActifAsync(ModulesGarage.Offres, ct))
            await service.ExecuterAsync(ct);
    }
}
