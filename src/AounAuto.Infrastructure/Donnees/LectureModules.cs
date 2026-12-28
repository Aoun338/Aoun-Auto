using AounAuto.Domain.Reglages;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Infrastructure.Donnees;

/// <summary>Modules allumés du garage, relus en base à chaque fois : la table n'a que quelques lignes et un changement vaut tout de suite.</summary>
public static class LectureModules
{
    public static async Task<EtatModules> ModulesGarageAsync(this AounAutoDbContext db, CancellationToken ct) =>
        new((await db.FonctionsActivables.AsNoTracking()
                .Where(f => !f.Active && f.Cle.StartsWith(ModulesGarage.PrefixeCle)).Select(f => f.Cle).ToListAsync(ct))
            .Select(c => c[ModulesGarage.PrefixeCle.Length..]));

    public static async Task<bool> ModuleActifAsync(this AounAutoDbContext db, string cle, CancellationToken ct) =>
        !await db.FonctionsActivables.AnyAsync(f => f.Cle == ModulesGarage.PrefixeCle + cle && !f.Active, ct);
}
