using AounAuto.Api.Comptes;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;

namespace AounAuto.Api.Achats;

/// <summary>Tableau de bord des achats et du stock, export Excel et résumé PDF (accès « tous les achats »).</summary>
public static class TableauAchatsEndpoints
{
    public static IEndpointRouteBuilder MapTableauAchats(this IEndpointRouteBuilder app)
    {
        var groupe = app.MapGroup("/api/achats").RequireAuthorization(AccesModuleHandler.Politique(Modules.AchatsTous)).WithTags("Achats");

        groupe.MapGet("/tableau-de-bord", async (DateOnly? du, DateOnly? au, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            var (d, erreur) = await ChargerAsync(du, au, db, horloge, ct);
            return d is null ? Results.BadRequest(new { erreur }) : Results.Ok(d.Tableau);
        });

        groupe.MapGet("/export/excel", async (DateOnly? du, DateOnly? au, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            var (d, erreur) = await ChargerAsync(du, au, db, horloge, ct);
            return d is null ? Results.BadRequest(new { erreur }) : Results.File(ExportsAchats.Excel(d),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", ExportsAchats.NomFichier(d.Du, d.Au, "xlsx"));
        });

        groupe.MapGet("/export/pdf", async (DateOnly? du, DateOnly? au, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            var (d, erreur) = await ChargerAsync(du, au, db, horloge, ct);
            return d is null ? Results.BadRequest(new { erreur }) : Results.File(ExportsAchats.Pdf(d), "application/pdf",
                ExportsAchats.NomFichier(d.Du, d.Au, "pdf"));
        });

        return app;
    }

    /// <summary>Sans dates : du 1er du mois à aujourd'hui (heure de Tunis).</summary>
    private static async Task<(DonneesRapport? Donnees, string? Erreur)> ChargerAsync(DateOnly? du, DateOnly? au, AounAutoDbContext db,
        TimeProvider horloge, CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        var aujourdhui = HeureTunisie.Jour(maintenant);
        var fin = au ?? aujourdhui;
        var debut = du ?? new DateOnly(fin.Year, fin.Month, 1);
        if (RapportAchats.VerifierPeriode(debut, fin) is { } erreur)
            return (null, erreur);
        return (await RapportAchats.ChargerAsync(db, debut, fin, maintenant, ct), null);
    }
}
