using AounAuto.Domain.Comptes;
using AounAuto.Domain.Garage;
using AounAuto.Api.Garage;
using AounAuto.Domain.Offres;
using AounAuto.Domain.Reglages;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.Offres;
using Hangfire;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Gerant;

public sealed record SaisieOffre(string? Nom, string? Description, TypeDeclencheur? Declencheur, TypePoste? PosteDeclencheur, int? NombrePassages,
    TypeCadeau? Cadeau, TypePoste? PosteCadeau, int? Quantite, decimal? Pourcentage, int? MaxClients, int? ValiditeJours,
    DateTimeOffset? DebutLe, DateTimeOffset? FinLe);

public sealed record ChangementEtatOffre(EtatOffre Etat);
public sealed record DateNaissanceClient(DateOnly? DateNaissance);

/// <param name="Utilisee">Au moins un client y est entré ou un bon existe : le type et le cadeau ne changent plus.</param>
public sealed record OffreGerantDto(int Id, string Nom, string? Description, EtatOffre Etat, DateTimeOffset? DebutLe, DateTimeOffset? FinLe,
    TypeDeclencheur Declencheur, TypePoste? PosteDeclencheur, int? NombrePassages, TypeCadeau Cadeau, TypePoste? PosteCadeau, int Quantite,
    decimal? Pourcentage, int? MaxClients, int? ValiditeJours, int Participants, int BonsUtilises, bool Utilisee);

/// <summary>Page Offres de l'admin : créer, modifier, activer, envoyer une promo sur WhatsApp.</summary>
public static class OffresEndpoints
{
    public static IEndpointRouteBuilder MapOffres(this IEndpointRouteBuilder app)
    {
        var groupe = app.MapGroup("/api/gerant/offres").RequireAuthorization("Admin").AvecModule(ModulesGarage.Offres).WithTags("Offres");

        groupe.MapGet("", async (AounAutoDbContext db, CancellationToken ct) =>
        {
            var offres = await db.Offres.AsNoTracking().OrderBy(o => o.Id).ToListAsync(ct);
            var participants = await db.Participations.GroupBy(p => p.OffreId).Select(g => new { g.Key, N = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.N, ct);
            var bons = await db.Bons.GroupBy(b => b.OffreId)
                .Select(g => new { g.Key, Total = g.Count(), Utilises = g.Count(b => b.UtiliseLe != null) })
                .ToDictionaryAsync(x => x.Key, ct);
            return offres.Select(o =>
            {
                var p = participants.GetValueOrDefault(o.Id);
                var b = bons.GetValueOrDefault(o.Id);
                return new OffreGerantDto(o.Id, o.Nom, o.Description, o.Etat, o.DebutLe, o.FinLe, o.Declencheur, o.PosteDeclencheur,
                    o.NombrePassages, o.Cadeau, o.PosteCadeau, o.Quantite, o.Pourcentage, o.MaxClients, o.ValiditeJours, p, b?.Utilises ?? 0,
                    p > 0 || (b?.Total ?? 0) > 0);
            }).ToList();
        });

        groupe.MapPost("", async (SaisieOffre s, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            if (Erreur(s) is { } erreur)
                return Results.BadRequest(new { erreur });
            var offre = new Offre { Etat = EtatOffre.Brouillon, CreeLe = horloge.GetUtcNow() };
            Appliquer(offre, s);
            db.Offres.Add(offre);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/gerant/offres/{offre.Id}", new { offre.Id });
        });

        groupe.MapPut("/{id:int}", async (int id, SaisieOffre s, AounAutoDbContext db, CancellationToken ct) =>
        {
            if (Erreur(s) is { } erreur)
                return Results.BadRequest(new { erreur });
            var offre = await db.Offres.SingleOrDefaultAsync(o => o.Id == id, ct);
            if (offre is null)
                return Results.NotFound();
            var regleChangee = offre.Declencheur != s.Declencheur || offre.Cadeau != s.Cadeau || offre.PosteDeclencheur != s.PosteDeclencheur
                || offre.PosteCadeau != s.PosteCadeau || offre.NombrePassages != s.NombrePassages || offre.Pourcentage != s.Pourcentage
                || offre.Quantite != (s.Quantite ?? 1);
            if (regleChangee && await UtiliseeAsync(db, id, ct))
                return Results.Conflict(new { erreur = "Cette offre a déjà servi : terminez-la et créez-en une nouvelle pour changer sa règle." });
            Appliquer(offre, s);
            if (offre.Etat == EtatOffre.Active && ErreurActivation(offre) is { } invalide)
                return Results.BadRequest(new { erreur = invalide });
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        groupe.MapPut("/{id:int}/etat", async (int id, ChangementEtatOffre c, AounAutoDbContext db, CancellationToken ct) =>
        {
            if (!Enum.IsDefined(c.Etat))
                return Results.BadRequest(new { erreur = "État inconnu." });
            var offre = await db.Offres.SingleOrDefaultAsync(o => o.Id == id, ct);
            if (offre is null)
                return Results.NotFound();
            if (c.Etat == EtatOffre.Active && ErreurActivation(offre) is { } erreur)
                return Results.BadRequest(new { erreur });
            offre.Etat = c.Etat;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        groupe.MapGet("/{id:int}/envoi", async (int id, AounAutoDbContext db, ServicePromos promos, CancellationToken ct) =>
            await db.Offres.AnyAsync(o => o.Id == id, ct) ? Results.Ok(await promos.ApercuAsync(id, ct)) : Results.NotFound());

        groupe.MapPost("/{id:int}/envoi", async (int id, AounAutoDbContext db, TimeProvider horloge, IServiceProvider services,
            CancellationToken ct) =>
        {
            var offre = await db.Offres.AsNoTracking().SingleOrDefaultAsync(o => o.Id == id, ct);
            if (offre is null)
                return Results.NotFound();
            if (offre.Declencheur != TypeDeclencheur.Campagne || !offre.EstEnCours(horloge.GetUtcNow()))
                return Results.BadRequest(new { erreur = "Seule une promo (campagne) active et en cours s'envoie sur WhatsApp." });
            // En production, Hangfire envoie en arrière-plan ; sans Hangfire (développement), l'envoi se fait tout de suite.
            if (services.GetService<IBackgroundJobClient>() is { } jobs)
                jobs.Enqueue<EnvoiPromo>(e => e.ExecuterAsync(id, CancellationToken.None));
            else
                await services.GetRequiredService<EnvoiPromo>().ExecuterAsync(id, ct);
            return Results.Accepted();
        });

        app.MapPut("/api/gerant/clients/{telephone}/date-naissance", async (string telephone, DateNaissanceClient d, AounAutoDbContext db,
            CancellationToken ct) =>
        {
            if (!NumeroTelephone.TryNormaliser(telephone, out var numero))
                return Results.BadRequest(new { erreur = "Numéro de téléphone tunisien invalide." });
            var modifies = await db.Clients.Where(c => c.Telephone == numero)
                .ExecuteUpdateAsync(c => c.SetProperty(x => x.DateNaissance, d.DateNaissance), ct);
            return modifies == 1 ? Results.NoContent() : Results.NotFound();
        }).RequireAuthorization(AounAuto.Api.Comptes.AccesModuleHandler.Politique(AounAuto.Domain.Comptes.Modules.Messages)).WithTags("Offres");

        return app;
    }

    private static async Task<bool> UtiliseeAsync(AounAutoDbContext db, int id, CancellationToken ct) =>
        await db.Participations.AnyAsync(p => p.OffreId == id, ct) || await db.Bons.AnyAsync(b => b.OffreId == id, ct);

    private static void Appliquer(Offre o, SaisieOffre s)
    {
        o.Nom = s.Nom!.Trim();
        o.Description = string.IsNullOrWhiteSpace(s.Description) ? null : s.Description.Trim();
        o.Declencheur = s.Declencheur!.Value;
        o.PosteDeclencheur = s.PosteDeclencheur;
        o.NombrePassages = s.NombrePassages;
        o.Cadeau = s.Cadeau!.Value;
        o.PosteCadeau = s.PosteCadeau;
        o.Quantite = s.Quantite ?? 1;
        o.Pourcentage = s.Pourcentage;
        o.MaxClients = s.MaxClients;
        o.ValiditeJours = s.ValiditeJours;
        // PostgreSQL n'accepte que l'UTC.
        o.DebutLe = s.DebutLe?.ToUniversalTime();
        o.FinLe = s.FinLe?.ToUniversalTime();
    }

    private static string? Erreur(SaisieOffre s)
    {
        if (string.IsNullOrWhiteSpace(s.Nom) || s.Nom.Trim().Length > Offre.NomMaximum)
            return $"Indiquez un nom ({Offre.NomMaximum} caractères au maximum).";
        if (s.Description?.Length > Offre.DescriptionMaximum)
            return $"Description trop longue ({Offre.DescriptionMaximum} caractères au maximum).";
        if (s.Declencheur is not { } declencheur || !Enum.IsDefined(declencheur) || s.Cadeau is not { } cadeau || !Enum.IsDefined(cadeau))
            return "Choisissez le déclencheur et le cadeau.";
        if (declencheur is TypeDeclencheur.CumulPassages or TypeDeclencheur.PremierPassage or TypeDeclencheur.ApresPassage
            && (s.PosteDeclencheur is not { } p || !Enum.IsDefined(p)))
            return "Choisissez le poste qui déclenche l'offre.";
        if (declencheur == TypeDeclencheur.CumulPassages && s.NombrePassages is not (>= 2 and <= 50))
            return "Le nombre de passages doit être entre 2 et 50.";
        if (cadeau == TypeCadeau.Remise && s.Pourcentage is not (>= 1 and <= 100))
            return "La remise doit être entre 1 et 100 %.";
        if (cadeau == TypeCadeau.PassageOffert && (s.PosteCadeau is not { } pc || !Enum.IsDefined(pc) || s.Quantite is not (>= 1 and <= 10)))
            return "Choisissez le poste offert et une quantité entre 1 et 10.";
        if (s.MaxClients is < 1 || s.ValiditeJours is (< 1 or > 365))
            return "La limite de clients et la validité (1 à 365 jours) doivent être positives.";
        if (s.DebutLe is { } debut && s.FinLe is { } fin && debut >= fin)
            return "La date de fin doit suivre la date de début.";
        return null;
    }

    private static string? ErreurActivation(Offre o) =>
        o.Declencheur == TypeDeclencheur.Campagne && (o.DebutLe is null || o.FinLe is null || o.DebutLe >= o.FinLe)
            ? "Une promo a besoin d'une date de début et d'une date de fin avant d'être activée."
            : null;
}
