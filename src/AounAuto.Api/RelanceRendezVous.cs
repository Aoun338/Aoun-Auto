using AounAuto.Infrastructure.RendezVous;
using Hangfire;

namespace AounAuto.Api;

/// <summary>
/// Tâche Hangfire lancée chaque minute. Pas de nouvel essai automatique : la minute suivante s'en charge,
/// sinon les essais s'accumuleraient pendant une panne de la base.
/// </summary>
public sealed class RelanceRendezVous(ServiceRendezVous service)
{
    [AutomaticRetry(Attempts = 0)]
    public Task ExecuterAsync(CancellationToken ct) => service.RelancerAsync(ct);
}
