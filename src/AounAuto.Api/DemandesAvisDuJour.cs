using AounAuto.Infrastructure.Avis;
using Hangfire;

namespace AounAuto.Api;

/// <summary>Tâche Hangfire du matin (10 h à Tunis). Pas de nouvel essai : le lendemain rattrape les visites manquées.</summary>
public sealed class DemandesAvisDuJour(ServiceAvis service)
{
    [AutomaticRetry(Attempts = 0)]
    public Task ExecuterAsync(CancellationToken ct) => service.DemanderAsync(ct);
}
