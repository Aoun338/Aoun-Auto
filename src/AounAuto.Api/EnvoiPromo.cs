using AounAuto.Domain.Reglages;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.Offres;
using Hangfire;

namespace AounAuto.Api;

/// <summary>Tâche Hangfire lancée par l'admin. Pas de nouvel essai automatique : l'admin relance s'il le faut (sans doublon).</summary>
public sealed class EnvoiPromo(ServicePromos service, AounAutoDbContext db)
{
    [AutomaticRetry(Attempts = 0)]
    public async Task ExecuterAsync(int offreId, CancellationToken ct)
    {
        if (await db.ModuleActifAsync(ModulesGarage.Offres, ct))
            await service.EnvoyerAsync(offreId, ct);
    }
}
