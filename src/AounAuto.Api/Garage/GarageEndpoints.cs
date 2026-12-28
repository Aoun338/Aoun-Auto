using System.Globalization;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Reglages;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Garage;

/// <summary>Un poste utilisé par ce garage et son nom à l'écran (« Vidange » pour le poste mécanique d'un garage sans mécanique).</summary>
public sealed record PosteGarageDto(TypePoste Cle, string Nom);

/// <summary>Infos publiques du garage : pas de taux internes (TVA, marge, main d'œuvre).</summary>
public sealed record GarageDto(
    string Nom, string Adresse, string? LienGoogleMaps, string? Telephone,
    string Ouverture, string Fermeture, string[] JoursFermeture, string? SiteClient = null,
    string[]? Modules = null, IReadOnlyList<string>? Activites = null, PosteGarageDto[]? Postes = null, IdentiteDto? Identite = null);

public static class GarageEndpoints
{

    public static IEndpointRouteBuilder MapGarage(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/garage", async (AounAutoDbContext db, IConfiguration configuration, CancellationToken ct) =>
        {
            var r = await db.Reglages.AsNoTracking().SingleAsync(ct);
            var modules = await db.ModulesGarageAsync(ct);
            return new GarageDto(
                r.Nom, r.Adresse, r.LienGoogleMaps, r.Telephone,
                r.Ouverture.ToString("HH:mm", CultureInfo.InvariantCulture),
                r.Fermeture.ToString("HH:mm", CultureInfo.InvariantCulture),
                r.JoursFermeture.Select(JoursFrancais.Nom).ToArray(),
                configuration["SiteClient:Adresse"],
                ModulesGarage.Tous.Where(e => modules.Actif(e.Cle)).Select(e => e.Cle).ToArray(),
                modules.NomsActivites(),
                modules.Postes.Select(p => new PosteGarageDto(p, modules.NomPoste(p))).ToArray(),
                await IdentiteEndpoints.LireAsync(db, r, ct));
        }).WithTags("Garage");

        return app;
    }

}
