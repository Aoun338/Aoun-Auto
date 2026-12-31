using System.Security.Claims;
using AounAuto.Api.Comptes;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Qualite;
using AounAuto.Domain.Travail;
using AounAuto.Domain.Vidanges;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Travail;

public sealed record ValeursVidangeDto(string? Viscosite, string? Norme, decimal? Litres, string? NoteLitres, string? FiltreHuile, string? FiltreAir,
    string? FiltreHabitacle, string? FiltreCarburant, TypeFiltreHuile TypeFiltre, string? OutilFiltre, decimal? CoupleFiltre, string? OutilBouchon,
    decimal? CoupleBouchon, string? JointBouchon, string? AutresOutils, string? Attention);

public sealed record FicheMoteurDto(int Id, string Marque, string Modele, string Moteur, string? CodeMoteur, TypeCarburant Carburant, int? AnneeDebut,
    int? AnneeFin, ValeursVidangeDto Valeurs, bool Verifiee, string? VerifieePar = null, DateTimeOffset? VerifieeLe = null, string? Sources = null, bool Actif = true,
    List<decimal>? LitresVerses = null);

public sealed record VidangeDto(int? FicheId, string Moteur, TypeCarburant Carburant, bool FicheVerifiee, ValeursVidangeDto Valeurs, List<string> Outils,
    bool AvecFiltreAir, bool AvecFiltreHabitacle, bool AvecFiltreCarburant, decimal? LitresVerses, string? HuileUtilisee, string? FiltresPoses, string? Par,
    DateTimeOffset? Le);

public sealed record ChoixVidange(int? FicheId, string? MoteurLibre, TypeCarburant? Carburant, bool FiltreAir = false, bool FiltreHabitacle = false,
    bool FiltreCarburant = false);

public sealed record SaisieVidange(decimal? Litres, string? Huile, string? Filtres, int? Kilometrage, int? ProchainKilometrage, DateOnly? ProchaineDate,
    string? AFairePlusTard, bool ConfirmerLitres = false, bool ConfirmerKilometrage = false);

public sealed record SaisieFicheMoteur(string? Marque, string? Modele, string? Moteur, string? CodeMoteur, TypeCarburant Carburant, int? AnneeDebut, int? AnneeFin,
    ValeursVidangeDto? Valeurs, string? Sources, bool Actif = true);

/// <summary>Un moteur vidangé au garage qui n'a pas encore sa fiche.</summary>
public sealed record MoteurSansFicheDto(string Moteur, TypeCarburant Carburant, int Voitures, decimal? Litres, string? Huile, string? Filtres);

public sealed record FichesMoteurDto(List<FicheMoteurDto> Fiches, List<MoteurSansFicheDto> SansFiche);

public sealed record DerniereVidangeDto(int FicheId);

/// <summary>
/// Vidange guidée : fiches techniques des moteurs, choix du moteur à la réception, quantité versée notée par le technicien.
/// </summary>
public static class VidangeEndpoints
{
    public static IEndpointRouteBuilder MapVidanges(this IEndpointRouteBuilder app)
    {
        var lecture = app.MapGroup("/api/vidanges").RequireAuthorization(AccesModuleHandler.AtelierOuPostes).WithTags("Vidange");

        lecture.MapGet("/fiches", async (AounAutoDbContext db, CancellationToken ct) =>
            (await db.FichesMoteur.AsNoTracking().Where(f => f.Actif).OrderBy(f => f.Marque).ThenBy(f => f.Modele).ThenBy(f => f.AnneeDebut).ThenBy(f => f.Moteur)
                .ToListAsync(ct)).Select(f => Dto(f)).ToList());

        // Voiture déjà vidangée ici : son moteur est connu, la réception n'a plus rien à chercher.
        lecture.MapGet("/voiture", async (string? immatriculation, AounAutoDbContext db, CancellationToken ct) =>
        {
            var plaque = (immatriculation ?? "").Replace(" ", "").ToUpperInvariant();
            var fiche = plaque == "" ? null : await db.Vidanges.AsNoTracking()
                .Join(db.Passages, v => v.PassageId, p => p.Id, (v, p) => new { v.FicheMoteurId, p.RecueLe, p.Vehicule.Immatriculation })
                .Where(x => x.FicheMoteurId != null && x.Immatriculation.Replace(" ", "") == plaque && db.FichesMoteur.Any(f => f.Id == x.FicheMoteurId && f.Actif))
                .OrderByDescending(x => x.RecueLe).Select(x => x.FicheMoteurId).FirstOrDefaultAsync(ct);
            return fiche is { } id ? Results.Ok(new DerniereVidangeDto(id)) : Results.NoContent();
        });

        var poste = app.MapGroup("/api/poste/voitures/{id:guid}/vidange").RequireAuthorization(AccesModuleHandler.Politique(Modules.Postes)).WithTags("Vidange");

        poste.MapPut("", async (Guid id, ChoixVidange choix, ClaimsPrincipal moi, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            var (passage, erreur) = await OuvrirAsync(id, moi, db, horloge, ct);
            if (erreur is not null)
                return erreur;
            if (await ChoisirAsync(db, passage!, passage!.Vehicule, choix, ct) is { } refus)
                return TravailEndpoints.Erreur(refus);
            // Travail déjà commencé : ce qui est fait reste, les étapes à faire prennent les valeurs du bon moteur.
            var lignes = await db.LignesTravail.Where(l => l.PassageId == id).ToListAsync(ct);
            if (lignes.Count > 0)
            {
                var faites = lignes.Where(l => l.Statut != StatutLigne.AFaire).Select(l => l.EtapeId).ToHashSet();
                await using var transaction = await db.Database.BeginTransactionAsync(ct);
                db.LignesTravail.RemoveRange(lignes.Where(l => l.Statut == StatutLigne.AFaire));
                await db.SaveChangesAsync(ct);
                db.LignesTravail.AddRange((await FichesTravail.MethodeAsync(db, passage, ct)).Where(e => !faites.Contains(e.Id)).Select(e => LigneTravail.Copier(id, e)));
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
            }
            else
            {
                await db.SaveChangesAsync(ct);
            }
            return Results.Ok(await TravailEndpoints.FicheAsync(passage, true, db, horloge.GetUtcNow(), ct));
        });

        // Ce qui a été mis dans la voiture. Le compte rendu de l'historique est écrit avec.
        poste.MapPut("/pose", async (Guid id, SaisieVidange s, ClaimsPrincipal moi, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            var (passage, erreur) = await OuvrirAsync(id, moi, db, horloge, ct);
            if (erreur is not null)
                return erreur;
            var vidange = await db.Vidanges.SingleOrDefaultAsync(v => v.PassageId == id, ct);
            if (vidange is null)
                return TravailEndpoints.Erreur("Choisissez d'abord le moteur de la voiture.");
            var nom = moi.FindFirstValue("name");
            var maintenant = horloge.GetUtcNow();
            var compteRendu = await db.ComptesRendusMecanique.SingleOrDefaultAsync(c => c.PassageId == id, ct);
            if (compteRendu is null)
                db.ComptesRendusMecanique.Add(compteRendu = CompteRenduMecanique.Creer(id));
            try
            {
                if (vidange.Remplir(s.Litres, s.Huile, s.Filtres, s.ConfirmerLitres, TravailEndpoints.IdDe(moi), nom, maintenant) is { } question)
                    return Results.Conflict(new { erreur = question });
                compteRendu.Remplir(s.Kilometrage, compteRendu.Constat, vidange.ResumeTravaux(), vidange.ResumePieces(), s.AFairePlusTard, s.ProchainKilometrage,
                    s.ProchaineDate, nom, maintenant);
            }
            catch (ArgumentException e)
            {
                return TravailEndpoints.Erreur(e.Message);
            }
            var dernier = (await FichesTravail.HistoriqueAsync(db, passage!.Vehicule.Immatriculation, ct))
                .Where(p => p.PassageId != id && p.RecueLe < passage.RecueLe).Max(p => p.Kilometrage);
            if (!s.ConfirmerKilometrage && dernier > s.Kilometrage)
                return Results.Conflict(new { erreur = $"Le dernier passage était à {dernier} km. Vérifiez le compteur, puis cochez « Le kilométrage est juste »." });
            await db.SaveChangesAsync(ct);
            return Results.Ok(await TravailEndpoints.FicheAsync(passage, true, db, maintenant, ct));
        });

        var admin = app.MapGroup("/api/admin/fiches-moteur").RequireAuthorization("Admin").WithTags("Vidange");

        admin.MapGet("", async (AounAutoDbContext db, CancellationToken ct) =>
        {
            var fiches = await db.FichesMoteur.AsNoTracking().OrderBy(f => f.Marque).ThenBy(f => f.Modele).ThenBy(f => f.AnneeDebut).ThenBy(f => f.Moteur).ToListAsync(ct);
            var faites = await db.Vidanges.AsNoTracking().Where(v => v.LitresVerses != null).OrderByDescending(v => v.Le).ToListAsync(ct);
            var parFiche = faites.Where(v => v.FicheMoteurId != null).ToLookup(v => v.FicheMoteurId!.Value, v => v.LitresVerses!.Value);
            var sans = (await db.Vidanges.AsNoTracking().Where(v => v.FicheMoteurId == null).OrderByDescending(v => v.Le).ToListAsync(ct))
                .GroupBy(v => (Moteur: v.Moteur.ToLowerInvariant(), v.Carburant))
                .Select(g => new MoteurSansFicheDto(g.First().Moteur, g.Key.Carburant, g.Count(), g.First().LitresVerses, g.First().HuileUtilisee, g.First().FiltresPoses)).ToList();
            return new FichesMoteurDto(fiches.Select(f => Dto(f) with
            {
                VerifieePar = f.VerifieePar, VerifieeLe = f.VerifieeLe, Sources = f.Sources, Actif = f.Actif, LitresVerses = parFiche[f.Id].Take(5).ToList(),
            }).ToList(), sans);
        });

        admin.MapPost("", async (SaisieFicheMoteur s, AounAutoDbContext db, CancellationToken ct) =>
        {
            try
            {
                var fiche = FicheMoteur.Creer(s.Marque, s.Modele, s.Moteur, s.CodeMoteur, s.Carburant, s.AnneeDebut, s.AnneeFin, Valeurs(s.Valeurs), s.Sources);
                db.FichesMoteur.Add(fiche);
                await db.SaveChangesAsync(ct);
                return Results.Created($"/api/admin/fiches-moteur/{fiche.Id}", new { fiche.Id });
            }
            catch (ArgumentException e)
            {
                return TravailEndpoints.Erreur(e.Message);
            }
        });

        admin.MapPut("/{id:int}", async (int id, SaisieFicheMoteur s, AounAutoDbContext db, CancellationToken ct) =>
        {
            if (await db.FichesMoteur.SingleOrDefaultAsync(f => f.Id == id, ct) is not { } fiche)
                return Results.NotFound();
            try
            {
                fiche.Modifier(s.Marque, s.Modele, s.Moteur, s.CodeMoteur, s.Carburant, s.AnneeDebut, s.AnneeFin, Valeurs(s.Valeurs), s.Sources, s.Actif);
            }
            catch (ArgumentException e)
            {
                return TravailEndpoints.Erreur(e.Message);
            }
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        admin.MapPost("/{id:int}/verifier", async (int id, ClaimsPrincipal moi, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            if (await db.FichesMoteur.SingleOrDefaultAsync(f => f.Id == id, ct) is not { } fiche)
                return Results.NotFound();
            try
            {
                fiche.Verifier(moi.FindFirstValue("name"), horloge.GetUtcNow());
            }
            catch (ArgumentException e)
            {
                return TravailEndpoints.Erreur(e.Message);
            }
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        return app;
    }

    /// <summary>Note le moteur sur le passage et sur la voiture (sans enregistrer) ; renvoie ce qui ne va pas, ou null.</summary>
    public static async Task<string?> ChoisirAsync(AounAutoDbContext db, Passage passage, Vehicule vehicule, ChoixVidange choix, CancellationToken ct)
    {
        FicheMoteur? fiche = null;
        if (choix.FicheId is { } ficheId && (fiche = await db.FichesMoteur.SingleOrDefaultAsync(f => f.Id == ficheId && f.Actif, ct)) is null)
            return "Cette fiche moteur n'existe plus : choisissez-en une autre.";
        var vidange = await db.Vidanges.SingleOrDefaultAsync(v => v.PassageId == passage.Id, ct);
        var nouvelle = vidange is null;
        vidange ??= VidangePassage.Creer(passage.Id);
        try
        {
            vidange.Choisir(fiche, choix.MoteurLibre, choix.Carburant, choix.FiltreAir, choix.FiltreHabitacle, choix.FiltreCarburant);
        }
        catch (ArgumentException e)
        {
            return e.Message;
        }
        if (nouvelle)
            db.Vidanges.Add(vidange);
        vehicule.FicheMoteurId = fiche?.Id;
        if (fiche is not null)
            vehicule.Modele ??= $"{fiche.Marque} {fiche.Modele}";
        return null;
    }

    public static async Task<VidangeDto?> LireAsync(AounAutoDbContext db, Guid passageId, CancellationToken ct) =>
        await db.Vidanges.AsNoTracking().SingleOrDefaultAsync(v => v.PassageId == passageId, ct) is { } v
            ? new VidangeDto(v.FicheMoteurId, v.Moteur, v.Carburant, v.FicheVerifiee, Dto(v.Valeurs), EtapesVidange.Outils(v.Valeurs), v.AvecFiltreAir,
                v.AvecFiltreHabitacle, v.AvecFiltreCarburant, v.LitresVerses, v.HuileUtilisee, v.FiltresPoses, v.Par, v.Le)
            : null;

    private static async Task<(Passage?, IResult?)> OuvrirAsync(Guid id, ClaimsPrincipal moi, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct)
    {
        var (passage, erreur) = await TravailEndpoints.OuvrirAsync(id, moi, db, horloge, ct);
        if (erreur is not null)
            return (null, erreur);
        if (!await FichesTravail.EstVidangeAsync(db, passage!, ct))
            return (null, TravailEndpoints.Erreur("Cette voiture n'est pas là pour une vidange."));
        if (await db.ControlesQualite.AnyAsync(c => c.PassageId == id && (c.Statut == StatutControle.AControler || c.Statut == StatutControle.Valide), ct))
            return (null, TravailEndpoints.Erreur("La voiture est au contrôle : la vidange ne change plus."));
        return (passage, null);
    }

    private static ValeursVidange Valeurs(ValeursVidangeDto? v) => v is null ? ValeursVidange.Vide() : ValeursVidange.Creer(v.Viscosite, v.Norme, v.Litres, v.NoteLitres,
        v.FiltreHuile, v.FiltreAir, v.FiltreHabitacle, v.FiltreCarburant, v.TypeFiltre, v.OutilFiltre, v.CoupleFiltre, v.OutilBouchon, v.CoupleBouchon, v.JointBouchon,
        v.AutresOutils, v.Attention);

    private static ValeursVidangeDto Dto(ValeursVidange v) => new(v.Viscosite, v.Norme, v.Litres, v.NoteLitres, v.FiltreHuile, v.FiltreAir, v.FiltreHabitacle,
        v.FiltreCarburant, v.TypeFiltre, v.OutilFiltre, v.CoupleFiltre, v.OutilBouchon, v.CoupleBouchon, v.JointBouchon, v.AutresOutils, v.Attention);

    private static FicheMoteurDto Dto(FicheMoteur f) => new(f.Id, f.Marque, f.Modele, f.Moteur, f.CodeMoteur, f.Carburant, f.AnneeDebut, f.AnneeFin, Dto(f.Valeurs), f.Verifiee);
}
