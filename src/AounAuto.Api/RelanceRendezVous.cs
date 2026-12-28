using AounAuto.Domain.Comptes;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.RendezVous;
using Hangfire;

namespace AounAuto.Api;

/// <summary>
/// Tâche Hangfire lancée chaque minute. Pas de nouvel essai automatique : la minute suivante s'en charge,
/// sinon les essais s'accumuleraient pendant une panne de la base.
/// </summary>
public sealed class RelanceRendezVous(ServiceRendezVous service, AounAutoDbContext db)
{
    [AutomaticRetry(Attempts = 0)]
    public async Task ExecuterAsync(CancellationToken ct)
    {
        if (await db.ModuleActifAsync(Modules.RendezVous, ct))
            await service.RelancerAsync(ct);
    }
}
