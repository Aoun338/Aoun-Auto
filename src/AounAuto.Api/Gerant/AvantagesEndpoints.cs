using AounAuto.Domain.Comptes;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.Offres;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Gerant;

public sealed record UtilisationAvantage(string? Reference);
public sealed record AccordOffres(bool Accepte);

/// <summary>Avantages des clients à l'atelier (admin et comptoir) : voir, utiliser, retirer ; accord pour les offres WhatsApp.</summary>
public static class AvantagesEndpoints
{
    public static IEndpointRouteBuilder MapAvantages(this IEndpointRouteBuilder app)
    {
        var passages = app.MapGroup("/api/gerant/passages/{id:guid}").RequireAuthorization(AounAuto.Api.Comptes.AccesModuleHandler.Politique(AounAuto.Domain.Comptes.Modules.Atelier)).WithTags("Atelier");

        passages.MapGet("/avantages", async (Guid id, AounAutoDbContext db, ServiceOffres offres, CancellationToken ct) =>
        {
            var passage = await db.Passages.AsNoTracking().Where(p => p.Id == id).Select(p => new { p.ClientId, p.Poste }).SingleOrDefaultAsync(ct);
            return passage is null ? Results.NotFound() : Results.Ok(await offres.AvantagesAsync(passage.ClientId, passage.Poste, ct));
        });

        passages.MapPost("/avantage", async (Guid id, UtilisationAvantage u, ServiceOffres offres, CancellationToken ct) =>
            string.IsNullOrWhiteSpace(u.Reference)
                ? Results.BadRequest(new { erreur = "Choisissez un avantage." })
                : await offres.UtiliserAsync(id, u.Reference, ct) switch
                {
                    ResultatUtilisation.Ok => Results.Ok(),
                    ResultatUtilisation.DejaUnAvantage => Results.Conflict(new { erreur = "Cette voiture a déjà un avantage." }),
                    ResultatUtilisation.Introuvable => Results.NotFound(),
                    _ => Results.BadRequest(new { erreur = "Cet avantage ne s'applique pas à cette voiture (étape, montant ou poste)." }),
                });

        passages.MapDelete("/avantage", async (Guid id, ServiceOffres offres, CancellationToken ct) =>
            await offres.RetirerAsync(id, ct)
                ? Results.NoContent()
                : Results.BadRequest(new { erreur = "Rien à retirer, ou la voiture est déjà annoncée prête." }));

        app.MapPut("/api/gerant/clients/{telephone}/accepte-offres", async (string telephone, AccordOffres a, AounAutoDbContext db,
            TimeProvider horloge, CancellationToken ct) =>
        {
            if (!NumeroTelephone.TryNormaliser(telephone, out var numero))
                return Results.BadRequest(new { erreur = "Numéro de téléphone tunisien invalide." });
            var maintenant = horloge.GetUtcNow();
            var modifies = await db.Clients.Where(c => c.Telephone == numero)
                .ExecuteUpdateAsync(c => c.SetProperty(x => x.AccepteOffres, a.Accepte).SetProperty(x => x.AccepteOffresLe, maintenant), ct);
            return modifies == 1 ? Results.NoContent() : Results.NotFound();
        }).RequireAuthorization(AounAuto.Api.Comptes.AccesModuleHandler.Politique(AounAuto.Domain.Comptes.Modules.Atelier)).WithTags("Atelier");

        return app;
    }
}
