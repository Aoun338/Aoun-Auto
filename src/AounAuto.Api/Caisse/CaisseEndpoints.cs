using System.Security.Claims;
using AounAuto.Domain.Caisse;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Caisse;

public sealed record SaisieDepense(string? Libelle, decimal Montant, ColonneDepense Colonne);

/// <summary>Caisse du jour : résumé, dépenses, fermeture. Admin (rôle gérant) et comptoir (rôle employé).</summary>
public static class CaisseEndpoints
{
    /// <summary>Un jour au format aaaa-mm-jj (distingue /api/caisse/2026-12-09 de /api/caisse/demandes).</summary>
    public const string RouteJour = "{jour:regex(^\\d{{4}}-\\d{{2}}-\\d{{2}}$)}";

    private const string MessageCorrection = "Ce jour est fermé ou passé : envoyez une demande de correction.";

    public static IEndpointRouteBuilder MapCaisse(this IEndpointRouteBuilder app)
    {
        var groupe = app.MapGroup("/api/caisse").RequireAuthorization(AounAuto.Api.Comptes.AccesModuleHandler.Politique(AounAuto.Domain.Comptes.Modules.Caisse)).WithTags("Caisse");

        groupe.MapGet(RouteJour, async (DateOnly jour, AounAutoDbContext db, TimeProvider horloge, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            var maintenant = horloge.GetUtcNow();
            if (jour > HeureTunisie.Jour(maintenant))
                return Results.BadRequest(new { erreur = "Ce jour n'est pas encore arrivé." });
            return Results.Ok(await LectureCaisse.LireAsync(db, jour, maintenant, Auteur(moi), ct));
        });

        groupe.MapPost(RouteJour + "/depenses", async (DateOnly jour, SaisieDepense s, AounAutoDbContext db, TimeProvider horloge,
            ClaimsPrincipal moi, CancellationToken ct) =>
        {
            var maintenant = horloge.GetUtcNow();
            if (jour > HeureTunisie.Jour(maintenant))
                return Results.BadRequest(new { erreur = "Ce jour n'est pas encore arrivé." });
            if (!await PeutModifierAsync(db, jour, moi, maintenant, ct))
                return Results.Json(new { erreur = MessageCorrection }, statusCode: StatusCodes.Status403Forbidden);
            Depense depense;
            try
            {
                depense = Depense.Creer(jour, s.Libelle, s.Montant, s.Colonne, IdDe(moi), maintenant);
            }
            catch (ArgumentException e)
            {
                return Results.BadRequest(new { erreur = e.Message });
            }
            db.Depenses.Add(depense);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/caisse/depenses/{depense.Id}", new { depense.Id });
        });

        groupe.MapPut("/depenses/{id:guid}", async (Guid id, SaisieDepense s, AounAutoDbContext db, TimeProvider horloge,
            ClaimsPrincipal moi, CancellationToken ct) =>
        {
            var depense = await db.Depenses.SingleOrDefaultAsync(d => d.Id == id, ct);
            if (depense is null)
                return Results.NotFound();
            if (depense.AchatId is not null)
                return Results.BadRequest(new { erreur = AounAuto.Infrastructure.Caisse.ServiceCorrections.MessageDepenseAchat });
            if (!await PeutModifierAsync(db, depense.Jour, moi, horloge.GetUtcNow(), ct))
                return Results.Json(new { erreur = MessageCorrection }, statusCode: StatusCodes.Status403Forbidden);
            try
            {
                depense.Modifier(s.Libelle, s.Montant, s.Colonne);
            }
            catch (ArgumentException e)
            {
                return Results.BadRequest(new { erreur = e.Message });
            }
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        groupe.MapDelete("/depenses/{id:guid}", async (Guid id, AounAutoDbContext db, TimeProvider horloge, ClaimsPrincipal moi,
            CancellationToken ct) =>
        {
            var depense = await db.Depenses.SingleOrDefaultAsync(d => d.Id == id, ct);
            if (depense is null)
                return Results.NotFound();
            if (depense.AchatId is not null)
                return Results.BadRequest(new { erreur = AounAuto.Infrastructure.Caisse.ServiceCorrections.MessageDepenseAchat });
            if (!await PeutModifierAsync(db, depense.Jour, moi, horloge.GetUtcNow(), ct))
                return Results.Json(new { erreur = MessageCorrection }, statusCode: StatusCodes.Status403Forbidden);
            db.Depenses.Remove(depense);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        groupe.MapPost(RouteJour + "/fermeture", async (DateOnly jour, AounAutoDbContext db, TimeProvider horloge, ClaimsPrincipal moi,
            CancellationToken ct) =>
        {
            var maintenant = horloge.GetUtcNow();
            if (jour > HeureTunisie.Jour(maintenant))
                return Results.BadRequest(new { erreur = "Ce jour n'est pas encore arrivé." });
            if (await db.CloturesCaisse.AnyAsync(c => c.Jour == jour, ct))
                return Results.Conflict(new { erreur = "La caisse de ce jour est déjà fermée." });

            var recettes = await LectureCaisse.RecettesAsync(db, jour, ct);
            var depenses = await db.Depenses.AsNoTracking().Where(d => d.Jour == jour).Select(d => new { d.Colonne, d.Montant }).ToListAsync(ct);
            db.CloturesCaisse.Add(CalculCaisse.Cloturer(jour, maintenant, IdDe(moi), recettes.Select(r => (r.Poste, r.Montant)),
                depenses.Select(d => (d.Colonne, d.Montant))));
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // Deux fermetures en même temps : la clé (le jour) n'en garde qu'une.
                return Results.Conflict(new { erreur = "La caisse de ce jour est déjà fermée." });
            }
            return Results.Ok(await LectureCaisse.LireAsync(db, jour, maintenant, Auteur(moi), ct));
        });

        return app;
    }

    public static Guid IdDe(ClaimsPrincipal moi) => Guid.Parse(moi.FindFirstValue("sub")!);

    /// <summary>null pour l'admin (il voit toutes les demandes), sinon l'id du comptoir.</summary>
    public static Guid? Auteur(ClaimsPrincipal moi) => moi.IsInRole(Roles.Admin) ? null : IdDe(moi);

    /// <summary>L'admin peut toujours ; le gérant et le comptoir seulement aujourd'hui, caisse ouverte.</summary>
    private static async Task<bool> PeutModifierAsync(AounAutoDbContext db, DateOnly jour, ClaimsPrincipal moi, DateTimeOffset maintenant,
        CancellationToken ct) =>
        moi.IsInRole(Roles.Admin)
        || LectureCaisse.ModifiableParComptoir(jour, await db.CloturesCaisse.AnyAsync(c => c.Jour == jour, ct), maintenant);
}
