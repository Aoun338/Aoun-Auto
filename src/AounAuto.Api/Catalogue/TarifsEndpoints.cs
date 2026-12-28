using AounAuto.Domain.Catalogue;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Catalogue;

public sealed record CategorieVehiculeDto(int Id, string Nom, string Silhouette, int Ordre, bool Actif);

public sealed record ModeleVehiculeDto(int Id, string Marque, string Modele, int CategorieVehiculeId, string? Photo);

public sealed record PrixDto(StatutTarif Statut, decimal? PrixTtc);

public sealed record CelluleTarifDto(int CategorieVehiculeId, StatutTarif Statut, decimal? PrixTtc);

public sealed record LigneGrilleDto(int ServiceId, Categorie Famille, string Nom, int? DureeMinutes, List<CelluleTarifDto> Cellules);

public sealed record GrilleDto(List<CategorieVehiculeDto> Categories, List<LigneGrilleDto> Services);

public sealed record ModificationTarif(decimal? PrixTtc, bool SurDevis);

public sealed record CreationCategorie(string? Nom, string? Silhouette);

public sealed record ModificationCategorie(string? Nom, string? Silhouette, int Ordre, bool Actif);

/// <summary>
/// Prix selon la prestation et la catégorie du véhicule. Le serveur est la seule source de vérité :
/// l'interface affiche le statut et le prix renvoyés ici, sans rien calculer.
/// </summary>
public static class TarifsEndpoints
{
    public static IEndpointRouteBuilder MapTarifs(this IEndpointRouteBuilder app)
    {
        var groupe = app.MapGroup("/api/tarifs").WithTags("Tarifs");

        groupe.MapGet("/categories", async (AounAutoDbContext db, CancellationToken ct) =>
            await db.CategoriesVehicule.AsNoTracking().Where(c => c.Actif).OrderBy(c => c.Ordre)
                .Select(c => new CategorieVehiculeDto(c.Id, c.Nom, c.Silhouette, c.Ordre, c.Actif))
                .ToListAsync(ct));

        groupe.MapGet("/modeles", async (AounAutoDbContext db, CancellationToken ct) =>
            await db.ModelesVehicule.AsNoTracking().Where(m => m.Categorie.Actif)
                .OrderBy(m => m.Categorie.Ordre).ThenBy(m => m.Marque)
                .Select(m => new ModeleVehiculeDto(m.Id, m.Marque, m.Modele, m.CategorieVehiculeId, m.Photo))
                .ToListAsync(ct));

        groupe.MapGet("/grille", async (AounAutoDbContext db, CancellationToken ct) => await GrilleAsync(db, true, ct));

        groupe.MapGet("/prix", async (int serviceId, int? categorieId, AounAutoDbContext db, CancellationToken ct) =>
        {
            var service = await db.Services.AsNoTracking().SingleOrDefaultAsync(s => s.Id == serviceId && s.Actif, ct);
            if (service is null)
                return Results.NotFound();
            var categorie = categorieId is null ? null
                : await db.CategoriesVehicule.AsNoTracking().SingleOrDefaultAsync(c => c.Id == categorieId, ct);
            var tarifs = await db.Tarifs.AsNoTracking().Where(t => t.ServiceId == serviceId).ToListAsync(ct);
            var resultat = GrilleTarifaire.Calculer(service, categorie, tarifs);
            return Results.Ok(new PrixDto(resultat.Statut, resultat.PrixTtc));
        });

        var gerant = app.MapGroup("/api/gerant").RequireAuthorization("Admin").WithTags("Admin");

        gerant.MapGet("/tarifs", async (AounAutoDbContext db, CancellationToken ct) => await GrilleAsync(db, false, ct));

        gerant.MapPut("/tarifs/{serviceId:int}/{categorieId:int}", async (int serviceId, int categorieId, ModificationTarif m,
            AounAutoDbContext db, CancellationToken ct) =>
        {
            if (!await db.Services.AnyAsync(s => s.Id == serviceId, ct) || !await db.CategoriesVehicule.AnyAsync(c => c.Id == categorieId, ct))
                return Results.NotFound();
            if (!m.SurDevis && m.PrixTtc is null)
                return Results.BadRequest(new { erreur = "Indiquez un prix, « sur devis », ou supprimez la cellule (prix à confirmer)." });
            if (m.PrixTtc < 0)
                return Results.BadRequest(new { erreur = "Un prix ne peut pas être négatif." });

            var tarif = await db.Tarifs.SingleOrDefaultAsync(t => t.ServiceId == serviceId && t.CategorieVehiculeId == categorieId, ct);
            if (tarif is null)
            {
                tarif = m.SurDevis ? TarifService.SurDevisPour(serviceId, categorieId) : TarifService.Prix(serviceId, categorieId, m.PrixTtc!.Value);
                db.Tarifs.Add(tarif);
            }
            else if (m.SurDevis)
                tarif.DefinirSurDevis();
            else
                tarif.DefinirPrix(m.PrixTtc!.Value);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        gerant.MapDelete("/tarifs/{serviceId:int}/{categorieId:int}", async (int serviceId, int categorieId, AounAutoDbContext db, CancellationToken ct) =>
        {
            await db.Tarifs.Where(t => t.ServiceId == serviceId && t.CategorieVehiculeId == categorieId).ExecuteDeleteAsync(ct);
            return Results.NoContent();
        });

        gerant.MapGet("/categories-vehicule", async (AounAutoDbContext db, CancellationToken ct) =>
            await db.CategoriesVehicule.AsNoTracking().OrderBy(c => c.Ordre)
                .Select(c => new CategorieVehiculeDto(c.Id, c.Nom, c.Silhouette, c.Ordre, c.Actif))
                .ToListAsync(ct));

        gerant.MapPost("/categories-vehicule", async (CreationCategorie c, AounAutoDbContext db, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(c.Nom))
                return Results.BadRequest(new { erreur = "Le nom de la catégorie est obligatoire." });
            var ordre = (await db.CategoriesVehicule.MaxAsync(x => (int?)x.Ordre, ct) ?? 0) + 1;
            var categorie = CategorieVehicule.Creer(c.Nom, c.Silhouette ?? "berline", ordre);
            db.CategoriesVehicule.Add(categorie);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/gerant/categories-vehicule/{categorie.Id}",
                new CategorieVehiculeDto(categorie.Id, categorie.Nom, categorie.Silhouette, categorie.Ordre, categorie.Actif));
        });

        gerant.MapPut("/categories-vehicule/{id:int}", async (int id, ModificationCategorie m, AounAutoDbContext db, CancellationToken ct) =>
        {
            var categorie = await db.CategoriesVehicule.SingleOrDefaultAsync(c => c.Id == id, ct);
            if (categorie is null)
                return Results.NotFound();
            if (string.IsNullOrWhiteSpace(m.Nom))
                return Results.BadRequest(new { erreur = "Le nom de la catégorie est obligatoire." });
            categorie.Modifier(m.Nom, m.Silhouette ?? categorie.Silhouette, m.Ordre, m.Actif);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        return app;
    }

    private static CategorieVehicule Activee(CategorieVehicule c)
    {
        if (c.Actif) return c;
        // Copie détachée (lecture seule, AsNoTracking) pour lire la cellule sans la règle « catégorie inactive ».
        c.Modifier(c.Nom, c.Silhouette, c.Ordre, true);
        return c;
    }

    private static async Task<GrilleDto> GrilleAsync(AounAutoDbContext db, bool seulementActifs, CancellationToken ct)
    {
        var categories = await db.CategoriesVehicule.AsNoTracking()
            .Where(c => !seulementActifs || c.Actif).OrderBy(c => c.Ordre).ToListAsync(ct);
        var proposees = (await db.ModulesGarageAsync(ct)).Categories;
        var services = (await db.Services.AsNoTracking().Where(s => (!seulementActifs || s.Actif) && proposees.Contains(s.Categorie)).ToListAsync(ct))
            .Where(s => s.Categorie is Categorie.Lavage or Categorie.Detailing) // la grille par taille concerne le lavage et le detailing
            .OrderBy(s => s.Categorie).ThenBy(s => s.Ordre).ToList();
        var tarifs = await db.Tarifs.AsNoTracking().ToListAsync(ct);

        return new GrilleDto(
            categories.Select(c => new CategorieVehiculeDto(c.Id, c.Nom, c.Silhouette, c.Ordre, c.Actif)).ToList(),
            services.Select(s => new LigneGrilleDto(s.Id, s.Categorie, s.Nom, s.DureeMinutes,
                categories.Select(c =>
                {
                    // L'admin voit aussi les prix enregistrés pour une catégorie désactivée.
                    var r = GrilleTarifaire.Calculer(s, seulementActifs ? c : Activee(c), tarifs);
                    return new CelluleTarifDto(c.Id, r.Statut, r.PrixTtc);
                }).ToList())).ToList());
    }
}
