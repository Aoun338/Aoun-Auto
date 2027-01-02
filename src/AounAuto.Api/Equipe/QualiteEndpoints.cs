using System.Security.Claims;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Qualite;
using AounAuto.Api.Travail;
using AounAuto.Domain.Travail;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Equipe;

public sealed record VoitureQualiteDto(Guid PassageId, string Immatriculation, string? Modele, string? Couleur, TypePoste Poste, string Travaux,
    EtapePassage Etape, StatutControle? Statut, int Tour, DateTimeOffset? DemandeLe, string? DemandePar, string? ControlePar, DateTimeOffset? ControleLe);

public sealed record PointFicheDto(int Id, string Section, string Libelle, ResultatPoint? Resultat, string? Note);

/// <summary>Ce que l'état des lieux de la réception a noté : le contrôleur compare avant la remise.</summary>
public sealed record RappelReceptionDto(int? Kilometrage, NiveauCarburant? Carburant, string? ObjetsLaisses, int Degats, int Photos, List<DefautDto> Defauts)
{
    public static async Task<RappelReceptionDto?> LireAsync(AounAutoDbContext db, Guid passageId, CancellationToken ct) =>
        await db.Inspections.AsNoTracking().Include(i => i.Photos).SingleOrDefaultAsync(i => i.PassageId == passageId, ct) is not { } i ? null
            : new(i.Kilometrage, i.Carburant, i.ObjetsLaisses, i.Degats.Count, i.Photos.Count,
                i.Points.Where(p => p.Resultat == ResultatPoint.NonConforme).Select(p => new DefautDto(p.Section, p.Libelle, p.Note)).ToList());
}

public sealed record FicheControleDto(VoitureQualiteDto Voiture, string? Remarque, bool Modifiable, List<PointFicheDto> Points,
    RappelReceptionDto? Reception, List<LigneTravailDto> Etapes, bool CocheesTropVite, CompteRenduDto? CompteRendu);

public sealed record SaisieReponses(List<SaisiePoint>? Reponses);

public sealed record DecisionControle(string? Remarque);

public sealed record ReglageQualiteDto(bool Obligatoire);

public sealed record PointControleDto(int Id, string Section, string Libelle, TypePoste[] Postes, int Ordre, bool Actif, int[] SaufServices, bool Reception);

public sealed record SaisiePointControle(string? Section, string? Libelle, TypePoste[]? Postes, int? Ordre, bool? Actif, int[]? SaufServices = null,
    bool Reception = false);

/// <summary>
/// Contrôle qualité avant la remise : le contrôleur suit la liste de contrôle sur tablette ou téléphone,
/// valide la voiture ou la renvoie au poste avec ce qui est à reprendre.
/// </summary>
public static class QualiteEndpoints
{
    public static IEndpointRouteBuilder MapQualite(this IEndpointRouteBuilder app)
    {
        var qualite = app.MapGroup("/api/qualite").RequireAuthorization(AounAuto.Api.Comptes.AccesModuleHandler.Politique(AounAuto.Domain.Comptes.Modules.Qualite)).WithTags("Qualité");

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

        qualite.MapGet("/passages/{id:guid}", async (Guid id, AounAutoDbContext db, CancellationToken ct) =>
            await FicheAsync(id, db, ct) is { } fiche ? Results.Ok(fiche) : Results.NotFound());

        qualite.MapPut("/passages/{id:guid}/reponses", async (Guid id, SaisieReponses s, ClaimsPrincipal moi, AounAutoDbContext db,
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
            return Results.Ok(await FicheAsync(id, db, ct));
        });

        qualite.MapPost("/passages/{id:guid}/valider", async (Guid id, DecisionControle d, ClaimsPrincipal moi, AounAutoDbContext db,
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
            return Results.Ok(await FicheAsync(id, db, ct));
        });

        qualite.MapPost("/passages/{id:guid}/retouche", async (Guid id, DecisionControle d, ClaimsPrincipal moi, AounAutoDbContext db,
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
            return Results.Ok(await FicheAsync(id, db, ct));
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
                .Select(p => new PointControleDto(p.Id, p.Section, p.Libelle, p.Postes, p.Ordre, p.Actif, p.SaufServices, p.Reception)).ToList());

        admin.MapPost("/points", async (SaisiePointControle s, AounAutoDbContext db, CancellationToken ct) =>
        {
            var ordre = s.Ordre ?? ((await db.PointsControle.Where(p => p.Reception == s.Reception).MaxAsync(p => (int?)p.Ordre, ct) ?? 0) + 10);
            PointControle point;
            try
            {
                point = PointControle.Creer(s.Section, s.Libelle, s.Postes, ordre, s.SaufServices, s.Reception);
            }
            catch (ArgumentException e)
            {
                return Results.BadRequest(new { erreur = e.Message });
            }
            db.PointsControle.Add(point);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/qualite/points/{point.Id}", new PointControleDto(point.Id, point.Section, point.Libelle, point.Postes, point.Ordre, point.Actif, point.SaufServices, point.Reception));
        });

        admin.MapPut("/points/{id:int}", async (int id, SaisiePointControle s, AounAutoDbContext db, CancellationToken ct) =>
        {
            var point = await db.PointsControle.SingleOrDefaultAsync(p => p.Id == id, ct);
            if (point is null)
                return Results.NotFound();
            try
            {
                point.Modifier(s.Section ?? point.Section, s.Libelle ?? point.Libelle, s.Postes ?? point.Postes, s.Ordre ?? point.Ordre, s.Actif ?? point.Actif,
                    s.SaufServices ?? point.SaufServices);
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
        PointControle.Applicables(await db.PointsControle.AsNoTracking().Where(p => p.Actif).ToListAsync(ct), passage.Poste, passage.ServiceId);

    /// <summary>Passage encore à l'atelier et son contrôle (créé s'il n'existe pas : le gérant peut contrôler sans demande du poste).</summary>
    private static async Task<(Passage?, ControleQualite?, IResult?)> OuvrirAsync(Guid id, ClaimsPrincipal moi, AounAutoDbContext db,
        TimeProvider horloge, CancellationToken ct)
    {
        var passage = await db.Passages.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, ct);
        if (passage is null)
            return (null, null, Results.NotFound());
        if (passage.Etape is not (EtapePassage.Recue or EtapePassage.EnCours))
            return (null, null, Results.BadRequest(new { erreur = "Cette voiture est déjà annoncée prête : le contrôle est figé." }));
        var controle = await db.ControlesQualite.SingleOrDefaultAsync(c => c.PassageId == id, ct);
        if (controle is null)
        {
            controle = ControleQualite.Demander(id, moi.FindFirstValue("name"), horloge.GetUtcNow());
            db.ControlesQualite.Add(controle);
        }
        return (passage, controle, null);
    }

    private static VoitureQualiteDto Voiture(Passage p, ControleQualite? c) => new(p.Id, p.Vehicule.Immatriculation, p.Vehicule.Modele,
        p.Vehicule.Couleur, p.Poste, p.Travaux, p.Etape, c?.Statut, c?.Tour ?? 0, c?.DemandeLe, c?.DemandePar, c?.ControlePar, c?.ControleLe);

    private static async Task<FicheControleDto?> FicheAsync(Guid id, AounAutoDbContext db, CancellationToken ct)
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
                .Select(p => new PointFicheDto(p.Id, p.Section, p.Libelle, reponses.GetValueOrDefault(p.Id)?.Resultat, reponses.GetValueOrDefault(p.Id)?.Note))
                .ToList();
        }

        var reception = await RappelReceptionDto.LireAsync(db, id, ct);
        var lignes = await db.LignesTravail.AsNoTracking().Where(l => l.PassageId == id).OrderBy(l => l.Ordre).ToListAsync(ct);
        var compteRendu = await db.ComptesRendusMecanique.AsNoTracking().SingleOrDefaultAsync(c => c.PassageId == id, ct);
        return new FicheControleDto(Voiture(passage, controle), controle?.Remarque, modifiable, points, reception,
            lignes.Select(FichesTravail.Dto).ToList(), LigneTravail.CocheesTropVite(lignes), compteRendu is null ? null : FichesTravail.Dto(compteRendu));
    }
}
