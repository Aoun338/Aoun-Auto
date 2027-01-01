using System.Security.Claims;
using AounAuto.Api.Comptes;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Qualite;
using AounAuto.Domain.RendezVous;
using AounAuto.Domain.Travail;
using AounAuto.Infrastructure.Comptes;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.RendezVous;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Travail;

public sealed record TacheDto(int Id, MomentRoutine Moment, string Libelle, int Ordre, bool Actif, string? Par, DateTimeOffset? Le);

public sealed record RoutinesDto(DateOnly Jour, bool Ferme, List<TacheDto> Taches);

public sealed record SaisieCoche(bool Faite);

public sealed record SaisieTache(MomentRoutine Moment, string? Libelle, int? Ordre, bool? Actif);

public sealed record AbsenceDto(Guid Id, DateOnly Du, DateOnly Au, string Remplacant, bool AccepterRendezVous, bool EnCours);

public sealed record SaisieAbsence(DateOnly Du, DateOnly Au, Guid RemplacantId, bool AccepterRendezVous);

public sealed record ReglesAutonomieDto(bool EtapesObligatoires, bool ControleObligatoire, bool ValiderParBloc = true, bool VidangeParUnAutre = false);

/// <summary>Un point à surveiller ; <paramref name="Urgent"/> = quelqu'un attend maintenant.</summary>
public sealed record PointSuiviDto(string Titre, string Texte, string Lien, bool Urgent);

public sealed record PreparationDto(bool Ok, string Titre, string Texte, string Lien);

public sealed record CompteRemplacantDto(Guid Id, string Nom, string Role);

public sealed record AutonomieDto(ReglesAutonomieDto Regles, AbsenceDto? Absence, List<CompteRemplacantDto> Comptes, List<PreparationDto> Preparation,
    List<PointSuiviDto> Maintenant, List<PointSuiviDto> SeptJours, int OuvertureFaites, int OuvertureTotal, int FermetureFaites, int FermetureTotal,
    int VoituresFinies);

/// <summary>Le garage sans l'admin : routines du jour, remplaçant, règles de l'atelier et suivi à distance.</summary>
public static class AutonomieEndpoints
{
    private static readonly TimeSpan AttenteNormale = TimeSpan.FromMinutes(30);

    public static IEndpointRouteBuilder MapAutonomie(this IEndpointRouteBuilder app)
    {
        var routines = app.MapGroup("/api/routines").RequireAuthorization(AccesModuleHandler.Politique(Modules.Routines)).WithTags("Routines");

        routines.MapGet("", async (AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            var jour = HeureTunisie.Jour(horloge.GetUtcNow());
            var faites = await db.RoutinesFaites.AsNoTracking().Where(r => r.Jour == jour).ToDictionaryAsync(r => r.TacheId, ct);
            var ferme = (await db.Reglages.AsNoTracking().SingleAsync(ct)).JoursFermeture.Contains(jour.DayOfWeek);
            return new RoutinesDto(jour, ferme, (await db.TachesRoutine.AsNoTracking().OrderBy(t => t.Ordre).ThenBy(t => t.Id).ToListAsync(ct))
                .Select(t => new TacheDto(t.Id, t.Moment, t.Libelle, t.Ordre, t.Actif, faites.GetValueOrDefault(t.Id)?.Par, faites.GetValueOrDefault(t.Id)?.Le)).ToList());
        });

        routines.MapPut("/{id:int}", async (int id, SaisieCoche s, ClaimsPrincipal moi, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            var maintenant = horloge.GetUtcNow();
            var jour = HeureTunisie.Jour(maintenant);
            if (!s.Faite)
            {
                await db.RoutinesFaites.Where(r => r.TacheId == id && r.Jour == jour).ExecuteDeleteAsync(ct);
                return Results.NoContent();
            }
            if (!await db.TachesRoutine.AnyAsync(t => t.Id == id && t.Actif, ct))
                return Results.NotFound();
            if (await db.RoutinesFaites.AnyAsync(r => r.TacheId == id && r.Jour == jour, ct))
                return Results.NoContent();
            db.RoutinesFaites.Add(new RoutineFaite { TacheId = id, Jour = jour, Par = moi.FindFirstValue("name"), Le = maintenant });
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // cochée au même moment par quelqu'un d'autre : la première personne reste
            }
            return Results.NoContent();
        });

        var admin = app.MapGroup("/api/admin").RequireAuthorization("Admin").WithTags("Autonomie");

        admin.MapPost("/routines", async (SaisieTache s, AounAutoDbContext db, CancellationToken ct) =>
        {
            try
            {
                var tache = TacheRoutine.Creer(s.Moment, s.Libelle, s.Ordre ?? (await db.TachesRoutine.MaxAsync(t => (int?)t.Ordre, ct) ?? 0) + 10);
                db.TachesRoutine.Add(tache);
                await db.SaveChangesAsync(ct);
                return Results.Created($"/api/admin/routines/{tache.Id}", new { tache.Id });
            }
            catch (ArgumentException e)
            {
                return TravailEndpoints.Erreur(e.Message);
            }
        });

        admin.MapPut("/routines/{id:int}", async (int id, SaisieTache s, AounAutoDbContext db, CancellationToken ct) =>
        {
            if (await db.TachesRoutine.SingleOrDefaultAsync(t => t.Id == id, ct) is not { } tache)
                return Results.NotFound();
            try
            {
                tache.Modifier(s.Libelle, s.Ordre ?? tache.Ordre, s.Actif ?? tache.Actif);
            }
            catch (ArgumentException e)
            {
                return TravailEndpoints.Erreur(e.Message);
            }
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        admin.MapPut("/autonomie/regles", async (ReglesAutonomieDto r, AounAutoDbContext db, CancellationToken ct) =>
        {
            await db.Reglages.ExecuteUpdateAsync(x => x.SetProperty(g => g.EtapesObligatoires, r.EtapesObligatoires)
                .SetProperty(g => g.ControleQualiteObligatoire, r.ControleObligatoire).SetProperty(g => g.ValiderParBloc, r.ValiderParBloc)
                .SetProperty(g => g.VidangeControleeParUnAutre, r.VidangeParUnAutre), ct);
            return Results.NoContent();
        });

        admin.MapPost("/autonomie/absence", async (SaisieAbsence s, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            var maintenant = horloge.GetUtcNow();
            var remplacants = (await ComptesActifsAsync(db, maintenant, ct)).Where(PeutRemplacer);
            if (remplacants.All(c => c.Id != s.RemplacantId))
                return TravailEndpoints.Erreur("Choisissez un compte actif de l'équipe comme remplaçant.");
            AbsenceAdmin absence;
            try
            {
                absence = AbsenceAdmin.Creer(s.Du, s.Au, s.RemplacantId, s.AccepterRendezVous, HeureTunisie.Jour(maintenant));
            }
            catch (ArgumentException e)
            {
                return TravailEndpoints.Erreur(e.Message);
            }
            // Une seule absence prévue à la fois : la nouvelle remplace l'ancienne.
            foreach (var ancienne in await db.AbsencesAdmin.Where(a => !a.Annulee && a.Au >= absence.Du).ToListAsync(ct))
                ancienne.Annuler();
            db.AbsencesAdmin.Add(absence);
            await db.SaveChangesAsync(ct);
            return Results.Created("/api/admin/autonomie", new { absence.Id });
        });

        admin.MapDelete("/autonomie/absence/{id:guid}", async (Guid id, AounAutoDbContext db, CancellationToken ct) =>
        {
            if (await db.AbsencesAdmin.SingleOrDefaultAsync(a => a.Id == id, ct) is not { } absence)
                return Results.NotFound();
            absence.Annuler();
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        admin.MapGet("/autonomie", LireAsync);
        return app;
    }

    private static bool PeutRemplacer(CompteRemplacantDto c) => c.Role != Roles.Admin && c.Role != Roles.Apprenti;

    private static Task<List<CompteRemplacantDto>> ComptesActifsAsync(AounAutoDbContext db, DateTimeOffset maintenant, CancellationToken ct) =>
        (from u in db.Users.AsNoTracking()
         join ur in db.UserRoles on u.Id equals ur.UserId
         join r in db.Roles on ur.RoleId equals r.Id
         where r.Name != Roles.Client && (u.LockoutEnd == null || u.LockoutEnd <= maintenant)
         orderby u.NomAffiche
         select new CompteRemplacantDto(u.Id, u.NomAffiche, r.Name!)).ToListAsync(ct);

    private static async Task<AutonomieDto> LireAsync(AounAutoDbContext db, ServiceDroits droits, TimeProvider horloge, CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        var jour = HeureTunisie.Jour(maintenant);
        var debutJour = HeureTunisie.DebutJourUtc(jour);
        var semaine = maintenant.AddDays(-7);
        var reglages = await db.Reglages.AsNoTracking().SingleAsync(ct);
        var comptes = await ComptesActifsAsync(db, maintenant, ct);
        var absence = await db.AbsencesAdmin.AsNoTracking().Where(a => !a.Annulee && a.Au >= jour).OrderBy(a => a.Du).FirstOrDefaultAsync(ct);

        var passages = await db.Passages.AsNoTracking().Include(p => p.Vehicule)
            .Where(p => p.Etape == EtapePassage.Recue || p.Etape == EtapePassage.EnCours).OrderBy(p => p.FinPrevueLe).ToListAsync(ct);
        var ids = passages.Select(p => p.Id).ToList();
        var controles = await db.ControlesQualite.AsNoTracking().Where(c => ids.Contains(c.PassageId)).ToDictionaryAsync(c => c.PassageId, ct);
        var blocages = await db.Signalements.AsNoTracking().Where(s => s.ReponduLe == null)
            .Join(db.Passages, s => s.PassageId, p => p.Id, (s, p) => new { Signalement = s, p.Vehicule.Immatriculation }).ToListAsync(ct);
        var taches = await db.TachesRoutine.AsNoTracking().Where(t => t.Actif).ToListAsync(ct);
        var faites = (await db.RoutinesFaites.AsNoTracking().Where(r => r.Jour == jour).Select(r => r.TacheId).ToListAsync(ct)).ToHashSet();
        var rdv = await db.RendezVous.CountAsync(r => r.Statut == StatutRdv.EnAttente && r.Debut > maintenant && r.CreeLe < maintenant - AttenteNormale, ct);

        // ---- Maintenant ----
        var suivi = blocages.OrderBy(b => b.Signalement.Le).Select(b => new PointSuiviDto($"{b.Immatriculation} bloquée",
            $"{Signalement.Libelle(b.Signalement.Type)} : {b.Signalement.Texte} ({b.Signalement.Par ?? "le poste"}, {Heure(b.Signalement.Le)})", "/atelier", true)).ToList();
        foreach (var p in passages)
        {
            var c = controles.GetValueOrDefault(p.Id);
            if (c?.Statut == StatutControle.AControler && maintenant - c.DemandeLe > AttenteNormale)
                suivi.Add(new($"{p.Vehicule.Immatriculation} attend le contrôle", $"Finie depuis {Heure(c.DemandeLe)} par {c.DemandePar ?? "le poste"}", $"/qualite/{p.Id}", true));
            else if (p.FinPrevueLe <= maintenant)
                suivi.Add(new($"{p.Vehicule.Immatriculation} en retard", $"{p.Travaux} : fin prévue {ServiceRendezVous.Format(p.FinPrevueLe)}", $"/poste/{p.Id}", true));
            else if (p.Etape == EtapePassage.Recue && maintenant - p.RecueLe > AttenteNormale)
                suivi.Add(new($"{p.Vehicule.Immatriculation} pas commencée", $"{p.Travaux} : reçue à {Heure(p.RecueLe)}", $"/poste/{p.Id}", false));
        }
        if (rdv > 0)
            suivi.Add(new("Rendez-vous sans réponse", $"{rdv} demande(s) attendent depuis plus de 30 minutes", "/rendez-vous", true));
        var ouvertureTotal = taches.Where(t => t.Moment == MomentRoutine.Ouverture).ToList();
        var fermetureTotal = taches.Where(t => t.Moment == MomentRoutine.Fermeture).ToList();
        var heure = TimeOnly.FromDateTime(HeureTunisie.De(maintenant).DateTime);
        if (!reglages.JoursFermeture.Contains(jour.DayOfWeek))
        {
            if (heure > reglages.Ouverture.AddMinutes(30) && ouvertureTotal.Count(t => !faites.Contains(t.Id)) is var o and > 0)
                suivi.Add(new("Ouverture incomplète", $"{o} tâche(s) d'ouverture pas encore cochées", "/routines", false));
            if (heure > reglages.Fermeture.AddMinutes(30) && heure > reglages.Fermeture && fermetureTotal.Count(t => !faites.Contains(t.Id)) is var f and > 0)
                suivi.Add(new("Fermeture incomplète", $"{f} tâche(s) de fermeture pas cochées", "/routines", true));
        }

        // ---- 7 derniers jours : là où les règles n'ont pas été suivies ----
        var plaques = await db.Passages.AsNoTracking().Where(p => p.RecueLe >= semaine.AddDays(-30))
            .Select(p => new { p.Id, p.VehiculeId, p.Vehicule.Immatriculation }).ToDictionaryAsync(p => p.Id, ct);
        var ecarts = new List<(DateTimeOffset Le, Guid Passage, string Titre, string Texte)>();
        ecarts.AddRange((await db.ExceptionsAtelier.AsNoTracking().Where(e => e.Le >= semaine).ToListAsync(ct))
            .Select(e => (e.Le, e.PassageId, "prête sans contrôle", $"{e.Par ?? "Un responsable"} : « {e.Motif} »")));
        ecarts.AddRange((await db.ControlesQualite.AsNoTracking().Where(c => c.AutoControle && c.ControleLe >= semaine).ToListAsync(ct))
            .Select(c => (c.ControleLe!.Value, c.PassageId, "contrôlée par la même personne", $"{c.ControlePar} a fait le travail et le contrôle")));
        ecarts.AddRange((await db.LignesTravail.AsNoTracking().Where(l => l.Le >= semaine).ToListAsync(ct)).GroupBy(l => l.PassageId)
            .Where(LigneTravail.CocheesTropVite)
            .Select(g => (g.Max(l => l.Le)!.Value, g.Key, "étapes cochées trop vite", $"{g.Count()} étapes en moins de 2 minutes ({g.First().Par})")));
        var septJours = ecarts.Where(e => plaques.ContainsKey(e.Passage)).OrderByDescending(e => e.Le).Take(20)
            .Select(e => new PointSuiviDto($"{plaques[e.Passage].Immatriculation} {e.Titre}", $"{Jour(e.Le)} · {e.Texte}", $"/vehicules/{plaques[e.Passage].VehiculeId}", false)).ToList();

        // ---- Prêt pour une absence ? ----
        var matrice = await droits.MatriceAsync(ct);
        bool Quelquun(string module) => comptes.Any(c => c.Role != Roles.Admin && matrice.GetValueOrDefault(c.Role)?.Contains(module) == true);
        string Noms(string module) => string.Join(", ", comptes.Where(c => c.Role != Roles.Admin && matrice.GetValueOrDefault(c.Role)?.Contains(module) == true).Select(c => c.Nom).Distinct());
        PreparationDto Point(string module, string titre, string sinon) =>
            new(Quelquun(module), titre, Quelquun(module) ? Noms(module) : sinon, "/comptes");
        var preparation = new List<PreparationDto>
        {
            Point(Modules.RendezVous, "Répondre aux demandes de rendez-vous", "Personne d'autre que vous. Créez un compte gérant ou choisissez un remplaçant."),
            Point(Modules.Messages, "Répondre aux clients sur WhatsApp", "Personne d'autre que vous quand l'agent passe la main."),
            Point(Modules.Atelier, "Recevoir les voitures et répondre aux blocages", "Personne d'autre que vous. Créez un compte gérant ou comptoir."),
            Point(Modules.Caisse, "Encaisser et fermer la caisse", "Personne d'autre que vous. Créez un compte comptoir."),
            Point(Modules.Qualite, "Contrôler les voitures avant la remise", "Personne d'autre que vous : avec le contrôle obligatoire, les voitures vous attendraient."),
        };
        foreach (var (role, titre) in new[] { (Roles.Lavagiste, "Lavage et detailing"), (Roles.Mecanicien, "Mécanique") })
        {
            var noms = comptes.Where(c => c.Role == role).Select(c => c.Nom).ToList();
            preparation.Add(new(noms.Count > 0, $"{titre} : cocher les étapes", noms.Count > 0 ? string.Join(", ", noms) : $"Aucun compte {Roles.Libelle(role).ToLowerInvariant()}.", "/comptes"));
        }

        return new AutonomieDto(new(reglages.EtapesObligatoires, reglages.ControleQualiteObligatoire, reglages.ValiderParBloc, reglages.VidangeControleeParUnAutre),
            absence is null ? null : new(absence.Id, absence.Du, absence.Au, comptes.FirstOrDefault(c => c.Id == absence.RemplacantId)?.Nom ?? "Compte désactivé",
                absence.AccepterRendezVous, absence.Du <= jour),
            comptes.Where(PeutRemplacer).Select(c => c with { Role = Roles.Libelle(c.Role) }).ToList(), preparation, suivi, septJours,
            ouvertureTotal.Count(t => faites.Contains(t.Id)), ouvertureTotal.Count, fermetureTotal.Count(t => faites.Contains(t.Id)), fermetureTotal.Count,
            await db.Passages.CountAsync(p => p.PreteLe >= debutJour, ct));
    }

    private static string Heure(DateTimeOffset le) => HeureTunisie.De(le).ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
    private static string Jour(DateTimeOffset le) => HeureTunisie.De(le).ToString("dd/MM", System.Globalization.CultureInfo.InvariantCulture);
}
