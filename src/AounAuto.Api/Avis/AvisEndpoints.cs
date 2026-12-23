using System.Security.Claims;
using AounAuto.Api.Comptes;
using AounAuto.Domain.Avis;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Garage;
using AounAuto.Infrastructure.Avis;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Avis;

/// <summary>Ce que voit le client par son lien. <paramref name="LienGoogle"/> arrive dès qu'il a répondu, quelle que soit sa note.</summary>
public sealed record AvisClientDto(string Garage, string? Prenom, string? Voiture, DateTimeOffset VisiteLe, int? Note, string? Commentaire,
    bool Modifiable, string? LienGoogle);

public sealed record ReponseAvis(int Note, string? Commentaire);

public sealed record AvisDto(Guid Id, int Note, string? Commentaire, DateTimeOffset RepondueLe, string? Client, string Telephone,
    string? Voiture, string Immatriculation, string Travaux, TypePoste Poste, DateTimeOffset? VisiteLe, bool ATraiter,
    DateTimeOffset? TraiteeLe, string? TraiteePar, string? Suivi);

/// <summary>Chiffres des 90 derniers jours et derniers avis reçus.</summary>
/// <param name="NonParties">Demandes que WhatsApp a refusées (modèle pas encore validé, numéro sans WhatsApp…).</param>
public sealed record TableauAvisDto(decimal? Moyenne, int Reponses, int Demandes, int NonParties, bool Actif, List<AvisDto> Avis);

public sealed record SuiviAvis(string? Suivi);

/// <param name="SiteClientRegle">Faux : l'adresse du site client manque sur le serveur, aucune demande ne peut partir.</param>
public sealed record ReglagesAvisDto(bool Actif, string? LienGoogle, int JoursEntreDemandes, int NoteAlerte, bool SiteClientRegle = true);

/// <summary>Avis des clients : page publique du lien, suivi par le gérant, réglages de l'admin.</summary>
public static class AvisEndpoints
{
    private const int NombreAvis = 100;
    private const int JoursChiffres = 90;

    public static IEndpointRouteBuilder MapAvis(this IEndpointRouteBuilder app)
    {
        // Sans connexion : le jeton du lien (128 bits au hasard) suffit et ne donne que cette visite, sans téléphone ni plaque ni montant.
        var publique = app.MapGroup("/api/avis").WithTags("Avis");
        publique.MapGet("/{jeton}", LireAsync);
        publique.MapPut("/{jeton}", async (string jeton, ReponseAvis r, AounAutoDbContext db, ServiceAvis avis, TimeProvider horloge, CancellationToken ct) =>
        {
            if (r.Note is < 1 or > 5)
                return Results.BadRequest(new { erreur = "Choisissez une note de 1 à 5 étoiles." });
            if (r.Commentaire?.Trim().Length > DemandeAvis.CommentaireMaximum)
                return Results.BadRequest(new { erreur = $"Commentaire trop long ({DemandeAvis.CommentaireMaximum} caractères au maximum)." });
            return await avis.RepondreAsync(jeton, r.Note, r.Commentaire, ct) switch
            {
                EtatReponse.Enregistree => await LireAsync(jeton, db, horloge, ct),
                EtatReponse.Introuvable => Results.NotFound(new { erreur = "Ce lien n'existe pas." }),
                EtatReponse.Expiree => Results.Conflict(new { erreur = "Ce lien a expiré." }),
                _ => Results.Conflict(new { erreur = "Le garage a déjà pris en compte votre avis. Merci !" }),
            };
        });

        var gerant = app.MapGroup("/api/gerant/avis").RequireAuthorization(AccesModuleHandler.Politique(Modules.Avis)).WithTags("Avis");
        gerant.MapGet("", async (AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            var reglages = await db.ReglagesAvis.AsNoTracking().SingleAsync(ct);
            var depuis = horloge.GetUtcNow().AddDays(-JoursChiffres);
            var recentes = await db.DemandesAvis.AsNoTracking().Where(d => d.DemandeLe >= depuis)
                .Select(d => new { d.Note, Echec = d.Resultat.StartsWith(DemandeAvis.PrefixeEchec) }).ToListAsync(ct);
            var notes = recentes.Where(d => d.Note != null).Select(d => (decimal)d.Note!.Value).ToList();
            var avis = await db.DemandesAvis.AsNoTracking().Where(d => d.Note != null)
                .Join(db.Passages, d => d.PassageId, p => p.Id, (d, p) => new
                {
                    ATraiter = d.Note <= reglages.NoteAlerte && d.TraiteeLe == null, d, p.Client, p.Vehicule, p.Travaux, p.Poste, p.PayeeLe,
                })
                // Les clients à rappeler d'abord, puis les avis les plus récents.
                .OrderByDescending(x => x.ATraiter).ThenByDescending(x => x.d.RepondueLe).Take(NombreAvis)
                .ToListAsync(ct);
            return new TableauAvisDto(notes.Count == 0 ? null : Math.Round(notes.Average(), 1, MidpointRounding.AwayFromZero), notes.Count,
                recentes.Count(d => !d.Echec), recentes.Count(d => d.Echec), reglages.Actif,
                avis.Select(x => new AvisDto(x.d.Id, x.d.Note!.Value, x.d.Commentaire, x.d.RepondueLe!.Value, x.Client.Nom, x.Client.Telephone,
                    x.Vehicule.Modele, x.Vehicule.Immatriculation, x.Travaux, x.Poste, x.PayeeLe, x.ATraiter, x.d.TraiteeLe, x.d.TraiteePar,
                    x.d.Suivi)).ToList());
        });

        gerant.MapPut("/{id:guid}/suivi", async (Guid id, SuiviAvis s, AounAutoDbContext db, ClaimsPrincipal moi, TimeProvider horloge, CancellationToken ct) =>
        {
            var suivi = s.Suivi?.Trim();
            if (string.IsNullOrEmpty(suivi) || suivi.Length > DemandeAvis.SuiviMaximum)
                return Results.BadRequest(new { erreur = $"Notez ce qui a été fait ({DemandeAvis.SuiviMaximum} caractères au maximum)." });
            var demande = await db.DemandesAvis.SingleOrDefaultAsync(d => d.Id == id && d.Note != null, ct);
            if (demande is null)
                return Results.NotFound();
            demande.Suivi = suivi;
            demande.TraiteeLe = horloge.GetUtcNow();
            demande.TraiteePar = moi.Identity?.Name is { Length: > 100 } nom ? nom[..100] : moi.Identity?.Name;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        var admin = app.MapGroup("/api/admin/avis/reglages").RequireAuthorization("Admin").WithTags("Avis");
        admin.MapGet("", async (AounAutoDbContext db, ServiceAvis avis, CancellationToken ct) =>
        {
            var r = await db.ReglagesAvis.AsNoTracking().SingleAsync(ct);
            return new ReglagesAvisDto(r.Actif, r.LienGoogle, r.JoursEntreDemandes, r.NoteAlerte, avis.OrigineSite is not null);
        });
        admin.MapPut("", async (ReglagesAvisDto m, AounAutoDbContext db, CancellationToken ct) =>
        {
            var lien = string.IsNullOrWhiteSpace(m.LienGoogle) ? null : m.LienGoogle.Trim();
            if (lien is not null && !ReglagesAvis.LienAcceptable(lien))
                return Results.BadRequest(new { erreur = "Collez le lien d'avis de votre fiche Google (il commence par https://g.page/ ou https://search.google.com/)." });
            if (m.JoursEntreDemandes is < ReglagesAvis.JoursMinimum or > ReglagesAvis.JoursMaximum)
                return Results.BadRequest(new { erreur = $"Délai entre deux demandes : de {ReglagesAvis.JoursMinimum} à {ReglagesAvis.JoursMaximum} jours." });
            if (m.NoteAlerte is < 1 or > 4)
                return Results.BadRequest(new { erreur = "Note d'alerte : de 1 à 4." });
            var r = await db.ReglagesAvis.SingleAsync(ct);
            (r.Actif, r.LienGoogle, r.JoursEntreDemandes, r.NoteAlerte) = (m.Actif, lien, m.JoursEntreDemandes, m.NoteAlerte);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        return app;
    }

    private static async Task<IResult> LireAsync(string jeton, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct)
    {
        var x = await db.DemandesAvis.AsNoTracking().Where(d => d.Jeton == jeton)
            .Join(db.Passages, d => d.PassageId, p => p.Id, (d, p) => new { d, p.Client.Nom, p.Vehicule.Modele, p.PayeeLe, p.RecueLe })
            .SingleOrDefaultAsync(ct);
        if (x is null)
            return Results.NotFound(new { erreur = "Ce lien n'existe pas." });
        var garage = await db.Reglages.AsNoTracking().Select(r => r.Nom).SingleAsync(ct);
        var lien = x.d.Note is null ? null : await db.ReglagesAvis.AsNoTracking().Select(r => r.LienGoogle).SingleAsync(ct);
        return Results.Ok(new AvisClientDto(garage, x.Nom, x.Modele, x.PayeeLe ?? x.RecueLe, x.d.Note, x.d.Commentaire,
            x.d.TraiteeLe is null && x.d.EstOuverte(horloge.GetUtcNow()), lien));
    }
}
