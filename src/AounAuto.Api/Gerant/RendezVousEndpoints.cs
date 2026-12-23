using AounAuto.Domain.Catalogue;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.RendezVous;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Gerant;

public sealed record RdvDto(
    Guid Id, string? Client, string Telephone, string Service, DateTimeOffset Debut, DateTimeOffset Fin, string Quand,
    StatutRdv Statut, bool Passe, bool ClientAPrevenir, OrigineRdv Origine = OrigineRdv.WhatsApp, string? Vehicule = null,
    int? Annee = null, string? Immatriculation = null, string? Categorie = null, StatutTarif? StatutPrix = null, decimal? PrixTtc = null,
    string? Options = null, string? TelephoneContact = null, string? Commentaire = null);

public sealed record DeplacementRdv(DateTimeOffset Debut);

public sealed record DepartRdvDto(DateTimeOffset Debut, bool Libre);

/// <summary>Rendez-vous côté gérant : liste, validation et refus.</summary>
public static class RendezVousEndpoints
{
    public static IEndpointRouteBuilder MapRendezVous(this IEndpointRouteBuilder app)
    {
        var groupe = app.MapGroup("/api/gerant/rdv").RequireAuthorization(AounAuto.Api.Comptes.AccesModuleHandler.Politique(AounAuto.Domain.Comptes.Modules.RendezVous)).WithTags("Rendez-vous");

        // À traiter ou à rappeler (même anciens), puis les rendez-vous validés à partir d'aujourd'hui.
        groupe.MapGet("", async (AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            var maintenant = horloge.GetUtcNow();
            var aujourdhui = HeureTunisie.Le(DateOnly.FromDateTime(HeureTunisie.De(maintenant).DateTime), TimeOnly.MinValue).ToUniversalTime();
            var semaine = maintenant.AddDays(-7);
            var liste = await db.RendezVous.AsNoTracking().Include(r => r.Client).Include(r => r.Service)
                .Where(r => r.Statut == StatutRdv.EnAttente
                            || (r.Statut == StatutRdv.ARappeler && r.TraiteLe >= semaine)
                            || (r.Statut == StatutRdv.Valide && r.Debut >= aujourdhui))
                .ToListAsync(ct);
            var categories = await db.CategoriesVehicule.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Nom, ct);
            return liste.OrderBy(r => r.Statut switch { StatutRdv.EnAttente => 0, StatutRdv.ARappeler => 1, _ => 2 })
                .ThenBy(r => r.Debut)
                .Select(r => new RdvDto(r.Id, r.Client.Nom, r.Client.Telephone, r.Service.Nom, r.Debut, r.Fin,
                    ServiceRendezVous.Format(r.Debut), r.Statut, r.Debut <= maintenant,
                    ServiceRendezVous.ARenvoyer(r, maintenant), r.Origine, r.VehiculeDescription, r.AnneeVehicule, r.Immatriculation,
                    r.CategorieVehiculeId is { } c && categories.TryGetValue(c, out var nom) ? nom : null,
                    r.StatutPrixAnnonce, r.PrixAnnonceTtc, r.Options, r.TelephoneContact, r.Commentaire))
                .ToList();
        });

        groupe.MapPost("/{id:guid}/valider", (Guid id, ServiceRendezVous service, CancellationToken ct) => DeciderAsync(id, true, service, ct));
        groupe.MapPost("/{id:guid}/refuser", (Guid id, ServiceRendezVous service, CancellationToken ct) => DeciderAsync(id, false, service, ct));
        groupe.MapPost("/{id:guid}/prevenir", async (Guid id, ServiceRendezVous service, CancellationToken ct) =>
            await service.RenvoyerNotificationAsync(id, ct) is { } envoi
                ? Results.Ok(new { envoiWhatsApp = envoi })
                : Results.Conflict(new { erreur = "Il n'y a pas de message à renvoyer." }));

        // Le client ne vient plus : le créneau se libère, le planning propose à qui le donner.
        groupe.MapPost("/{id:guid}/annuler", async (Guid id, ServiceRendezVous service, CancellationToken ct) =>
            await service.AnnulerAsync(id, ct) ? Results.NoContent() : Results.Conflict(new { erreur = "Ce rendez-vous est déjà annulé ou n'existe plus." }));

        groupe.MapGet("/{id:guid}/creneaux", async (Guid id, DateOnly jour, ServiceRendezVous service, CancellationToken ct) =>
            await service.JourneePourDeplacerAsync(id, jour, ct) is { } departs
                ? Results.Ok(departs.Select(d => new DepartRdvDto(HeureTunisie.De(d.Debut), d.Libre)))
                : Results.NotFound());

        groupe.MapPost("/{id:guid}/deplacer", async (Guid id, DeplacementRdv d, ServiceRendezVous service, CancellationToken ct) =>
        {
            var resultat = await service.DeplacerAsync(id, d.Debut, ct);
            return resultat.Etat switch
            {
                EtatDecision.Faite => Results.Ok(new { envoiWhatsApp = resultat.EnvoiClient }),
                EtatDecision.Introuvable => Results.NotFound(),
                EtatDecision.CreneauIndisponible => Results.Conflict(new { erreur = "Cette heure n'est plus libre : choisissez-en une autre." }),
                _ => Results.Conflict(new { erreur = "Ce rendez-vous est déjà à cette heure, ou il a été annulé." }),
            };
        });
        return app;
    }

    private static async Task<IResult> DeciderAsync(Guid id, bool valider, ServiceRendezVous service, CancellationToken ct)
    {
        var resultat = await service.DeciderAsync(id, valider, ct);
        return resultat.Etat switch
        {
            EtatDecision.Faite => Results.Ok(new { envoiWhatsApp = resultat.EnvoiClient }),
            EtatDecision.Introuvable => Results.NotFound(),
            EtatDecision.PosteOccupe => Results.Conflict(new { erreur = "Une voiture à l'atelier occupe le poste à cette heure. Mettez à jour sa durée dans Atelier, ou refusez la demande." }),
            EtatDecision.CreneauPasse => Results.Conflict(new { erreur = "Ce créneau est déjà passé : refusez la demande et appelez le client." }),
            _ => Results.Conflict(new { erreur = "Cette demande a déjà été traitée." }),
        };
    }
}
