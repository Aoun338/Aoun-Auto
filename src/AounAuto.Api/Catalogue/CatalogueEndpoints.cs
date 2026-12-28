using AounAuto.Domain.Catalogue;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Catalogue;

public sealed record ServiceDto(int Id, Categorie Categorie, string Nom, int? DureeMinutes, decimal? PrixTtc, bool SurDevis);

public sealed record OptionDto(int Id, string Nom, decimal? PrixFixe, decimal? PourcentageSupplement, bool SurDevis);

/// <summary>Catalogue public en lecture : utilisé par l'appli et par l'agent WhatsApp.</summary>
public static class CatalogueEndpoints
{
    public static IEndpointRouteBuilder MapCatalogue(this IEndpointRouteBuilder app)
    {
        var groupe = app.MapGroup("/api/catalogue").WithTags("Catalogue");

        groupe.MapGet("/services", async (AounAutoDbContext db, CancellationToken ct) =>
        {
            var proposees = (await db.ModulesGarageAsync(ct)).Categories;
            var services = await db.Services.AsNoTracking()
                .Where(s => s.Actif && proposees.Contains(s.Categorie))
                .ToListAsync(ct);
            // Tri en mémoire : la catégorie est stockée en texte, on suit l'ordre de l'énumération.
            return services
                .OrderBy(s => s.Categorie).ThenBy(s => s.Ordre)
                .Select(s => new ServiceDto(s.Id, s.Categorie, s.Nom, s.DureeMinutes, s.PrixTtc, s.EstSurDevis))
                .ToList();
        });

        groupe.MapGet("/options", async (AounAutoDbContext db, CancellationToken ct) =>
            await db.Options.AsNoTracking()
                .Where(o => o.Actif)
                .OrderBy(o => o.Ordre)
                .Select(o => new OptionDto(o.Id, o.Nom, o.PrixFixe, o.PourcentageSupplement, o.PrixFixe == null && o.PourcentageSupplement == null))
                .ToListAsync(ct));

        return app;
    }
}
