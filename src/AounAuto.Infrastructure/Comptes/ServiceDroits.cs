using System.Security.Claims;
using AounAuto.Domain.Comptes;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.Travail;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace AounAuto.Infrastructure.Comptes;

/// <summary>
/// Les accès de chaque profil aux modules, réglés par l'admin. Lus à chaque requête : gardés en mémoire
/// et rechargés dès que l'admin change un accès.
/// </summary>
public sealed class ServiceDroits(AounAutoDbContext db, IMemoryCache cache, TimeProvider horloge)
{
    private const string Cle = "droits-profils";

    public async Task<IReadOnlyDictionary<string, HashSet<string>>> MatriceAsync(CancellationToken ct) =>
        (await cache.GetOrCreateAsync(Cle, async entree =>
        {
            entree.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
            return (await db.DroitsProfils.AsNoTracking().ToListAsync(ct))
                .GroupBy(d => d.Role).ToDictionary(g => g.Key, g => g.Select(d => d.Module).ToHashSet());
        }))!;

    /// <summary>Modules ouverts à la personne connectée ; l'admin a tout, son remplaçant du jour a aussi ceux du gérant.</summary>
    public async Task<HashSet<string>> ModulesAsync(ClaimsPrincipal moi, CancellationToken ct)
    {
        var liste = moi.FindAll("role").Select(c => c.Value).ToList();
        if (liste.Contains(Roles.Admin))
            return Modules.Tous.Select(m => m.Cle).ToHashSet();
        var matrice = await MatriceAsync(ct);
        if (!liste.Contains(Roles.Client) && !liste.Contains(Roles.Gerant) && await EstRemplacantAsync(moi, ct))
            liste.Add(Roles.Gerant);
        return liste.SelectMany(r => matrice.GetValueOrDefault(r) ?? []).ToHashSet();
    }

    public async Task<bool> EstRemplacantAsync(ClaimsPrincipal moi, CancellationToken ct) =>
        Guid.TryParse(moi.FindFirst("sub")?.Value, out var id)
        && (await Remplacements.EnCoursAsync(db, horloge.GetUtcNow(), ct))?.CompteId == id;

    /// <summary>Admin, gérant ou remplaçant du jour : peut passer outre une règle de l'atelier, avec un motif.</summary>
    public async Task<bool> EstResponsableAsync(ClaimsPrincipal moi, CancellationToken ct) =>
        moi.IsInRole(Roles.Admin) || moi.IsInRole(Roles.Gerant) || await EstRemplacantAsync(moi, ct);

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
