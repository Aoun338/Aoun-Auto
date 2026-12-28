using AounAuto.Domain.Comptes;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace AounAuto.Infrastructure.Comptes;

/// <summary>
/// Les accès de chaque profil aux modules, réglés par l'admin. Lus à chaque requête : gardés en mémoire
/// et rechargés dès que l'admin change un accès.
/// </summary>
public sealed class ServiceDroits(AounAutoDbContext db, IMemoryCache cache)
{
    private const string Cle = "droits-profils";

    public async Task<IReadOnlyDictionary<string, HashSet<string>>> MatriceAsync(CancellationToken ct) =>
        (await cache.GetOrCreateAsync(Cle, async entree =>
        {
            entree.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
            return (await db.DroitsProfils.AsNoTracking().ToListAsync(ct))
                .GroupBy(d => d.Role).ToDictionary(g => g.Key, g => g.Select(d => d.Module).ToHashSet());
        }))!;

    /// <summary>Modules ouverts à une personne qui a ces rôles ; l'admin a tout ce qui est allumé pour le garage.</summary>
    public async Task<HashSet<string>> ModulesAsync(IEnumerable<string> roles, CancellationToken ct)
    {
        var liste = roles.ToList();
        var garage = await db.ModulesGarageAsync(ct);
        if (liste.Contains(Roles.Admin))
            return Modules.Tous.Select(m => m.Cle).Where(garage.DroitOuvert).ToHashSet();
        var matrice = await MatriceAsync(ct);
        return liste.SelectMany(r => matrice.GetValueOrDefault(r) ?? []).Where(garage.DroitOuvert).ToHashSet();
    }

    public async Task ChangerAsync(string role, string module, bool autorise, CancellationToken ct)
    {
        var existe = await db.DroitsProfils.AnyAsync(d => d.Role == role && d.Module == module, ct);
        if (autorise && !existe)
        {
            db.DroitsProfils.Add(new DroitProfil { Role = role, Module = module });
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // double clic : la ligne vient d'être ajoutée par l'autre requête
            }
        }
        else if (!autorise && existe)
        {
            await db.DroitsProfils.Where(d => d.Role == role && d.Module == module).ExecuteDeleteAsync(ct);
        }
        cache.Remove(Cle);
    }
}
