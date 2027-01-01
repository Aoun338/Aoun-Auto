using System.Security.Claims;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Qualite;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Comptes;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.RendezVous;
using AounAuto.Api.Travail;
using AounAuto.Domain.Travail;
using AounAuto.Infrastructure.Travail;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Equipe;

public sealed record DefautDto(string Section, string Libelle, string? Note);

/// <summary>Une voiture vue depuis un poste : ni nom, ni téléphone, ni montant du client.</summary>
public sealed record VoiturePosteDto(
    Guid Id, string Immatriculation, string? Modele, string? Couleur, string Travaux, TypePoste Poste, EtapePassage Etape,
    string FinPrevue, bool EnRetard, StatutControle? Controle, int Tour, string? RemarqueControle, List<DefautDto> Defauts,
    string? ObjetsLaisses, int Degats, int EtapesFaites, int EtapesTotal, int Blocages, string? Moteur = null, bool AControlerParMoi = false);

public sealed record AccesMecaniqueDto(Guid Id, string Nom, string? Motif, DateOnly Jour, StatutAcces Statut, DateTimeOffset DemandeeLe,
    string? DecideePar, DateTimeOffset? DecideeLe);

public sealed record MonPosteDto(TypePoste[] Postes, bool PeutAgir, bool PeutDemanderMecanique, AccesMecaniqueDto? AccesMecanique,
    List<VoiturePosteDto> Voitures, ReussitesDto Reussites);

/// <summary>Les voitures de la personne connectée contrôlées depuis 7 jours. Elle seule les voit : ni classement, ni chronomètre.</summary>
public sealed record ReussitesDto(int Controlees, int PremierCoup);

public sealed record DemandeAcces(string? Motif);

/// <summary>accepter, refuser ou retirer.</summary>
public sealed record DecisionAcces(string? Decision);

/// <summary>
/// Les postes de travail : chaque lavagiste, mécanicien ou apprenti voit les voitures de son poste, les commence,
/// les envoie au contrôle qualité et voit ce qui est à reprendre.
/// </summary>
public static class PosteEndpoints
{
    /// <summary>Modèle Meta à faire valider (Utilité) : « {{1}} demande l'accès à la mécanique aujourd'hui : {{2}}. Ouvrez l'appli pour répondre. »</summary>
    public const string ModeleDemandeAcces = "demande_acces_mecanique";

    public static IEndpointRouteBuilder MapPoste(this IEndpointRouteBuilder app)
    {
        var poste = app.MapGroup("/api/poste").RequireAuthorization(AounAuto.Api.Comptes.AccesModuleHandler.Politique(Modules.Postes)).WithTags("Postes");

        poste.MapGet("", async (ClaimsPrincipal moi, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            var droits = await PostesAutorises.LireAsync(moi, db, horloge, ct);
            var maintenant = horloge.GetUtcNow();
            var passages = await db.Passages.AsNoTracking().Include(p => p.Vehicule)
                .Where(p => (p.Etape == EtapePassage.Recue || p.Etape == EtapePassage.EnCours) && droits.Postes.Contains(p.Poste))
                .OrderBy(p => p.FinPrevueLe).ToListAsync(ct);
            var ids = passages.Select(p => p.Id).ToList();
            var controles = await db.ControlesQualite.AsNoTracking().Where(c => ids.Contains(c.PassageId)).ToDictionaryAsync(c => c.PassageId, ct);
            var inspections = await db.Inspections.AsNoTracking().Where(i => ids.Contains(i.PassageId))
                .Select(i => new { i.PassageId, i.ObjetsLaisses, Degats = i.Degats.Count }).ToDictionaryAsync(i => i.PassageId, ct);

            var etapes = await db.LignesTravail.AsNoTracking().Where(l => ids.Contains(l.PassageId)).GroupBy(l => l.PassageId)
                .Select(g => new { g.Key, Total = g.Count(), Faites = g.Count(l => l.Statut != StatutLigne.AFaire) }).ToDictionaryAsync(g => g.Key, ct);
            var blocages = (await db.Signalements.AsNoTracking().Where(s => ids.Contains(s.PassageId) && s.ReponduLe == null).Select(s => s.PassageId)
                .ToListAsync(ct)).ToLookup(x => x);

            // Vidange finie : à contrôler par un autre technicien si le garage le demande, sinon par le technicien lui-même.
            var autre = await db.Reglages.Select(r => r.VidangeControleeParUnAutre).SingleAsync(ct);
            var moteurs = await db.Vidanges.AsNoTracking().Where(v => ids.Contains(v.PassageId)).ToDictionaryAsync(v => v.PassageId, ct);
            var vidanges = (await db.Services.Where(s => s.Vidange).Select(s => (int?)s.Id).ToListAsync(ct)).ToHashSet();
            var moiId = CompteDe(moi);
            var touchees = (await db.LignesTravail.Where(l => ids.Contains(l.PassageId) && l.ParId == moiId).Select(l => l.PassageId).Distinct().ToListAsync(ct)).ToHashSet();

            var voitures = passages.Select(p =>
            {
                var c = controles.GetValueOrDefault(p.Id);
                var i = inspections.GetValueOrDefault(p.Id);
                return new VoiturePosteDto(p.Id, p.Vehicule.Immatriculation, p.Vehicule.Modele, p.Vehicule.Couleur, p.Travaux, p.Poste, p.Etape,
                    ServiceRendezVous.Format(p.FinPrevueLe), p.FinPrevueLe <= maintenant, c?.Statut, c?.Tour ?? 0,
                    c?.Statut == StatutControle.ARetoucher ? c.Remarque : null,
                    c?.Statut == StatutControle.ARetoucher ? c.Defauts.Select(d => new DefautDto(d.Section, d.Libelle, d.Note)).ToList() : [],
                    i?.ObjetsLaisses, i?.Degats ?? 0,
                    etapes.GetValueOrDefault(p.Id)?.Faites ?? 0, etapes.GetValueOrDefault(p.Id)?.Total ?? 0, blocages[p.Id].Count(),
                    moteurs.GetValueOrDefault(p.Id)?.Moteur, droits.PeutAgir && c?.Statut == StatutControle.AControler && vidanges.Contains(p.ServiceId)
                        && !(autre && (touchees.Contains(p.Id) || moteurs.GetValueOrDefault(p.Id)?.ParId == moiId)));
            }).ToList();

            var lavagiste = moi.IsInRole(Roles.Lavagiste);
            AccesMecaniqueDto? acces = null;
            if (lavagiste)
            {
                var id = CompteDe(moi);
                var jour = HeureTunisie.Jour(maintenant);
                acces = await db.DemandesAccesMecanique.AsNoTracking().Where(d => d.CompteId == id && d.Jour == jour)
                    .OrderByDescending(d => d.DemandeeLe).Select(d => Dto(d)).FirstOrDefaultAsync(ct);
            }
            var compte = CompteDe(moi);
            var semaine = maintenant.AddDays(-7);
            var tours = await db.ControlesQualite.AsNoTracking()
                .Where(c => c.Statut == StatutControle.Valide && c.ControleLe >= semaine && db.LignesTravail.Any(l => l.PassageId == c.PassageId && l.ParId == compte))
                .Select(c => c.Tour).ToListAsync(ct);
            return new MonPosteDto(droits.Postes, droits.PeutAgir, lavagiste, acces, voitures, new ReussitesDto(tours.Count, tours.Count(t => t == 1)));
        });

        poste.MapPost("/voitures/{id:guid}/commencer", async (Guid id, ClaimsPrincipal moi, AounAutoDbContext db, TimeProvider horloge,
            CancellationToken ct) =>
        {
            var droits = await PostesAutorises.LireAsync(moi, db, horloge, ct);
            if (!droits.PeutAgir)
                return Results.Forbid();
            var passage = await db.Passages.SingleOrDefaultAsync(p => p.Id == id, ct);
            if (passage is null || !droits.Postes.Contains(passage.Poste))
                return Results.NotFound();
            if (passage.Etape is not (EtapePassage.Recue or EtapePassage.EnCours))
                return Results.BadRequest(new { erreur = "Cette voiture n'est plus à l'atelier." });
            passage.Etape = EtapePassage.EnCours;
            await FichesTravail.AssurerAsync(db, passage, ct);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // double clic : l'autre requête vient de copier la méthode sur la voiture
            }
            return Results.NoContent();
        });

        poste.MapPost("/voitures/{id:guid}/terminer", async (Guid id, ClaimsPrincipal moi, AounAutoDbContext db, TimeProvider horloge,
            CancellationToken ct) =>
        {
            var droits = await PostesAutorises.LireAsync(moi, db, horloge, ct);
            if (!droits.PeutAgir)
                return Results.Forbid();
            var passage = await db.Passages.SingleOrDefaultAsync(p => p.Id == id, ct);
            if (passage is null || !droits.Postes.Contains(passage.Poste))
                return Results.NotFound();
            if (passage.Etape is not (EtapePassage.Recue or EtapePassage.EnCours))
                return Results.BadRequest(new { erreur = "Cette voiture n'est plus à l'atelier." });

            if (await FichesTravail.ManqueAsync(db, passage, ct) is { } manque)
                return Results.BadRequest(new { erreur = manque });

            var maintenant = horloge.GetUtcNow();
            var nom = moi.FindFirstValue("name");
            var controle = await db.ControlesQualite.SingleOrDefaultAsync(c => c.PassageId == id, ct);
            try
            {
                if (controle is null)
                    db.ControlesQualite.Add(ControleQualite.Demander(id, nom, maintenant));
                else
                    controle.Redemander(nom, maintenant);
            }
            catch (InvalidOperationException e)
            {
                return Results.BadRequest(new { erreur = e.Message });
            }
            passage.Etape = EtapePassage.EnCours;
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException) when (controle is null)
            {
                return Results.NoContent(); // double clic : le contrôle vient d'être demandé par l'autre requête
            }
            return Results.NoContent();
        });

        poste.MapPost("/acces-mecanique", async (DemandeAcces d, ClaimsPrincipal moi, AounAutoDbContext db, TimeProvider horloge,
            AlerteResponsables alerte, CancellationToken ct) =>
        {
            if (!moi.IsInRole(Roles.Lavagiste))
                return Results.Forbid();
            var id = CompteDe(moi);
            var maintenant = horloge.GetUtcNow();
            var jour = HeureTunisie.Jour(maintenant);
            if (await db.DemandesAccesMecanique.AnyAsync(x => x.CompteId == id && x.Jour == jour
                    && (x.Statut == StatutAcces.EnAttente || x.Statut == StatutAcces.Acceptee), ct))
                return Results.Conflict(new { erreur = "Vous avez déjà une demande ou un accès pour aujourd'hui." });
            DemandeAccesMecanique demande;
            try
            {
                demande = DemandeAccesMecanique.Creer(id, moi.FindFirstValue("name"), d.Motif, jour, maintenant);
            }
            catch (ArgumentException e)
            {
                return Results.BadRequest(new { erreur = e.Message });
            }
            db.DemandesAccesMecanique.Add(demande);
            await db.SaveChangesAsync(ct);
            await alerte.EnvoyerAsync(ModeleDemandeAcces, [demande.NomCompte, demande.Motif ?? "mécanicien absent"], ct);
            return Results.Created($"/api/poste/acces-mecanique/{demande.Id}", Dto(demande));
        });

        // Le gérant (ou l'admin) répond aux demandes d'accès à la mécanique.
        var gerant = app.MapGroup("/api/gerant/acces-mecanique").RequireAuthorization(AounAuto.Api.Comptes.AccesModuleHandler.Politique(Modules.AccesMecanique)).WithTags("Postes");

        gerant.MapGet("", async (AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            var jour = HeureTunisie.Jour(horloge.GetUtcNow());
            // Celles du jour, et les 7 jours d'avant pour garder une trace.
            return await db.DemandesAccesMecanique.AsNoTracking().Where(d => d.Jour >= jour.AddDays(-7))
                .OrderByDescending(d => d.Jour).ThenByDescending(d => d.DemandeeLe).Select(d => Dto(d)).ToListAsync(ct);
        });

        gerant.MapPut("/{id:guid}", async (Guid id, DecisionAcces d, ClaimsPrincipal moi, AounAutoDbContext db, TimeProvider horloge,
            CancellationToken ct) =>
        {
            var demande = await db.DemandesAccesMecanique.SingleOrDefaultAsync(x => x.Id == id, ct);
            if (demande is null)
                return Results.NotFound();
            var maintenant = horloge.GetUtcNow();
            var nom = moi.FindFirstValue("name");
            try
            {
                switch (d.Decision?.Trim().ToLowerInvariant())
                {
                    case "accepter":
                        demande.Decider(true, nom, HeureTunisie.Jour(maintenant), maintenant);
                        break;
                    case "refuser":
                        demande.Decider(false, nom, HeureTunisie.Jour(maintenant), maintenant);
                        break;
                    case "retirer":
                        demande.Retirer(nom, maintenant);
                        break;
                    default:
                        return Results.BadRequest(new { erreur = "Décision attendue : accepter, refuser ou retirer." });
                }
                await db.SaveChangesAsync(ct);
            }
            catch (InvalidOperationException e)
            {
                return Results.Conflict(new { erreur = e.Message });
            }
            return Results.Ok(Dto(demande));
        });

        return app;
    }

    private static Guid CompteDe(ClaimsPrincipal moi) => Guid.Parse(moi.FindFirstValue("sub")!);

    private static AccesMecaniqueDto Dto(DemandeAccesMecanique d) =>
        new(d.Id, d.NomCompte, d.Motif, d.Jour, d.Statut, d.DemandeeLe, d.DecideePar, d.DecideeLe);
}
