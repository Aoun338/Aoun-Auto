using System.Net;
using AounAuto.Domain.Garage;
using AounAuto.Infrastructure.Atelier;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Garage;

/// <summary>Ce que les deux applis lisent pour s'habiller aux couleurs du garage.</summary>
/// <param name="AounAuto">Vrai : les images fournies avec l'appli (logo, icône, studio) sont les bonnes.</param>
/// <param name="Images">Images envoyées par l'admin : emplacement → adresse.</param>
public sealed record IdentiteDto(bool AounAuto, string Initiales, CouleursGarage? Couleurs, Dictionary<string, string> Images);

public sealed record EmplacementDto(string Cle, string Nom, string Description, string Groupe, bool Transparente, string? Url);

public sealed record IdentiteAdminDto(string Nom, string? CouleurBarre, string? CouleurAction, EmplacementDto[] Images);

public sealed record SaisieIdentite(string? Nom, string? CouleurBarre, string? CouleurAction);

/// <summary>Page « Identité du garage » : nom, logo, couleurs et photos, réglés par l'admin.</summary>
public static class IdentiteEndpoints
{
    private const long TailleMaximum = 4 * 1024 * 1024;

    public static IEndpointRouteBuilder MapIdentite(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/admin/identite").RequireAuthorization("Admin").WithTags("Admin");

        admin.MapGet("", async (AounAutoDbContext db, CancellationToken ct) =>
        {
            var r = await db.Reglages.AsNoTracking().SingleAsync(ct);
            var images = await LireImagesAsync(db, ct);
            return new IdentiteAdminDto(r.Nom, r.CouleurBarre, r.CouleurAction,
                [.. IdentiteGarage.Images.Select(i => new EmplacementDto(i.Cle, i.Nom, i.Description, i.Groupe, i.Transparente, images.GetValueOrDefault(i.Cle)))]);
        });

        admin.MapPut("", async (SaisieIdentite s, AounAutoDbContext db, CancellationToken ct) =>
        {
            var nom = s.Nom?.Trim() ?? "";
            if (nom.Length is 0 or > 60)
                return Results.BadRequest(new { erreur = "Le nom du garage est obligatoire (60 caractères au plus)." });
            var barre = CouleursGarage.Lire(s.CouleurBarre);
            var action = CouleursGarage.Lire(s.CouleurAction);
            if ((barre is null && !string.IsNullOrWhiteSpace(s.CouleurBarre)) || (action is null && !string.IsNullOrWhiteSpace(s.CouleurAction)))
                return Results.BadRequest(new { erreur = "Couleur invalide : utilisez la forme #1E293B." });
            if (barre is not null && !CouleursGarage.AssezSombre(barre))
                return Results.BadRequest(new { erreur = "La couleur de la barre est trop claire : le texte blanc ne se lirait pas. Choisissez une couleur plus foncée." });

            var r = await db.Reglages.SingleAsync(ct);
            (r.Nom, r.CouleurBarre, r.CouleurAction) = (nom, barre, action);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        admin.MapPost("/images/{cle}", async (string cle, IFormFile? image, AounAutoDbContext db, IStockagePhotos stockage, TimeProvider horloge, CancellationToken ct) =>
        {
            if (IdentiteGarage.Trouver(cle) is null)
                return Results.NotFound(new { erreur = "Emplacement inconnu." });
            if (image is null || image.Length == 0)
                return Results.BadRequest(new { erreur = "Aucune image reçue." });
            if (image.Length > TailleMaximum)
                return Results.BadRequest(new { erreur = "Image trop lourde (4 Mo au maximum)." });

            using var memoire = new MemoryStream((int)image.Length);
            await image.CopyToAsync(memoire, ct);
            if (FormatImage.Detecter(memoire.GetBuffer().AsSpan(0, (int)memoire.Length)) is not var (type, extension))
                return Results.BadRequest(new { erreur = "Ce fichier n'est pas une image PNG, JPEG ou WebP." });

            var fichier = $"identite/{Guid.NewGuid():N}.{extension}";
            memoire.Position = 0;
            await stockage.EnregistrerAsync(fichier, memoire, ct);
            string? ancien;
            try
            {
                var ligne = await db.ImagesGarage.SingleOrDefaultAsync(i => i.Cle == cle, ct);
                ancien = ligne?.Fichier;
                if (ligne is null)
                    db.ImagesGarage.Add(ligne = new ImageGarage { Cle = cle });
                (ligne.Fichier, ligne.TypeContenu, ligne.ModifieeLe) = (fichier, type, horloge.GetUtcNow());
                await db.SaveChangesAsync(ct);
            }
            catch
            {
                stockage.Supprimer(fichier); // pas de fichier orphelin si la base refuse
                throw;
            }
            if (ancien is not null)
                stockage.Supprimer(ancien);
            return Results.Ok(new { url = Adresse(cle, fichier) });
        }).DisableAntiforgery(); // appel authentifié par jeton Bearer, pas par cookie : pas de risque CSRF

        admin.MapDelete("/images/{cle}", async (string cle, AounAutoDbContext db, IStockagePhotos stockage, CancellationToken ct) =>
        {
            if (await db.ImagesGarage.SingleOrDefaultAsync(i => i.Cle == cle, ct) is { } ligne)
            {
                db.ImagesGarage.Remove(ligne);
                await db.SaveChangesAsync(ct);
                stockage.Supprimer(ligne.Fichier);
            }
            return Results.NoContent();
        });

        var garage = app.MapGroup("/api/garage").WithTags("Garage");

        garage.MapGet("/images/{cle}", async (string cle, AounAutoDbContext db, IStockagePhotos stockage, HttpContext http, CancellationToken ct) =>
        {
            var ligne = await db.ImagesGarage.AsNoTracking().SingleOrDefaultAsync(i => i.Cle == cle, ct);
            if (ligne is null || stockage.Ouvrir(ligne.Fichier) is not { } flux)
                return Results.NotFound();
            // L'adresse change à chaque nouvelle image (?v=) : le navigateur peut la garder.
            http.Response.Headers.CacheControl = http.Request.Query.ContainsKey("v") ? "public, max-age=31536000, immutable" : "no-cache";
            return Results.File(flux, ligne.TypeContenu);
        });

        // Icône de l'appli à une adresse fixe (onglet, écran d'accueil, notifications) : celle de l'admin, celle d'Aoun Auto, sinon les initiales.
        garage.MapGet("/icone", async (AounAutoDbContext db, IStockagePhotos stockage, IWebHostEnvironment site, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "public, max-age=300";
            var ligne = await db.ImagesGarage.AsNoTracking().SingleOrDefaultAsync(i => i.Cle == IdentiteGarage.Icone, ct);
            if (ligne is not null && stockage.Ouvrir(ligne.Fichier) is { } flux)
                return Results.File(flux, ligne.TypeContenu);
            var r = await db.Reglages.AsNoTracking().SingleAsync(ct);
            if (IdentiteGarage.EstAounAuto(r.Nom) && site.WebRootFileProvider.GetFileInfo("icon-512.png") is { Exists: true } origine)
                return Results.File(origine.CreateReadStream(), "image/png");
            var couleurs = CouleursGarage.Calculer(r.CouleurBarre, r.CouleurAction);
            return Results.Text($"""
                <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 512 512"><rect width="512" height="512" fill="{couleurs?.Action ?? "#1E293B"}"/><text x="256" y="256" dy=".35em" text-anchor="middle" font-family="system-ui,sans-serif" font-weight="700" font-size="220" fill="{couleurs?.ActionTexte ?? "#FFFFFF"}">{WebUtility.HtmlEncode(IdentiteGarage.Initiales(r.Nom))}</text></svg>
                """, "image/svg+xml");
        });

        // Fiche d'installation de l'appli de gestion sur le téléphone, au nom du garage.
        garage.MapGet("/manifeste-gestion", async (AounAutoDbContext db, CancellationToken ct) =>
        {
            var r = await db.Reglages.AsNoTracking().SingleAsync(ct);
            return Results.Json(new
            {
                name = r.Nom, short_name = r.Nom, description = $"Gestion du garage {r.Nom}.", lang = "fr",
                id = "/", start_url = "/", scope = "/", display = "standalone",
                background_color = "#F8FAFC", theme_color = r.CouleurBarre ?? "#0F172A",
                icons = new[] { new { src = "/api/garage/icone", sizes = "512x512" }, new { src = "/api/garage/icone", sizes = "192x192" } },
            }, contentType: "application/manifest+json");
        });

        return app;
    }

    public static async Task<IdentiteDto> LireAsync(AounAutoDbContext db, ReglagesGarage r, CancellationToken ct) =>
        new(IdentiteGarage.EstAounAuto(r.Nom), IdentiteGarage.Initiales(r.Nom), CouleursGarage.Calculer(r.CouleurBarre, r.CouleurAction), await LireImagesAsync(db, ct));

    private static async Task<Dictionary<string, string>> LireImagesAsync(AounAutoDbContext db, CancellationToken ct) =>
        (await db.ImagesGarage.AsNoTracking().ToListAsync(ct)).ToDictionary(i => i.Cle, i => Adresse(i.Cle, i.Fichier));

    private static string Adresse(string cle, string fichier) => $"/api/garage/images/{cle}?v={Path.GetFileNameWithoutExtension(fichier)[..12]}";
}
