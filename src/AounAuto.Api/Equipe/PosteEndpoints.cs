using System.Security.Claims;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Qualite;
using AounAuto.Domain.RendezVous;
using AounAuto.Domain.Reparations;
using AounAuto.Infrastructure.Comptes;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.RendezVous;
using AounAuto.Infrastructure.WhatsApp;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Equipe;

public sealed record DefautDto(string Section, string Libelle, string? Note);

/// <summary>Une voiture vue depuis un poste : ni nom, ni téléphone, ni montant du client.</summary>
public sealed record VoiturePosteDto(
    Guid Id, string Immatriculation, string? Modele, string? Couleur, string Travaux, TypePoste Poste, EtapePassage Etape,
    string FinPrevue, bool EnRetard, StatutControle? Controle, int Tour, string? RemarqueControle, List<DefautDto> Defauts,
    string? ObjetsLaisses, int Degats, StatutDevis? Devis = null);

public sealed record AccesMecaniqueDto(Guid Id, string Nom, string? Motif, DateOnly Jour, StatutAcces Statut, DateTimeOffset DemandeeLe,
    string? DecideePar, DateTimeOffset? DecideeLe);

public sealed record MonPosteDto(TypePoste[] Postes, bool PeutAgir, bool PeutDemanderMecanique, AccesMecaniqueDto? AccesMecanique,
    List<VoiturePosteDto> Voitures);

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

            // Le mécanicien sait s'il peut commencer la réparation : accord du client ou devis encore en route (jamais le montant).
            var devis = (await db.Devis.AsNoTracking().Where(d => ids.Contains(d.PassageId) && d.Statut != StatutDevis.Annule)
                .Select(d => new { d.PassageId, d.Numero, d.Statut }).ToListAsync(ct)).ToLookup(d => d.PassageId);

            var voitures = passages.Select(p =>
            {
                var c = controles.GetValueOrDefault(p.Id);
                var i = inspections.GetValueOrDefault(p.Id);
                return new VoiturePosteDto(p.Id, p.Vehicule.Immatriculation, p.Vehicule.Modele, p.Vehicule.Couleur, p.Travaux, p.Poste, p.Etape,
                    ServiceRendezVous.Format(p.FinPrevueLe), p.FinPrevueLe <= maintenant, c?.Statut, c?.Tour ?? 0,
                    c?.Statut == StatutControle.ARetoucher ? c.Remarque : null,
                    c?.Statut == StatutControle.ARetoucher ? c.Defauts.Select(d => new DefautDto(d.Section, d.Libelle, d.Note)).ToList() : [],
                    i?.ObjetsLaisses, i?.Degats ?? 0, devis[p.Id].MaxBy(d => d.Numero)?.Statut);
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
            return new MonPosteDto(droits.Postes, droits.PeutAgir, lavagiste, acces, voitures);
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
            if (passage.Etape == EtapePassage.Recue)
            {
                passage.Etape = EtapePassage.EnCours;
                await db.SaveChangesAsync(ct);
            }
            return passage.Etape == EtapePassage.EnCours
                ? Results.NoContent()
                : Results.BadRequest(new { erreur = "Cette voiture n'est plus à l'atelier." });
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
            IEnvoiWhatsApp envoi, UserManager<Utilisateur> utilisateurs, IConfiguration configuration, ILoggerFactory journaux,
            CancellationToken ct) =>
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
            await AlerterGerantsAsync(demande, db, envoi, utilisateurs, configuration, journaux.CreateLogger("AccesMecanique"), ct);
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

    /// <summary>Prévient les gérants actifs et l'admin sur WhatsApp ; la demande reste visible dans l'appli si l'envoi échoue.</summary>
    private static async Task AlerterGerantsAsync(DemandeAccesMecanique d, AounAutoDbContext db, IEnvoiWhatsApp envoi,
        UserManager<Utilisateur> utilisateurs, IConfiguration configuration, ILogger journal, CancellationToken ct)
    {
        var maintenant = DateTimeOffset.UtcNow;
        var numeros = (await utilisateurs.GetUsersInRoleAsync(Roles.Gerant))
            .Where(u => u.LockoutEnd is null || u.LockoutEnd <= maintenant).Select(u => u.UserName).OfType<string>().ToList();
        if (NumeroTelephone.TryNormaliser(configuration["Comptes:TelephoneGerant"], out var admin))
            numeros.Add(admin);
        foreach (var numero in numeros.Distinct())
        {
            try
            {
                await envoi.EnvoyerModeleAsync(numero, ModeleDemandeAcces, "fr", [d.NomCompte, d.Motif ?? "mécanicien absent"], ct);
            }
            catch (ErreurWhatsApp e)
            {
                journal.LogError(e, "Alerte d'accès mécanique {Id} non envoyée ; la demande reste visible dans l'appli", d.Id);
            }
        }
    }
}
