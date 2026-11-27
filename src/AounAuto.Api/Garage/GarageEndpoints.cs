using System.Globalization;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Garage;

/// <summary>Infos publiques du garage : pas de taux internes (TVA, marge, main d'œuvre).</summary>
public sealed record GarageDto(
    string Nom, string Adresse, string? LienGoogleMaps, string? Telephone,
    string Ouverture, string Fermeture, string[] JoursFermeture);

public static class GarageEndpoints
{
    // Table fixe : les images Docker légères n'embarquent pas la culture fr-FR.
    private static readonly string[] Jours = ["Dimanche", "Lundi", "Mardi", "Mercredi", "Jeudi", "Vendredi", "Samedi"];

    public static IEndpointRouteBuilder MapGarage(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/garage", async (AounAutoDbContext db, CancellationToken ct) =>
        {
            var r = await db.Reglages.AsNoTracking().SingleAsync(ct);
            return new GarageDto(
                r.Nom, r.Adresse, r.LienGoogleMaps, r.Telephone,
                r.Ouverture.ToString("HH:mm", CultureInfo.InvariantCulture),
                r.Fermeture.ToString("HH:mm", CultureInfo.InvariantCulture),
                r.JoursFermeture.Select(NomDuJour).ToArray());
        }).WithTags("Garage");

        return app;
    }

    private static string NomDuJour(DayOfWeek jour) => Jours[(int)jour];
}
