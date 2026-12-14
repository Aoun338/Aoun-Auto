using System.Security.Claims;
using AounAuto.Domain.Caisse;
using AounAuto.Domain.Comptes;
using AounAuto.Infrastructure.Caisse;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Caisse;

/// <param name="Avant">Valeurs actuelles de la dépense ou de la voiture visée (null pour un ajout ou si elle n'existe plus).</param>
/// <param name="Apres">Ce que la demande propose.</param>
public sealed record DemandeDto(Guid Id, DateOnly Jour, TypeCorrection Type, StatutDemande Statut, string Motif, string DemandeePar,
    DateTimeOffset DemandeeLe, string? Avant, string Apres);

/// <summary>Demandes de correction : le comptoir les envoie, l'admin les accepte ou les refuse.</summary>
public static class CorrectionsEndpoints
{
    public static IEndpointRouteBuilder MapCorrections(this IEndpointRouteBuilder app)
    {
        var caisse = app.MapGroup("/api/caisse/demandes").RequireAuthorization(AounAuto.Api.Comptes.AccesModuleHandler.Politique(AounAuto.Domain.Comptes.Modules.Caisse)).WithTags("Caisse");

        caisse.MapPost("", async (SaisieDemande s, ServiceCorrections corrections, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            try
            {
                var demande = await corrections.CreerAsync(s, CaisseEndpoints.IdDe(moi), ct);
                return Results.Created($"/api/caisse/demandes/{demande.Id}", new { demande.Id });
            }
            catch (ArgumentException e)
            {
                return Results.BadRequest(new { erreur = e.Message });
            }
        });

        caisse.MapGet("", async (StatutDemande? statut, AounAutoDbContext db, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            var requete = db.DemandesCorrection.AsNoTracking();
            if (!moi.IsInRole(Roles.Admin))
            {
                var id = CaisseEndpoints.IdDe(moi);
                requete = requete.Where(d => d.DemandeePar == id);
            }
            if (statut is { } s)
                requete = requete.Where(d => d.Statut == s);
            return await VersDtoAsync(db, await requete.OrderByDescending(d => d.DemandeeLe).Take(200).ToListAsync(ct), ct);
        });

        var admin = app.MapGroup("/api/gerant/demandes").RequireAuthorization("Admin").WithTags("Caisse");

        admin.MapPost("/{id:guid}/accepter", async (Guid id, ServiceCorrections corrections, ClaimsPrincipal moi, CancellationToken ct) =>
            Reponse(await corrections.AccepterAsync(id, CaisseEndpoints.IdDe(moi), ct)));

        admin.MapPost("/{id:guid}/refuser", async (Guid id, ServiceCorrections corrections, ClaimsPrincipal moi, CancellationToken ct) =>
            Reponse(await corrections.RefuserAsync(id, CaisseEndpoints.IdDe(moi), ct)));

        return app;
    }

    /// <summary>Demandes avec le nom de l'auteur et les valeurs actuelles de ce qu'elles visent.</summary>
    public static async Task<List<DemandeDto>> VersDtoAsync(AounAutoDbContext db, List<DemandeCorrection> demandes, CancellationToken ct)
    {
        var auteurs = demandes.Select(d => d.DemandeePar).Distinct().ToList();
        var noms = await db.Users.AsNoTracking().Where(u => auteurs.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.NomAffiche, ct);
        var depensesIds = demandes.Where(d => d.DepenseId is not null).Select(d => d.DepenseId!.Value).ToList();
        var depenses = await db.Depenses.AsNoTracking().Where(x => depensesIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var passagesIds = demandes.Where(d => d.PassageId is not null).Select(d => d.PassageId!.Value).ToList();
        var passages = await db.Passages.AsNoTracking().Include(p => p.Vehicule).Where(p => passagesIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);

        return demandes.Select(d =>
        {
            string? avant = null;
            if (d.DepenseId is { } dep && depenses.TryGetValue(dep, out var x))
                avant = $"« {x.Libelle} », {ServiceCorrections.Dt(x.Montant)}, {x.Colonne}";
            if (d.PassageId is { } pas && passages.TryGetValue(pas, out var p))
                avant = $"{p.Vehicule.Immatriculation}, {ServiceCorrections.Dt(p.MontantTtc)}, {p.Poste}";
            return new DemandeDto(d.Id, d.Jour, d.Type, d.Statut, d.Motif, noms.GetValueOrDefault(d.DemandeePar, "?"), d.DemandeeLe,
                avant, ServiceCorrections.Resume(d));
        }).ToList();
    }

    private static IResult Reponse(ResultatDecision resultat) => resultat switch
    {
        ResultatDecision.Appliquee => Results.Ok(),
        ResultatDecision.Introuvable => Results.NotFound(),
        ResultatDecision.DejaTraitee => Results.Conflict(new { erreur = "Cette demande a déjà été traitée." }),
        _ => Results.Conflict(new { erreur = "Ce que la demande corrige n'existe plus ou a changé : refusez la demande." }),
    };
}
