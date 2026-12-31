using System.Globalization;
using AounAuto.Domain.Catalogue;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Gerant;

public sealed record ServiceGerantDto(
    int Id, Categorie Categorie, string Nom, int? DureeMinutes, decimal? PrixTtc, bool SurDevis,
    bool Actif, int Ordre, bool EstForfait, bool Vidange);

public sealed record ModificationService(string? Nom, int? DureeMinutes, decimal? PrixTtc, bool Actif, int Ordre, bool? Vidange = null);

public sealed record CreationService(Categorie Categorie, string? Nom, int? DureeMinutes, decimal? PrixTtc, int Ordre);

public sealed record OptionGerantDto(int Id, string Nom, decimal? PrixFixe, decimal? PourcentageSupplement, bool SurDevis, bool Actif, int Ordre);

public sealed record ModificationOption(string? Nom, decimal? PrixFixe, decimal? PourcentageSupplement, bool Actif);

/// <summary>Tous les réglages ; heures au format « HH:mm ».</summary>
public sealed record ReglagesDto(
    string? Nom, string? Adresse, string? LienGoogleMaps, string? Telephone,
    string? Ouverture, string? Fermeture, DayOfWeek[]? JoursFermeture, int PostesLavage, int PostesDetailing, int PostesMecanique,
    decimal TauxTva, decimal TauxMainOeuvreHoraire, decimal MargePieces, int DelaiRelanceMinutes);

/// <summary>Routes réservées à l'admin : catalogue complet et réglages du garage.</summary>
public static class GerantEndpoints
{
    public static IEndpointRouteBuilder MapGerant(this IEndpointRouteBuilder app)
    {
        var gerant = app.MapGroup("/api/gerant").RequireAuthorization("Admin").WithTags("Admin");

        gerant.MapGet("/catalogue/services", async (AounAutoDbContext db, CancellationToken ct) =>
            (await db.Services.AsNoTracking().ToListAsync(ct))
                .OrderBy(s => s.Categorie).ThenBy(s => s.Ordre)
                .Select(s => new ServiceGerantDto(s.Id, s.Categorie, s.Nom, s.DureeMinutes, s.PrixTtc, s.EstSurDevis, s.Actif, s.Ordre, s.EstForfait, s.Vidange))
                .ToList());

        gerant.MapPut("/catalogue/services/{id:int}", async (int id, ModificationService m, AounAutoDbContext db, CancellationToken ct) =>
        {
            if (ErreurService(m.Nom, m.DureeMinutes, m.PrixTtc) is { } erreur)
                return Results.BadRequest(new { erreur });
            var service = await db.Services.FindAsync([id], ct);
            if (service is null)
                return Results.NotFound();

            service.Nom = m.Nom!.Trim();
            service.DureeMinutes = m.DureeMinutes;
            service.PrixTtc = m.PrixTtc;
            service.Actif = m.Actif;
            service.Ordre = m.Ordre;
            service.Vidange = (m.Vidange ?? service.Vidange) && service.Categorie is not (Categorie.Lavage or Categorie.Detailing);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        gerant.MapPost("/catalogue/services", async (CreationService c, AounAutoDbContext db, CancellationToken ct) =>
        {
            if (ErreurService(c.Nom, c.DureeMinutes, c.PrixTtc) is { } erreur)
                return Results.BadRequest(new { erreur });
            var service = new Service
            {
                Categorie = c.Categorie, Nom = c.Nom!.Trim(), DureeMinutes = c.DureeMinutes, PrixTtc = c.PrixTtc,
                Ordre = c.Ordre, EstForfait = c.PrixTtc is not null,
            };
            db.Services.Add(service);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/gerant/catalogue/services/{service.Id}", new { service.Id });
        });

        gerant.MapGet("/catalogue/options", async (AounAutoDbContext db, CancellationToken ct) =>
            await db.Options.AsNoTracking().OrderBy(o => o.Ordre)
                .Select(o => new OptionGerantDto(o.Id, o.Nom, o.PrixFixe, o.PourcentageSupplement,
                    o.PrixFixe == null && o.PourcentageSupplement == null, o.Actif, o.Ordre))
                .ToListAsync(ct));

        gerant.MapPut("/catalogue/options/{id:int}", async (int id, ModificationOption m, AounAutoDbContext db, CancellationToken ct) =>
        {
            var option = await db.Options.FindAsync([id], ct);
            if (option is null)
                return Results.NotFound();
            try
            {
                option.Modifier(m.Nom ?? "", m.PrixFixe, m.PourcentageSupplement, m.Actif);
            }
            catch (ArgumentException e)
            {
                return Results.BadRequest(new { erreur = e.Message });
            }
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        gerant.MapGet("/reglages", async (AounAutoDbContext db, CancellationToken ct) =>
        {
            var r = await db.Reglages.AsNoTracking().SingleAsync(ct);
            return new ReglagesDto(r.Nom, r.Adresse, r.LienGoogleMaps, r.Telephone, Heure(r.Ouverture), Heure(r.Fermeture),
                r.JoursFermeture, r.PostesLavage, r.PostesDetailing, r.PostesMecanique, r.TauxTva, r.TauxMainOeuvreHoraire, r.MargePieces, r.DelaiRelanceMinutes);
        });

        gerant.MapPut("/reglages", async (ReglagesDto m, AounAutoDbContext db, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(m.Nom) || string.IsNullOrWhiteSpace(m.Adresse))
                return Results.BadRequest(new { erreur = "Le nom et l'adresse sont obligatoires." });
            if (!LireHeure(m.Ouverture, out var ouverture) || !LireHeure(m.Fermeture, out var fermeture) || fermeture <= ouverture)
                return Results.BadRequest(new { erreur = "Horaires invalides : la fermeture doit être après l'ouverture (format HH:mm)." });
            if (m.PostesLavage < 1 || m.PostesDetailing < 1 || m.PostesMecanique < 1 || m.DelaiRelanceMinutes < 1 || m.TauxTva < 0 || m.TauxMainOeuvreHoraire < 0 || m.MargePieces < 0)
                return Results.BadRequest(new { erreur = "Valeurs numériques invalides." });

            var r = await db.Reglages.SingleAsync(ct);
            r.Nom = m.Nom.Trim();
            r.Adresse = m.Adresse.Trim();
            r.LienGoogleMaps = string.IsNullOrWhiteSpace(m.LienGoogleMaps) ? null : m.LienGoogleMaps.Trim();
            r.Telephone = string.IsNullOrWhiteSpace(m.Telephone) ? null : m.Telephone.Trim();
            r.Ouverture = ouverture;
            r.Fermeture = fermeture;
            r.JoursFermeture = (m.JoursFermeture ?? []).Distinct().Order().ToArray();
            r.PostesLavage = m.PostesLavage;
            r.PostesDetailing = m.PostesDetailing;
            r.PostesMecanique = m.PostesMecanique;
            r.TauxTva = m.TauxTva;
            r.TauxMainOeuvreHoraire = m.TauxMainOeuvreHoraire;
            r.MargePieces = m.MargePieces;
            r.DelaiRelanceMinutes = m.DelaiRelanceMinutes;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        return app;
    }

    private static string? ErreurService(string? nom, int? duree, decimal? prix) =>
        string.IsNullOrWhiteSpace(nom) ? "Le nom du service est obligatoire."
        : prix < 0 ? "Le prix ne peut pas être négatif."
        : duree <= 0 ? "La durée doit être positive."
        : null;

    private static string Heure(TimeOnly heure) => heure.ToString("HH:mm", CultureInfo.InvariantCulture);

    private static bool LireHeure(string? texte, out TimeOnly heure) =>
        TimeOnly.TryParseExact(texte, ["HH:mm", "HH:mm:ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out heure);
}
