using AounAuto.Infrastructure.Offres;
using Hangfire;

namespace AounAuto.Api;

/// <summary>Tâche Hangfire lancée par l'admin. Pas de nouvel essai automatique : l'admin relance s'il le faut (sans doublon).</summary>
public sealed class EnvoiPromo(ServicePromos service)
{
    [AutomaticRetry(Attempts = 0)]
    public Task ExecuterAsync(int offreId, CancellationToken ct) => service.EnvoyerAsync(offreId, ct);
}
