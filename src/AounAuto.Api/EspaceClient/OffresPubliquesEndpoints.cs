using AounAuto.Domain.Garage;
using AounAuto.Domain.Offres;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.EspaceClient;

/// <summary>Offre montrée à tout visiteur du site : sa règle, jamais le nombre de participants ni les bons.</summary>
public sealed record OffrePubliqueDto(int Id, string Nom, string? Description, TypeDeclencheur Declencheur,
    TypePoste? PosteDeclencheur, int? NombrePassages, TypeCadeau Cadeau, TypePoste? PosteCadeau, int Quantite, decimal? Pourcentage, int? MaxClients, int? ValiditeJours, DateTimeOffset? FinLe);

/// <summary>Offres de la page d'accueil publique : seulement celles que l'admin a activées, en cours et avec des places.</summary>
public static class OffresPubliquesEndpoints
{
    public static IEndpointRouteBuilder MapOffresPubliques(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/offres", async (AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            var maintenant = horloge.GetUtcNow();
            var actives = await db.Offres.AsNoTracking().Where(o => o.Etat == EtatOffre.Active).OrderBy(o => o.Id).ToListAsync(ct);
            var participants = await db.Participations.GroupBy(p => p.OffreId).Select(g => new { g.Key, N = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.N, ct);
            return actives
                .Where(o => o.EstEnCours(maintenant)
                    && ReglesOffres.PeutEntrer(o, participants.GetValueOrDefault(o.Id), dejaInscrit: false))
                .Select(o => new OffrePubliqueDto(o.Id, o.Nom, o.Description, o.Declencheur, o.PosteDeclencheur, o.NombrePassages, o.Cadeau,
                    o.PosteCadeau, o.Quantite, o.Pourcentage, o.MaxClients, o.ValiditeJours, o.FinLe))
                .ToList();
        }).WithTags("Offres");

        return app;
    }
}
