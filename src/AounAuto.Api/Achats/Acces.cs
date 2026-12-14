using System.Security.Claims;
using AounAuto.Infrastructure.Comptes;

namespace AounAuto.Api.Achats;

/// <summary>
/// Vérifie, dans un endpoint, un accès réglé sur la page « Accès des profils » (par exemple « voir tous les achats »).
/// L'admin a toujours tout.
/// </summary>
public sealed class VerificationDroits(ServiceDroits droits)
{
    public async Task<bool> AAsync(ClaimsPrincipal moi, string module) =>
        (await droits.ModulesAsync(moi.FindAll("role").Select(c => c.Value), CancellationToken.None)).Contains(module);
}
