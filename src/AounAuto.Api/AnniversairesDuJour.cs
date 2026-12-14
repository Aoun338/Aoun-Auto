using AounAuto.Infrastructure.Offres;
using Hangfire;

namespace AounAuto.Api;

/// <summary>Tâche Hangfire du matin (8 h à Tunis). Pas de nouvel essai : le lendemain rattrape les bons ; un message manqué n'est pas renvoyé.</summary>
public sealed class AnniversairesDuJour(ServiceAnniversaires service)
{
    [AutomaticRetry(Attempts = 0)]
    public Task ExecuterAsync(CancellationToken ct) => service.ExecuterAsync(ct);
}
