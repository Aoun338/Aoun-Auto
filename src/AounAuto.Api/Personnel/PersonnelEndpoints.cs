using System.Security.Claims;
using AounAuto.Api.Caisse;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Personnel;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Personnel;

/// <summary>Fiche d'un employé. <see cref="SalaireMensuel"/> est toujours null pour le gérant.</summary>
public sealed record EmployeDto(Guid Id, string Nom, string? Telephone, TypePoste[] Postes, bool Actif, DateOnly? EmbaucheLe, string? Note,
    decimal? SalaireMensuel);

public sealed record SaisieEmploye(string? Nom, string? Telephone, TypePoste[]? Postes, decimal? SalaireMensuel, DateOnly? EmbaucheLe, string? Note);

public sealed record ChangementActifEmploye(bool Actif);

public sealed record SaisieCreneau(TypePoste Poste, TimeOnly Debut, TimeOnly Fin);

public sealed record SaisiePresence(StatutPresence Statut, TimeOnly? Arrivee, TimeOnly? Depart, string? Note);

public sealed record CopieSemaine(DateOnly De, DateOnly Vers);

public sealed record CaseJour(DateOnly Jour, TypePoste? Poste, TimeOnly? Debut, TimeOnly? Fin, StatutPresence? Statut);

public sealed record LigneSemaine(Guid EmployeId, string Nom, TypePoste[] Postes, bool Actif, List<CaseJour> Jours);

public sealed record JourSemaine(DateOnly Jour, string Nom, bool Ferme);

public sealed record SemaineDto(DateOnly Lundi, List<JourSemaine> Jours, List<LigneSemaine> Employes);

public sealed record LigneJour(Guid EmployeId, string Nom, string? Telephone, TypePoste[] Postes, TypePoste? Poste, TimeOnly? Debut, TimeOnly? Fin,
    StatutPresence? Statut, TimeOnly? Arrivee, TimeOnly? Depart, string? Note);

/// <summary>Pour un type de poste : personnes prévues et personnes qui travaillent vraiment (présent ou en retard).</summary>
public sealed record PosteJour(TypePoste Poste, int Prevus, int Presents, int NonNotes);

public sealed record JourneeDto(DateOnly Jour, bool Ferme, List<LigneJour> Employes, List<PosteJour> Postes);

public sealed record BilanEmploye(Guid EmployeId, string Nom, bool Actif, decimal? SalaireMensuel, BilanMois Bilan);

/// <summary>
/// Personnel : fiches (admin), planning de la semaine et présences (admin et gérant), bilan du mois avec salaires (admin).
/// Le comptoir n'y a pas accès.
/// </summary>
public static class PersonnelEndpoints
{
    /// <summary>Le gérant corrige les présences des 7 derniers jours ; au-delà, seulement l'admin.</summary>
    public const int JoursCorrectionGerant = 7;

    private const string RouteJour = CaisseEndpoints.RouteJour;

    public static IEndpointRouteBuilder MapPersonnel(this IEndpointRouteBuilder app)
    {
        var groupe = app.MapGroup("/api/personnel").RequireAuthorization(AounAuto.Api.Comptes.AccesModuleHandler.Politique(AounAuto.Domain.Comptes.Modules.Personnel)).WithTags("Personnel");

        // Fiches

        groupe.MapGet("/employes", async (bool? tous, AounAutoDbContext db, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            var admin = moi.IsInRole(Roles.Admin);
            var employes = await db.Employes.AsNoTracking().Where(e => tous == true || e.Actif).ToListAsync(ct);
            return employes.OrderByDescending(e => e.Actif).ThenBy(e => e.Nom).Select(e => Dto(e, admin)).ToList();
        });

        groupe.MapPost("/employes", async (SaisieEmploye s, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            Employe employe;
            try
            {
                employe = Employe.Creer(s.Nom, s.Telephone, s.Postes, s.SalaireMensuel, s.EmbaucheLe, s.Note, horloge.GetUtcNow());
            }
            catch (ArgumentException e)
            {
                return Results.BadRequest(new { erreur = e.Message });
            }
            db.Employes.Add(employe);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/personnel/employes/{employe.Id}", new { employe.Id });
        }).RequireAuthorization("Admin");

        groupe.MapPut("/employes/{id:guid}", async (Guid id, SaisieEmploye s, AounAutoDbContext db, CancellationToken ct) =>
        {
            var employe = await db.Employes.SingleOrDefaultAsync(e => e.Id == id, ct);
            if (employe is null)
                return Results.NotFound();
            try
            {
                employe.Modifier(s.Nom, s.Telephone, s.Postes, s.SalaireMensuel, s.EmbaucheLe, s.Note);
            }
            catch (ArgumentException e)
            {
                return Results.BadRequest(new { erreur = e.Message });
            }
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization("Admin");

        groupe.MapPut("/employes/{id:guid}/actif", async (Guid id, ChangementActifEmploye c, AounAutoDbContext db, TimeProvider horloge,
            CancellationToken ct) =>
        {
            var employe = await db.Employes.SingleOrDefaultAsync(e => e.Id == id, ct);
            if (employe is null)
                return Results.NotFound();
            employe.ChangerActif(c.Actif);
            if (!c.Actif)
            {
                // Une personne qui part n'est plus prévue les jours suivants ; son historique reste.
                var aujourdhui = HeureTunisie.Jour(horloge.GetUtcNow());
                await db.Planning.Where(p => p.EmployeId == id && p.Jour > aujourdhui).ExecuteDeleteAsync(ct);
            }
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization("Admin");

        // Planning

        groupe.MapGet("/semaine/" + RouteJour, async (DateOnly jour, AounAutoDbContext db, CancellationToken ct) =>
        {
            var lundi = CalculPersonnel.Lundi(jour);
            var dimanche = lundi.AddDays(6);
            var reglages = await db.Reglages.AsNoTracking().SingleAsync(ct);
            var creneaux = await db.Planning.AsNoTracking().Where(p => p.Jour >= lundi && p.Jour <= dimanche).ToListAsync(ct);
            var presences = await db.Presences.AsNoTracking().Where(p => p.Jour >= lundi && p.Jour <= dimanche).ToListAsync(ct);
            var avecDonnees = creneaux.Select(c => c.EmployeId).Concat(presences.Select(p => p.EmployeId)).ToHashSet();
            var employes = await db.Employes.AsNoTracking().Where(e => e.Actif || avecDonnees.Contains(e.Id)).ToListAsync(ct);

            var jours = Enumerable.Range(0, 7).Select(i => lundi.AddDays(i)).ToList();
            var lignes = employes.OrderByDescending(e => e.Actif).ThenBy(e => e.Nom).Select(e => new LigneSemaine(e.Id, e.Nom, e.Postes, e.Actif,
                jours.Select(j =>
                {
                    var c = creneaux.SingleOrDefault(x => x.EmployeId == e.Id && x.Jour == j);
                    var p = presences.SingleOrDefault(x => x.EmployeId == e.Id && x.Jour == j);
                    return new CaseJour(j, c?.Poste, c?.Debut, c?.Fin, p?.Statut);
                }).ToList())).ToList();
            return new SemaineDto(lundi,
                jours.Select(j => new JourSemaine(j, JoursFrancais.Nom(j.DayOfWeek), reglages.JoursFermeture.Contains(j.DayOfWeek))).ToList(),
                lignes);
        });

        groupe.MapPut("/planning/{employeId:guid}/" + RouteJour, async (Guid employeId, DateOnly jour, SaisieCreneau s, AounAutoDbContext db,
            TimeProvider horloge, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            if (PlanningFige(jour, moi, horloge))
                return Results.BadRequest(new { erreur = "Ce jour est passé : le planning ne change plus." });
            var employe = await db.Employes.SingleOrDefaultAsync(e => e.Id == employeId, ct);
            if (employe is null)
                return Results.NotFound();
            var creneau = await db.Planning.SingleOrDefaultAsync(p => p.EmployeId == employeId && p.Jour == jour, ct);
            try
            {
                if (creneau is null)
                    db.Planning.Add(CreneauPlanning.Creer(employe, jour, s.Poste, s.Debut, s.Fin));
                else
                    creneau.Modifier(employe, s.Poste, s.Debut, s.Fin);
            }
            catch (ArgumentException e)
            {
                return Results.BadRequest(new { erreur = e.Message });
            }
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                return Results.Conflict(new { erreur = "Le planning vient d'être modifié : rechargez la page." });
            }
            return Results.NoContent();
        });

        groupe.MapDelete("/planning/{employeId:guid}/" + RouteJour, async (Guid employeId, DateOnly jour, AounAutoDbContext db,
            TimeProvider horloge, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            if (PlanningFige(jour, moi, horloge))
                return Results.BadRequest(new { erreur = "Ce jour est passé : le planning ne change plus." });
            await db.Planning.Where(p => p.EmployeId == employeId && p.Jour == jour).ExecuteDeleteAsync(ct);
            return Results.NoContent();
        });

        // Recopie une semaine sur une autre, sans toucher aux jours déjà remplis.
        groupe.MapPost("/planning/copier", async (CopieSemaine c, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            var de = CalculPersonnel.Lundi(c.De);
            var vers = CalculPersonnel.Lundi(c.Vers);
            if (de == vers)
                return Results.BadRequest(new { erreur = "Choisissez une autre semaine." });
            var aujourdhui = HeureTunisie.Jour(horloge.GetUtcNow());
            var decalage = vers.DayNumber - de.DayNumber;
            var sources = await db.Planning.AsNoTracking().Where(p => p.Jour >= de && p.Jour <= de.AddDays(6)).ToListAsync(ct);
            var deja = (await db.Planning.AsNoTracking().Where(p => p.Jour >= vers && p.Jour <= vers.AddDays(6))
                .Select(p => new { p.EmployeId, p.Jour }).ToListAsync(ct)).Select(x => (x.EmployeId, x.Jour)).ToHashSet();
            var employes = await db.Employes.Where(e => e.Actif).ToDictionaryAsync(e => e.Id, ct);
            var copies = 0;
            foreach (var s in sources)
            {
                var jour = s.Jour.AddDays(decalage);
                // Jours passés, personnes parties, postes qu'elles ne font plus et jours déjà remplis : ignorés.
                if (jour < aujourdhui || deja.Contains((s.EmployeId, jour)) || !employes.TryGetValue(s.EmployeId, out var employe)
                    || !employe.SaitTravaillerA(s.Poste))
                    continue;
                db.Planning.Add(CreneauPlanning.Creer(employe, jour, s.Poste, s.Debut, s.Fin));
                copies++;
            }
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                return Results.Conflict(new { erreur = "Le planning vient d'être modifié : rechargez la page." });
            }
            return Results.Ok(new { copies });
        });

        // Journée : qui est prévu, qui est là, postes sans personne.

        groupe.MapGet("/jour/" + RouteJour, async (DateOnly jour, AounAutoDbContext db, CancellationToken ct) =>
            await LireJourneeAsync(db, jour, ct));

        groupe.MapPut("/presences/{employeId:guid}/" + RouteJour, async (Guid employeId, DateOnly jour, SaisiePresence s, AounAutoDbContext db,
            TimeProvider horloge, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            var maintenant = horloge.GetUtcNow();
            if (RefusPresence(jour, s.Statut, moi, maintenant) is { } refus)
                return Results.BadRequest(new { erreur = refus });
            if (!await db.Employes.AnyAsync(e => e.Id == employeId, ct))
                return Results.NotFound();
            var presence = await db.Presences.SingleOrDefaultAsync(p => p.EmployeId == employeId && p.Jour == jour, ct);
            try
            {
                if (presence is null)
                    db.Presences.Add(Presence.Creer(employeId, jour, s.Statut, s.Arrivee, s.Depart, s.Note, CaisseEndpoints.IdDe(moi), maintenant));
                else
                    presence.Modifier(s.Statut, s.Arrivee, s.Depart, s.Note, CaisseEndpoints.IdDe(moi), maintenant);
            }
            catch (ArgumentException e)
            {
                return Results.BadRequest(new { erreur = e.Message });
            }
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                return Results.Conflict(new { erreur = "La présence vient d'être notée : rechargez la page." });
            }
            return Results.NoContent();
        });

        groupe.MapDelete("/presences/{employeId:guid}/" + RouteJour, async (Guid employeId, DateOnly jour, AounAutoDbContext db,
            TimeProvider horloge, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            var aujourdhui = HeureTunisie.Jour(horloge.GetUtcNow());
            if (!moi.IsInRole(Roles.Admin) && jour < aujourdhui.AddDays(-JoursCorrectionGerant))
                return Results.BadRequest(new { erreur = $"Au-delà de {JoursCorrectionGerant} jours, seul l'admin corrige les présences." });
            await db.Presences.Where(p => p.EmployeId == employeId && p.Jour == jour).ExecuteDeleteAsync(ct);
            return Results.NoContent();
        });

        // Bilan du mois (paie) : l'admin seulement.

        groupe.MapGet("/mois/{annee:int}/{mois:int}", async (int annee, int mois, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            if (annee is < 2000 or > 2100 || mois is < 1 or > 12)
                return Results.BadRequest(new { erreur = "Mois invalide." });
            var debut = new DateOnly(annee, mois, 1);
            var fin = debut.AddMonths(1).AddDays(-1);
            var aujourdhui = HeureTunisie.Jour(horloge.GetUtcNow());
            var creneaux = await db.Planning.AsNoTracking().Where(p => p.Jour >= debut && p.Jour <= fin).ToListAsync(ct);
            var presences = await db.Presences.AsNoTracking().Where(p => p.Jour >= debut && p.Jour <= fin).ToListAsync(ct);
            var avecDonnees = creneaux.Select(c => c.EmployeId).Concat(presences.Select(p => p.EmployeId)).ToHashSet();
            var employes = await db.Employes.AsNoTracking().Where(e => e.Actif || avecDonnees.Contains(e.Id)).ToListAsync(ct);
            return Results.Ok(employes.OrderByDescending(e => e.Actif).ThenBy(e => e.Nom).Select(e => new BilanEmploye(e.Id, e.Nom, e.Actif,
                e.SalaireMensuel,
                CalculPersonnel.Bilan(creneaux.Where(c => c.EmployeId == e.Id).ToList(), presences.Where(p => p.EmployeId == e.Id).ToList(),
                    aujourdhui))).ToList());
        }).RequireAuthorization("Admin");

        return app;
    }

    /// <summary>La journée d'un jour : utilisable aussi par la page du matin.</summary>
    public static async Task<JourneeDto> LireJourneeAsync(AounAutoDbContext db, DateOnly jour, CancellationToken ct)
    {
        var reglages = await db.Reglages.AsNoTracking().SingleAsync(ct);
        var creneaux = await db.Planning.AsNoTracking().Where(p => p.Jour == jour).ToDictionaryAsync(p => p.EmployeId, ct);
        var presences = await db.Presences.AsNoTracking().Where(p => p.Jour == jour).ToDictionaryAsync(p => p.EmployeId, ct);
        var avecDonnees = creneaux.Keys.Concat(presences.Keys).Distinct().ToList();
        var employes = await db.Employes.AsNoTracking().Where(e => e.Actif || avecDonnees.Contains(e.Id)).ToListAsync(ct);

        var lignes = employes
            .Select(e => (e, c: creneaux.GetValueOrDefault(e.Id), p: presences.GetValueOrDefault(e.Id)))
            // Prévus d'abord, par heure d'arrivée ; ensuite ceux qui sont de repos.
            .OrderBy(x => x.c is null).ThenBy(x => x.c?.Debut).ThenBy(x => x.e.Nom)
            .Select(x => new LigneJour(x.e.Id, x.e.Nom, x.e.Telephone, x.e.Postes, x.c?.Poste, x.c?.Debut, x.c?.Fin, x.p?.Statut, x.p?.Arrivee,
                x.p?.Depart, x.p?.Note))
            .ToList();
        // Dans l'ordre de l'écran : lavage, detailing, mécanique.
        var postes = new[] { TypePoste.Lavage, TypePoste.Detailing, TypePoste.Mecanique }.Select(poste => new PosteJour(poste,
            Prevus: creneaux.Values.Count(c => c.Poste == poste),
            Presents: creneaux.Values.Count(c => c.Poste == poste && presences.GetValueOrDefault(c.EmployeId)?.ATravaille == true),
            NonNotes: creneaux.Values.Count(c => c.Poste == poste && !presences.ContainsKey(c.EmployeId)))).ToList();
        return new JourneeDto(jour, reglages.JoursFermeture.Contains(jour.DayOfWeek), lignes, postes);
    }

    private static EmployeDto Dto(Employe e, bool admin) =>
        new(e.Id, e.Nom, e.Telephone, e.Postes, e.Actif, e.EmbaucheLe, e.Note, admin ? e.SalaireMensuel : null);

    /// <summary>Le planning d'un jour passé ne change plus, sauf pour l'admin.</summary>
    private static bool PlanningFige(DateOnly jour, ClaimsPrincipal moi, TimeProvider horloge) =>
        !moi.IsInRole(Roles.Admin) && jour < HeureTunisie.Jour(horloge.GetUtcNow());

    /// <summary>
    /// Présent, en retard ou absent : seulement un jour déjà arrivé. Congé et maladie peuvent être notés à l'avance.
    /// Le gérant corrige les 7 derniers jours ; l'admin n'a pas de limite.
    /// </summary>
    public static string? RefusPresence(DateOnly jour, StatutPresence statut, ClaimsPrincipal moi, DateTimeOffset maintenant)
    {
        var aujourdhui = HeureTunisie.Jour(maintenant);
        if (jour > aujourdhui && statut is not (StatutPresence.Conge or StatutPresence.Malade))
            return "Ce jour n'est pas encore arrivé : seuls un congé ou un arrêt maladie se notent à l'avance.";
        if (!moi.IsInRole(Roles.Admin) && jour < aujourdhui.AddDays(-JoursCorrectionGerant))
            return $"Au-delà de {JoursCorrectionGerant} jours, seul l'admin corrige les présences.";
        return null;
    }
}
