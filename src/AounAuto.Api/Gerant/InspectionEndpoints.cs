using System.Security.Claims;
using AounAuto.Domain.Atelier;
using AounAuto.Api.Equipe;
using AounAuto.Api.Travail;
using AounAuto.Domain.Qualite;
using AounAuto.Infrastructure.Atelier;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Gerant;

/// <summary>X, Y, Z : point touché sur la vue 3D (facultatif).</summary>
public sealed record DegatDto(ZoneVehicule Zone, TypeDegat Type, string? Note, double? X = null, double? Y = null, double? Z = null);

public sealed record PhotoDto(Guid Id, DateTimeOffset AjouteeLe);

public sealed record InspectionDto(
    Guid PassageId, int? Kilometrage, NiveauCarburant? Carburant, List<DegatDto> Degats, List<PhotoDto> Photos,
    string? ObjetsLaisses, string? Remarque, DateTimeOffset FaiteLe, string? FaitePar, bool Modifiable,
    List<PointFicheDto> Points);

/// <summary>Points : réponses aux points à vérifier à l'arrivée ; null = ne pas y toucher.</summary>
public sealed record EnregistrementInspection(
    int? Kilometrage, NiveauCarburant? Carburant, List<DegatDto>? Degats, string? ObjetsLaisses, string? Remarque, string? Couleur = null,
    List<SaisiePoint>? Points = null);

public sealed record PassageHistoriqueDto(Guid Id, DateTimeOffset RecueLe, string Travaux, EtapePassage Etape, decimal? MontantTtc, InspectionDto? Inspection,
    TravailPasseDto Travail, bool AutreProprietaire);

public sealed record HistoriqueVehiculeDto(
    Guid Id, string Immatriculation, string? Modele, string? Client, string Telephone, string? Photo, string? Silhouette,
    List<PassageHistoriqueDto> Passages);

/// <summary>
/// État des lieux à la réception : kilométrage, carburant, dégâts, photos, objets laissés.
/// Modifiable tant que la voiture est reçue ou en cours ; figé ensuite (c'est la preuve en cas de contestation).
/// </summary>
public static class InspectionEndpoints
{
    public const long TaillePhotoMaximum = 2 * 1024 * 1024;

    public static IEndpointRouteBuilder MapInspection(this IEndpointRouteBuilder app)
    {
        var groupe = app.MapGroup("/api/gerant").RequireAuthorization(AounAuto.Api.Comptes.AccesModuleHandler.Politique(AounAuto.Domain.Comptes.Modules.Atelier)).WithTags("Inspection");

        groupe.MapGet("/passages/{id:guid}/inspection", async (Guid id, AounAutoDbContext db, CancellationToken ct) =>
        {
            var passage = await db.Passages.AsNoTracking().Where(p => p.Id == id).Select(p => new { p.Etape }).SingleOrDefaultAsync(ct);
            if (passage is null)
                return Results.NotFound();
            var inspection = await Requete(db).SingleOrDefaultAsync(i => i.PassageId == id, ct);
            return inspection is null ? Results.NoContent() : Results.Ok(Dto(inspection, passage.Etape));
        });

        // La liste à suivre, avec les réponses déjà données : vide pour une voiture sans point à vérifier à l'arrivée.
        groupe.MapGet("/passages/{id:guid}/inspection/points", async (Guid id, AounAutoDbContext db, CancellationToken ct) =>
        {
            var passage = await db.Passages.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, ct);
            if (passage is null)
                return Results.NotFound();
            var reponses = (await db.Inspections.AsNoTracking().SingleOrDefaultAsync(i => i.PassageId == id, ct))?.Points ?? [];
            // Voiture prête : on montre ce qui a été vérifié, même si la liste a changé depuis.
            if (!Inspection.Modifiable(passage.Etape))
                return Results.Ok(reponses.Select(Dto).ToList());
            var parId = reponses.ToDictionary(r => r.PointId);
            return Results.Ok((await PointsAsync(db, passage, ct)).Select(p => new PointFicheDto(p.Id, p.Section, p.Libelle,
                parId.GetValueOrDefault(p.Id)?.Resultat, parId.GetValueOrDefault(p.Id)?.Note)).ToList());
        });

        groupe.MapPut("/passages/{id:guid}/inspection", async (Guid id, EnregistrementInspection e, AounAutoDbContext db,
            TimeProvider horloge, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            if (e.Kilometrage is < 0 or > Inspection.KilometrageMaximum)
                return Results.BadRequest(new { erreur = "Kilométrage invalide." });
            if (e.Carburant is { } carburant && !Enum.IsDefined(carburant))
                return Results.BadRequest(new { erreur = "Niveau de carburant inconnu." });
            var degats = e.Degats ?? [];
            if (degats.Count > Inspection.MaxDegats)
                return Results.BadRequest(new { erreur = $"{Inspection.MaxDegats} dégâts au maximum." });
            if (degats.Any(d => !Enum.IsDefined(d.Zone) || !Enum.IsDefined(d.Type)))
                return Results.BadRequest(new { erreur = "Zone ou type de dégât inconnu." });
            if (degats.Any(d => !PointValide(d.X) || !PointValide(d.Y) || !PointValide(d.Z)))
                return Results.BadRequest(new { erreur = "Point du dégât invalide." });
            if (!CouleursVehicule.Existe(e.Couleur))
                return Results.BadRequest(new { erreur = "Couleur inconnue." });
            if (Nettoyer(e.ObjetsLaisses)?.Length > 500 || Nettoyer(e.Remarque)?.Length > 1000 || degats.Any(d => Nettoyer(d.Note)?.Length > 200))
                return Results.BadRequest(new { erreur = "Texte trop long." });

            var passage = await db.Passages.Include(p => p.Vehicule).SingleOrDefaultAsync(p => p.Id == id, ct);
            if (passage is null)
                return Results.NotFound();
            if (!Inspection.Modifiable(passage.Etape))
                return Results.BadRequest(new { erreur = "La voiture est prête : l'inspection ne se modifie plus." });

            List<ReponseControle>? points = null;
            if (e.Points is not null)
            {
                try
                {
                    points = ReponseControle.Lire(await PointsAsync(db, passage, ct), e.Points);
                }
                catch (ArgumentException erreur)
                {
                    return Results.BadRequest(new { erreur = erreur.Message });
                }
            }

            var inspection = await ObtenirOuCreerAsync(db, id, horloge, moi, ct);
            if (points is not null)
                inspection.Points = points;
            inspection.Kilometrage = e.Kilometrage;
            inspection.Carburant = e.Carburant;
            inspection.ObjetsLaisses = Nettoyer(e.ObjetsLaisses);
            inspection.Remarque = Nettoyer(e.Remarque);
            inspection.Degats = degats.Select(d => new Degat { Zone = d.Zone, Type = d.Type, Note = Nettoyer(d.Note), X = d.X, Y = d.Y, Z = d.Z }).ToList();
            if (e.Couleur is not null)
                passage.Vehicule.Couleur = e.Couleur;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        groupe.MapPost("/passages/{id:guid}/inspection/photos", async (Guid id, IFormFile? photo, AounAutoDbContext db, IStockagePhotos stockage,
            TimeProvider horloge, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            if (photo is null || photo.Length == 0)
                return Results.BadRequest(new { erreur = "Aucune photo reçue." });
            if (photo.Length > TaillePhotoMaximum)
                return Results.BadRequest(new { erreur = "Photo trop lourde (2 Mo au maximum)." });

            var passage = await db.Passages.AsNoTracking().Where(p => p.Id == id).Select(p => new { p.Etape }).SingleOrDefaultAsync(ct);
            if (passage is null)
                return Results.NotFound();
            if (!Inspection.Modifiable(passage.Etape))
                return Results.BadRequest(new { erreur = "La voiture est prête : l'inspection ne se modifie plus." });

            var inspection = await ObtenirOuCreerAsync(db, id, horloge, moi, ct);
            if (inspection.Photos.Count >= Inspection.MaxPhotos)
                return Results.BadRequest(new { erreur = $"{Inspection.MaxPhotos} photos au maximum." });

            using var memoire = new MemoryStream((int)photo.Length);
            await photo.CopyToAsync(memoire, ct);
            if (FormatImage.Detecter(memoire.GetBuffer().AsSpan(0, (int)memoire.Length)) is not var (type, extension))
                return Results.BadRequest(new { erreur = "Ce fichier n'est pas une photo (JPEG, PNG ou WebP)." });

            var maintenant = horloge.GetUtcNow();
            var nouvelle = new PhotoInspection
            {
                Id = Guid.NewGuid(),
                Fichier = $"{maintenant:yyyy-MM}/{Guid.NewGuid():N}.{extension}",
                TypeContenu = type,
                Octets = memoire.Length,
                AjouteeLe = maintenant,
            };
            memoire.Position = 0;
            await stockage.EnregistrerAsync(nouvelle.Fichier, memoire, ct);
            try
            {
                inspection.Photos.Add(nouvelle);
                db.PhotosInspection.Add(nouvelle); // id déjà fixé : sans ça, EF croirait à une photo existante
                await db.SaveChangesAsync(ct);
            }
            catch
            {
                stockage.Supprimer(nouvelle.Fichier); // pas de fichier orphelin si la base refuse
                throw;
            }
            return Results.Created($"/api/gerant/inspections/photos/{nouvelle.Id}", new { nouvelle.Id });
        }).DisableAntiforgery(); // appel authentifié par jeton Bearer, pas par cookie : pas de risque CSRF

        groupe.MapGet("/inspections/photos/{id:guid}", async (Guid id, AounAutoDbContext db, IStockagePhotos stockage, HttpContext http, CancellationToken ct) =>
        {
            var photo = await db.PhotosInspection.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, ct);
            if (photo is null || stockage.Ouvrir(photo.Fichier) is not { } flux)
                return Results.NotFound();
            http.Response.Headers.CacheControl = "private, max-age=31536000, immutable"; // une photo ne change jamais
            return Results.File(flux, photo.TypeContenu);
        });

        groupe.MapDelete("/inspections/photos/{id:guid}", async (Guid id, AounAutoDbContext db, IStockagePhotos stockage, CancellationToken ct) =>
        {
            var trouvee = await db.PhotosInspection
                .Join(db.Inspections, p => p.InspectionId, i => i.Id, (p, i) => new { Photo = p, i.Passage.Etape })
                .SingleOrDefaultAsync(x => x.Photo.Id == id, ct);
            if (trouvee is null)
                return Results.NotFound();
            if (!Inspection.Modifiable(trouvee.Etape))
                return Results.BadRequest(new { erreur = "La voiture est prête : l'inspection ne se modifie plus." });
            db.PhotosInspection.Remove(trouvee.Photo);
            await db.SaveChangesAsync(ct);
            stockage.Supprimer(trouvee.Photo.Fichier);
            return Results.NoContent();
        });

        groupe.MapGet("/vehicules/{id:guid}/historique", async (Guid id, AounAutoDbContext db, CancellationToken ct) =>
        {
            var vehicule = await db.Vehicules.AsNoTracking().Include(v => v.Client).Include(v => v.Categorie).Include(v => v.ModeleReference)
                .SingleOrDefaultAsync(v => v.Id == id, ct);
            if (vehicule is null)
                return Results.NotFound();
            // L'histoire suit la voiture : les passages de la même plaque chez un ancien propriétaire en font partie.
            var travaux = await FichesTravail.HistoriqueAsync(db, vehicule.Immatriculation, ct);
            var ids = travaux.Select(t => t.PassageId).ToList();
            var parId = travaux.ToDictionary(t => t.PassageId);
            var passages = await db.Passages.AsNoTracking().Where(p => ids.Contains(p.Id)).OrderByDescending(p => p.RecueLe).ToListAsync(ct);
            var inspections = await Requete(db).Where(i => ids.Contains(i.PassageId)).ToDictionaryAsync(i => i.PassageId, ct);
            return Results.Ok(new HistoriqueVehiculeDto(vehicule.Id, vehicule.Immatriculation, vehicule.Modele, vehicule.Client.Nom,
                vehicule.Client.Telephone, vehicule.ModeleReference?.Photo, vehicule.Categorie?.Silhouette,
                passages.Select(p => new PassageHistoriqueDto(p.Id, p.RecueLe, p.Travaux, p.Etape, p.MontantTtc,
                    inspections.TryGetValue(p.Id, out var i) ? Dto(i, p.Etape) : null, parId[p.Id], p.ClientId != vehicule.ClientId)).ToList()));
        });

        return app;
    }

    private static async Task<List<PointControle>> PointsAsync(AounAutoDbContext db, Passage passage, CancellationToken ct) =>
        PointControle.Applicables(await db.PointsControle.AsNoTracking().Where(p => p.Actif && p.Reception).ToListAsync(ct),
            passage.Poste, passage.ServiceId, reception: true);

    private static PointFicheDto Dto(ReponseControle r) => new(r.PointId, r.Section, r.Libelle, r.Resultat, r.Note);

    private static IQueryable<Inspection> Requete(AounAutoDbContext db) => db.Inspections.AsNoTracking().Include(i => i.Photos);

    private static async Task<Inspection> ObtenirOuCreerAsync(AounAutoDbContext db, Guid passageId, TimeProvider horloge, ClaimsPrincipal moi, CancellationToken ct)
    {
        var inspection = await db.Inspections.Include(i => i.Photos).SingleOrDefaultAsync(i => i.PassageId == passageId, ct);
        if (inspection is not null)
            return inspection;
        inspection = new Inspection { PassageId = passageId, FaiteLe = horloge.GetUtcNow(), FaitePar = moi.FindFirstValue("name") };
        db.Inspections.Add(inspection);
        return inspection;
    }

    private static InspectionDto Dto(Inspection i, EtapePassage etape) => new(i.PassageId, i.Kilometrage, i.Carburant,
        i.Degats.Select(d => new DegatDto(d.Zone, d.Type, d.Note, d.X, d.Y, d.Z)).ToList(),
        i.Photos.OrderBy(p => p.AjouteeLe).Select(p => new PhotoDto(p.Id, p.AjouteeLe)).ToList(),
        i.ObjetsLaisses, i.Remarque, i.FaiteLe, i.FaitePar, Inspection.Modifiable(etape),
        i.Points.Select(Dto).ToList());

    private static string? Nettoyer(string? texte) => string.IsNullOrWhiteSpace(texte) ? null : texte.Trim();

    /// <summary>Coordonnée de la vue 3D : un nombre fini, dans la boîte de la voiture (quelques mètres au plus).</summary>
    private static bool PointValide(double? v) => v is null || (double.IsFinite(v.Value) && Math.Abs(v.Value) <= 10);
}
