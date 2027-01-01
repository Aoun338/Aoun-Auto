using System.Security.Claims;
using AounAuto.Api.Comptes;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Comptes;
using AounAuto.Infrastructure.Comptes;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Qualite;
using AounAuto.Api.Travail;
using AounAuto.Domain.Travail;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Equipe;

public sealed record VoitureQualiteDto(Guid PassageId, string Immatriculation, string? Modele, string? Couleur, TypePoste Poste, string Travaux,
    EtapePassage Etape, StatutControle? Statut, int Tour, DateTimeOffset? DemandeLe, string? DemandePar, string? ControlePar, DateTimeOffset? ControleLe);

public sealed record PointFicheDto(int Id, string Section, string Libelle, ResultatPoint? Resultat, string? Note, bool Vital = false);

/// <summary>Ce que l'état des lieux de la réception a noté : le contrôleur compare avant la remise.</summary>
public sealed record RappelReceptionDto(int? Kilometrage, NiveauCarburant? Carburant, string? ObjetsLaisses, int Degats, int Photos);

public sealed record FicheControleDto(VoitureQualiteDto Voiture, string? Remarque, bool Modifiable, List<PointFicheDto> Points,
    RappelReceptionDto? Reception, List<LigneTravailDto> Etapes, bool CocheesTropVite, CompteRenduDto? CompteRendu,
    VidangeDto? Vidange = null, string? Refus = null);

public sealed record SaisieReponses(List<SaisiePoint>? Reponses);

public sealed record DecisionControle(string? Remarque);

public sealed record ReglageQualiteDto(bool Obligatoire);

public sealed record PointControleDto(int Id, string Section, string Libelle, TypePoste[] Postes, int Ordre, bool Actif, int[] SaufServices,
    bool VidangeSeulement = false, bool Vital = false);

public sealed record SaisiePointControle(string? Section, string? Libelle, TypePoste[]? Postes, int? Ordre, bool? Actif, int[]? SaufServices = null);

/// <summary>
/// Contrôle qualité avant la remise : le contrôleur suit la liste de contrôle sur tablette ou téléphone,
/// valide la voiture ou la renvoie au poste avec ce qui est à reprendre.
/// </summary>
public static class QualiteEndpoints
{
    public static IEndpointRouteBuilder MapQualite(this IEndpointRouteBuilder app)
    {
        var qualite = app.MapGroup("/api/qualite").RequireAuthorization(AccesModuleHandler.Politique(Modules.Qualite)).WithTags("Qualité");

        // Une seule voiture : aussi ouvert au technicien qui contrôle la vidange d'un collègue.
        var voiture = app.MapGroup("/api/qualite").RequireAuthorization(AccesModuleHandler.QualiteOuPostes).WithTags("Qualité")
            .AddEndpointFilter(async (contexte, suite) =>
            {
                var http = contexte.HttpContext;
                var db = http.RequestServices.GetRequiredService<AounAutoDbContext>();
                var id = Guid.Parse((string)http.Request.RouteValues["id"]!);
                if (!(await http.RequestServices.GetRequiredService<ServiceDroits>().ModulesAsync(http.User, http.RequestAborted)).Contains(Modules.Qualite))
                {
                    var droits = await PostesAutorises.LireAsync(http.User, db, http.RequestServices.GetRequiredService<TimeProvider>(), http.RequestAborted);
                    var passage = await db.Passages.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, http.RequestAborted);
                    if (passage is null || !droits.PeutAgir || !droits.Postes.Contains(passage.Poste) || !await FichesTravail.EstVidangeAsync(db, passage, http.RequestAborted))
                        return Results.Forbid();
                }
                return await suite(contexte);
            });

        qualite.MapGet("/voitures", async (AounAutoDbContext db, CancellationToken ct) =>
        {
            var passages = await db.Passages.AsNoTracking().Include(p => p.Vehicule)
                .Where(p => p.Etape == EtapePassage.Recue || p.Etape == EtapePassage.EnCours).ToListAsync(ct);
            var ids = passages.Select(p => p.Id).ToList();
            var controles = await db.ControlesQualite.AsNoTracking().Where(c => ids.Contains(c.PassageId)).ToDictionaryAsync(c => c.PassageId, ct);
            // À contrôler d'abord (les plus anciennes en tête), puis en retouche, puis validées, puis le reste de l'atelier.
            return passages.Select(p => Voiture(p, controles.GetValueOrDefault(p.Id)))
                .OrderBy(v => v.Statut switch { StatutControle.AControler => 0, StatutControle.ARetoucher => 1, StatutControle.Valide => 2, _ => 3 })
                .ThenBy(v => v.DemandeLe).ToList();
        });

        voiture.MapGet("/passages/{id:guid}", async (Guid id, ClaimsPrincipal moi, AounAutoDbContext db, CancellationToken ct) =>
            await FicheAsync(id, moi, db, ct) is { } fiche ? Results.Ok(fiche) : Results.NotFound());

        voiture.MapPut("/passages/{id:guid}/reponses", async (Guid id, SaisieReponses s, ClaimsPrincipal moi, AounAutoDbContext db,
            TimeProvider horloge, CancellationToken ct) =>
        {
            var (passage, controle, erreur) = await OuvrirAsync(id, moi, db, horloge, ct);
            if (erreur is not null)
                return erreur;
            var applicables = await ApplicablesAsync(db, passage!, ct);
            try
            {
                controle!.Enregistrer(applicables, s.Reponses);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                return Results.BadRequest(new { erreur = e.Message });
            }
            await db.SaveChangesAsync(ct);
            return Results.Ok(await FicheAsync(id, moi, db, ct));
        });

        voiture.MapPost("/passages/{id:guid}/valider", async (Guid id, DecisionControle d, ClaimsPrincipal moi, AounAutoDbContext db,
            TimeProvider horloge, CancellationToken ct) =>
        {
            var (passage, controle, erreur) = await OuvrirAsync(id, moi, db, horloge, ct);
            if (erreur is not null)
                return erreur;
            if (await FichesTravail.ManqueAsync(db, passage!, ct) is { } manque)
                return Results.BadRequest(new { erreur = "Le travail n'est pas fini. " + manque });
            var parId = TravailEndpoints.IdDe(moi);
            var autoControle = await db.LignesTravail.AnyAsync(l => l.PassageId == id && l.ParId == parId, ct);
            try
            {
                controle!.Valider(await ApplicablesAsync(db, passage!, ct), moi.FindFirstValue("name"), d.Remarque, horloge.GetUtcNow(), autoControle);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                return Results.BadRequest(new { erreur = e.Message });
            }
            await db.SaveChangesAsync(ct);
            return Results.Ok(await FicheAsync(id, moi, db, ct));
        });

        voiture.MapPost("/passages/{id:guid}/retouche", async (Guid id, DecisionControle d, ClaimsPrincipal moi, AounAutoDbContext db,
            TimeProvider horloge, CancellationToken ct) =>
        {
            var (passage, controle, erreur) = await OuvrirAsync(id, moi, db, horloge, ct);
            if (erreur is not null)
                return erreur;
            try
            {
                controle!.DemanderRetouche(moi.FindFirstValue("name"), d.Remarque, horloge.GetUtcNow());
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                return Results.BadRequest(new { erreur = e.Message });
            }
            db.DefautsReleves.AddRange(controle.Defauts.Select(x => new DefautReleve { PassageId = id, Poste = passage!.Poste, Libelle = x.Libelle, Le = horloge.GetUtcNow() }));
            await db.SaveChangesAsync(ct);
            return Results.Ok(await FicheAsync(id, moi, db, ct));
        });

        qualite.MapGet("/reglage", async (AounAutoDbContext db, CancellationToken ct) =>
            new ReglageQualiteDto(await db.Reglages.AsNoTracking().Select(r => r.ControleQualiteObligatoire).SingleAsync(ct)));

        // La liste de contrôle et la règle « contrôle obligatoire » : l'admin seulement.
        var admin = app.MapGroup("/api/qualite").RequireAuthorization("Admin").WithTags("Qualité");

        admin.MapPut("/reglage", async (ReglageQualiteDto r, AounAutoDbContext db, CancellationToken ct) =>
        {
            await db.Reglages.ExecuteUpdateAsync(x => x.SetProperty(g => g.ControleQualiteObligatoire, r.Obligatoire), ct);
            return Results.NoContent();
        });

        admin.MapGet("/points", async (AounAutoDbContext db, CancellationToken ct) =>
            (await db.PointsControle.AsNoTracking().ToListAsync(ct)).OrderBy(p => p.Ordre).ThenBy(p => p.Id)
                .Select(p => new PointControleDto(p.Id, p.Section, p.Libelle, p.Postes, p.Ordre, p.Actif, p.SaufServices, p.VidangeSeulement, p.Vital)).ToList());

        admin.MapPost("/points", async (SaisiePointControle s, AounAutoDbContext db, CancellationToken ct) =>
        {
            var ordre = s.Ordre ?? ((await db.PointsControle.MaxAsync(p => (int?)p.Ordre, ct) ?? 0) + 10);
            PointControle point;
            try
            {
                point = PointControle.Creer(s.Section, s.Libelle, s.Postes, ordre, s.SaufServices);
            }
            catch (ArgumentException e)
            {
                return Results.BadRequest(new { erreur = e.Message });
            }
            db.PointsControle.Add(point);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/qualite/points/{point.Id}", new PointControleDto(point.Id, point.Section, point.Libelle, point.Postes, point.Ordre, point.Actif, point.SaufServices));
        });

        admin.MapPut("/points/{id:int}", async (int id, SaisiePointControle s, AounAutoDbContext db, CancellationToken ct) =>
        {
            var point = await db.PointsControle.SingleOrDefaultAsync(p => p.Id == id, ct);
            if (point is null)
                return Results.NotFound();
            try
            {
                point.Modifier(s.Section ?? point.Section, s.Libelle ?? point.Libelle, s.Postes ?? point.Postes, s.Ordre ?? point.Ordre, s.Actif ?? point.Actif,
                    s.SaufServices ?? point.SaufServices, point.VidangeSeulement, point.Vital);
            }
            catch (ArgumentException e)
            {
                return Results.BadRequest(new { erreur = e.Message });
            }
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        return app;
    }

    private static async Task<List<PointControle>> ApplicablesAsync(AounAutoDbContext db, Passage passage, CancellationToken ct) =>
        PointControle.Applicables(await db.PointsControle.AsNoTracking().Where(p => p.Actif).ToListAsync(ct), passage.Poste, passage.ServiceId,
            await FichesTravail.EstVidangeAsync(db, passage, ct));

    /// <summary>Passage encore à l'atelier et son contrôle (créé s'il n'existe pas : le gérant peut contrôler sans demande du poste).</summary>
    private static async Task<(Passage?, ControleQualite?, IResult?)> OuvrirAsync(Guid id, ClaimsPrincipal moi, AounAutoDbContext db,
        TimeProvider horloge, CancellationToken ct)
    {
        var passage = await db.Passages.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, ct);
        if (passage is null)
            return (null, null, Results.NotFound());
        if (passage.Etape is not (EtapePassage.Recue or EtapePassage.EnCours))
            return (null, null, Results.BadRequest(new { erreur = "Cette voiture est déjà annoncée prête : le contrôle est figé." }));
        if (await RefusAsync(passage, moi, db, ct) is { } refus)
            return (null, null, Results.Conflict(new { erreur = refus }));
        var controle = await db.ControlesQualite.SingleOrDefaultAsync(c => c.PassageId == id, ct);
        if (controle is null)
        {
            controle = ControleQualite.Demander(id, moi.FindFirstValue("name"), horloge.GetUtcNow());
            db.ControlesQualite.Add(controle);
        }
        return (passage, controle, null);
    }

    /// <summary>Si le réglage est actif, une vidange se contrôle à quatre yeux : bouchon, joint et huile ne sont pas vérifiés par celui qui les a posés.</summary>
    private static async Task<string?> RefusAsync(Passage passage, ClaimsPrincipal moi, AounAutoDbContext db, CancellationToken ct) =>
        await FichesTravail.EstVidangeAsync(db, passage, ct) && await FichesTravail.AutreControleurAsync(db, passage.Id, TravailEndpoints.IdDe(moi), ct)
            ? "Vous avez travaillé sur cette vidange : un autre technicien doit la contrôler."
            : null;

    private static VoitureQualiteDto Voiture(Passage p, ControleQualite? c) => new(p.Id, p.Vehicule.Immatriculation, p.Vehicule.Modele,
        p.Vehicule.Couleur, p.Poste, p.Travaux, p.Etape, c?.Statut, c?.Tour ?? 0, c?.DemandeLe, c?.DemandePar, c?.ControlePar, c?.ControleLe);

    private static async Task<FicheControleDto?> FicheAsync(Guid id, ClaimsPrincipal moi, AounAutoDbContext db, CancellationToken ct)
    {
        var passage = await db.Passages.AsNoTracking().Include(p => p.Vehicule).SingleOrDefaultAsync(p => p.Id == id, ct);
        if (passage is null)
            return null;
        var controle = await db.ControlesQualite.AsNoTracking().SingleOrDefaultAsync(c => c.PassageId == id, ct);
        var modifiable = passage.Etape is EtapePassage.Recue or EtapePassage.EnCours && controle?.Statut != StatutControle.Valide;

        List<PointFicheDto> points;
        if (!modifiable && controle is not null)
        {
            // Contrôle terminé : on montre ce qui a été vérifié, même si la liste a changé depuis.
            points = controle.Reponses.Select(r => new PointFicheDto(r.PointId, r.Section, r.Libelle, r.Resultat, r.Note)).ToList();
        }
        else
        {
            var reponses = controle?.Reponses.ToDictionary(r => r.PointId) ?? [];
            points = (await ApplicablesAsync(db, passage, ct))
                .Select(p => new PointFicheDto(p.Id, p.Section, p.Libelle, reponses.GetValueOrDefault(p.Id)?.Resultat, reponses.GetValueOrDefault(p.Id)?.Note, p.Vital))
                .ToList();
        }

        var reception = await db.Inspections.AsNoTracking().Where(i => i.PassageId == id)
            .Select(i => new RappelReceptionDto(i.Kilometrage, i.Carburant, i.ObjetsLaisses, i.Degats.Count, i.Photos.Count))
            .SingleOrDefaultAsync(ct);
        var lignes = await db.LignesTravail.AsNoTracking().Where(l => l.PassageId == id).OrderBy(l => l.Ordre).ToListAsync(ct);
        var compteRendu = await db.ComptesRendusMecanique.AsNoTracking().SingleOrDefaultAsync(c => c.PassageId == id, ct);
        return new FicheControleDto(Voiture(passage, controle), controle?.Remarque, modifiable, points, reception,
            lignes.Select(FichesTravail.Dto).ToList(), LigneTravail.CocheesTropVite(lignes), compteRendu is null ? null : FichesTravail.Dto(compteRendu),
            await VidangeEndpoints.LireAsync(db, id, ct), modifiable ? await RefusAsync(passage, moi, db, ct) : null);
    }
}
