using AounAuto.Domain.Atelier;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Messagerie;
using AounAuto.Domain.Personnel;
using AounAuto.Domain.Planning;
using AounAuto.Domain.Qualite;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Infrastructure.Planning;

public sealed record EmployeDuJour(Guid Id, string Nom, TypePoste[] Postes, TypePoste PostePrevu, TimeOnly Debut, TimeOnly Fin, StatutPresence? Statut,
    int Travaux, int Minutes);

/// <summary>Un rendez-vous (<paramref name="RdvId"/>) ou une voiture à l'atelier (<paramref name="PassageId"/>).</summary>
public sealed record TravailDuJour(Guid? RdvId, Guid? PassageId, string Etat, DateTimeOffset Debut, DateTimeOffset Fin, string? Client, string Telephone,
    string? Voiture, string? Plaque, string Prestation, TypePoste Poste, Guid? EmployeId, string? Employe, bool Manuelle, string? Note, string? Alerte);

/// <summary>Un client à qui proposer un créneau libéré.</summary>
public sealed record CandidatCreneau(Guid RdvId, string? Client, string Telephone, string Prestation, DateTimeOffset Actuel, bool ARappeler);

public sealed record CreneauLibere(Guid RdvId, DateTimeOffset Debut, DateTimeOffset Fin, TypePoste Poste, string Prestation, List<CandidatCreneau> Candidats);

public sealed record PlanningDuJour(DateOnly Jour, bool Ferme, bool EquipePrevue, List<EmployeDuJour> Equipe, List<TravailDuJour> Travaux, List<CreneauLibere> Liberes);

/// <summary>
/// Agent Planning : donne chaque voiture à une personne présente qui connaît le poste, change la personne en cas d'absence,
/// et propose à qui donner un créneau libéré. Relancé chaque minute et à l'ouverture de la page.
/// </summary>
public sealed class ServicePlanningAtelier(DbContextOptions<AounAutoDbContext> options, TimeProvider horloge)
{
    private const long Verrou = 20261223; // numéro quelconque, réservé à la répartition

    public const int JoursAVenir = 7;

    /// <summary>Durée comptée pour une voiture qui aurait dû être finie : elle occupe encore quelqu'un.</summary>
    private static readonly TimeSpan ResteMinimum = TimeSpan.FromMinutes(30);

    public async Task MettreAJourAVenirAsync(CancellationToken ct)
    {
        var jour = HeureTunisie.Jour(horloge.GetUtcNow());
        for (var i = 0; i < JoursAVenir; i++)
            await MettreAJourAsync(jour.AddDays(i), ct);
    }

    /// <summary>Répartit la journée et enregistre seulement ce qui change. Un jour passé ou sans équipe prévue ne bouge pas.</summary>
    public async Task MettreAJourAsync(DateOnly jour, CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        if (jour < HeureTunisie.Jour(maintenant))
            return;
        await using var db = new AounAutoDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({Verrou})", ct);
        var j = await ChargerAsync(db, jour, maintenant, ct);

        // La voiture est arrivée : la personne prévue pour le rendez-vous garde la voiture.
        foreach (var (rdv, passage) in j.Arrivees)
        {
            if (j.Affectations.SingleOrDefault(a => a.RdvId == rdv.Id) is not { } a)
                continue;
            if (Postes.Pour(rdv.Service.Categorie) == passage.Poste && j.Affectations.All(x => x.PassageId != passage.Id))
                (a.RdvId, a.PassageId) = (null, passage.Id);
            else
            {
                db.Affectations.Remove(a);
                j.Affectations.Remove(a);
            }
        }

        if (j.EquipePrevue)
            foreach (var p in Repartir(j, maintenant))
            {
                var a = j.Affectations.SingleOrDefault(x => (x.RdvId ?? x.PassageId) == p.TravailId);
                if (p.EmployeId is not { } employe)
                {
                    if (a is not null)
                        db.Affectations.Remove(a);
                    continue;
                }
                if (a is null)
                {
                    var estRdv = j.Rdvs.Any(r => r.Id == p.TravailId);
                    db.Affectations.Add(new Affectation { RdvId = estRdv ? p.TravailId : null, PassageId = estRdv ? null : p.TravailId, EmployeId = employe, Le = maintenant });
                }
                else if (a.EmployeId != employe)
                    (a.Note, a.EmployeId, a.Manuelle, a.Par, a.Le) = (RaisonChangement(j, a.EmployeId), employe, false, null, maintenant);
            }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    /// <summary>Choix d'une personne ; <paramref name="employeId"/> null = laisser l'appli répartir. Renvoie l'erreur à afficher, ou null.</summary>
    public async Task<string?> ChoisirAsync(Guid? rdvId, Guid? passageId, Guid? employeId, string? par, CancellationToken ct)
    {
        await using var db = new AounAutoDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({Verrou})", ct);
        TypePoste poste;
        if (rdvId is { } r && passageId is null && await db.RendezVous.AsNoTracking().Include(x => x.Service)
                .SingleOrDefaultAsync(x => x.Id == r && x.Statut == StatutRdv.Valide, ct) is { } rdv)
            poste = Postes.Pour(rdv.Service.Categorie);
        else if (passageId is { } p && rdvId is null && await db.Passages.AsNoTracking()
                     .SingleOrDefaultAsync(x => x.Id == p && (x.Etape == EtapePassage.Recue || x.Etape == EtapePassage.EnCours), ct) is { } passage)
            poste = passage.Poste;
        else
            return "Ce travail n'est plus à répartir : rechargez la page.";

        var a = await db.Affectations.SingleOrDefaultAsync(x => rdvId != null ? x.RdvId == rdvId : x.PassageId == passageId, ct);
        if (employeId is not { } id)
        {
            if (a is not null)
                db.Affectations.Remove(a);
        }
        else
        {
            if (await db.Employes.AsNoTracking().SingleOrDefaultAsync(e => e.Id == id && e.Actif, ct) is not { } employe)
                return "Cette personne ne fait plus partie de l'équipe.";
            if (!employe.SaitTravaillerA(poste))
                return $"{employe.Nom} n'est pas prévu au poste {NomsPostes.Nom(poste)} : modifiez sa fiche d'abord.";
            if (a is null)
                db.Affectations.Add(a = new Affectation { RdvId = rdvId, PassageId = passageId });
            (a.EmployeId, a.Manuelle, a.Par, a.Le, a.Note) = (id, true, par, horloge.GetUtcNow(), null);
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return null;
    }

    /// <summary>La journée à l'écran, d'après ce qui est enregistré.</summary>
    public async Task<PlanningDuJour> LireAsync(DateOnly jour, CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        await using var db = new AounAutoDbContext(options);
        var j = await ChargerAsync(db, jour, maintenant, ct);
        var noms = await db.Employes.AsNoTracking().ToDictionaryAsync(e => e.Id, e => e.Nom, ct);
        var manques = j.EquipePrevue && jour >= HeureTunisie.Jour(maintenant)
            ? Repartir(j, maintenant).Where(p => p.Manque is not null).ToDictionary(p => p.TravailId, p => p.Manque!.Value)
            : [];

        TravailDuJour Ligne(Guid? rdv, Guid? passage, string etat, DateTimeOffset debut, DateTimeOffset fin, Client client, string? voiture, string? plaque,
            string prestation, TypePoste poste)
        {
            var id = rdv ?? passage;
            var a = j.Affectations.SingleOrDefault(x => (x.RdvId ?? x.PassageId) == id);
            var alerte = !manques.TryGetValue(id!.Value, out var manque) ? null
                : manque == ManqueEquipe.TousOccupes ? "Tout le monde est déjà occupé à cette heure"
                : $"Personne de présent pour le poste {NomsPostes.Nom(poste)} à cette heure";
            return new TravailDuJour(rdv, passage, etat, HeureTunisie.De(debut), HeureTunisie.De(fin), client.Nom, client.Telephone, voiture, plaque, prestation, poste,
                alerte is null ? a?.EmployeId : null, alerte is null && a is not null ? noms.GetValueOrDefault(a.EmployeId) : null, a?.Manuelle ?? false, a?.Note, alerte);
        }

        var travaux = j.Rdvs.Concat(j.EnAttente).Select(r => Ligne(r.Id, null, r.Statut == StatutRdv.Valide ? "Attendue" : "À valider", r.Debut, r.Fin, r.Client,
                r.VehiculeDescription, r.Immatriculation, r.Service.Nom, Postes.Pour(r.Service.Categorie)))
            .Concat(j.Passages.Select(p => Ligne(null, p.Id, j.AuControle.Contains(p.Id) ? "Au contrôle" : p.Etape == EtapePassage.Recue ? "Reçue" : "En cours",
                p.RecueLe, p.FinPrevueLe, p.Client, p.Vehicule.Modele, p.Vehicule.Immatriculation, p.Travaux, p.Poste)))
            .OrderBy(t => t.Debut).ToList();

        var equipe = j.Creneaux.Join(j.Employes, c => c.EmployeId, e => e.Id, (c, e) =>
        {
            var siens = travaux.Where(t => t.EmployeId == e.Id).ToList();
            return new EmployeDuJour(e.Id, e.Nom, e.Postes, c.Poste, c.Debut, c.Fin, j.Presences.GetValueOrDefault(e.Id)?.Statut, siens.Count,
                (int)siens.Sum(t => (t.Fin - t.Debut).TotalMinutes));
        }).OrderBy(e => e.Debut).ThenBy(e => e.Nom).ToList();

        return new PlanningDuJour(jour, j.Reglages.JoursFermeture.Contains(jour.DayOfWeek), j.EquipePrevue, equipe, travaux,
            await LiberesAsync(db, jour, maintenant, j.Reglages, ct));
    }

    /// <summary>Rendez-vous annulés dont la place est toujours libre, avec les clients à qui la proposer.</summary>
    private static async Task<List<CreneauLibere>> LiberesAsync(AounAutoDbContext db, DateOnly jour, DateTimeOffset maintenant, ReglagesGarage reglages, CancellationToken ct)
    {
        var (debutJour, finJour) = Bornes(jour);
        var annules = await db.RendezVous.AsNoTracking().Include(r => r.Service)
            .Where(r => r.Statut == StatutRdv.Annule && r.Debut > maintenant && r.Debut >= debutJour && r.Debut < finJour).OrderBy(r => r.Debut).ToListAsync(ct);
        if (annules.Count == 0)
            return [];
        var recents = maintenant.AddDays(-7);
        var autres = await db.RendezVous.AsNoTracking().Include(r => r.Service).Include(r => r.Client)
            .Where(r => (r.Debut > maintenant && (r.Statut == StatutRdv.Valide || r.Statut == StatutRdv.EnAttente))
                        || (r.Statut == StatutRdv.ARappeler && r.TraiteLe >= recents)).ToListAsync(ct);
        var voitures = await db.Passages.AsNoTracking().Where(p => p.Etape == EtapePassage.Recue || p.Etape == EtapePassage.EnCours)
            .Select(p => new { p.Poste, p.RecueLe, p.FinPrevueLe }).ToListAsync(ct);
        var liberes = new List<CreneauLibere>();
        foreach (var r in annules)
        {
            var poste = Postes.Pour(r.Service.Categorie);
            var memePoste = autres.Where(x => Postes.Pour(x.Service.Categorie) == poste).ToList();
            var occupes = memePoste.Where(x => x.Statut != StatutRdv.ARappeler).Select(x => (x.Id, Creneau: new Creneau(x.Debut, x.Fin)))
                .Concat(voitures.Where(v => v.Poste == poste).Select(v => (Id: Guid.Empty, Creneau: new Creneau(v.RecueLe, v.FinPrevueLe)))).ToList();
            bool Tient(TimeSpan duree, Guid sauf) =>
                CalculCreneaux.EstLibre(reglages, poste, occupes.Where(o => o.Id != sauf).Select(o => o.Creneau).ToList(), r.Debut, duree, maintenant);
            if (!Tient(CalculCreneaux.Pas, Guid.Empty) || liberes.Any(l => l.Debut == r.Debut && l.Poste == poste))
                continue;
            var candidats = memePoste.Where(x => (x.Statut == StatutRdv.ARappeler || (x.Statut == StatutRdv.Valide && x.Debut > r.Debut))
                                                 && x.ClientId != r.ClientId && Tient(x.Fin - x.Debut, x.Id))
                // D'abord ceux que le garage devait rappeler, puis les rendez-vous les plus proches.
                .OrderBy(x => x.Statut == StatutRdv.ARappeler ? 0 : 1).ThenBy(x => x.Debut).Take(4)
                .Select(x => new CandidatCreneau(x.Id, x.Client.Nom, x.TelephoneContact ?? x.Client.Telephone, x.Service.Nom, HeureTunisie.De(x.Debut), x.Statut == StatutRdv.ARappeler))
                .ToList();
            liberes.Add(new CreneauLibere(r.Id, HeureTunisie.De(r.Debut), HeureTunisie.De(r.Fin), poste, r.Service.Nom, candidats));
        }
        return liberes;
    }

    private sealed record Journee(ReglagesGarage Reglages, DateOnly Jour, List<Employe> Employes, List<CreneauPlanning> Creneaux, Dictionary<Guid, Presence> Presences,
        List<DemandeRdv> Rdvs, List<DemandeRdv> EnAttente, List<Passage> Passages, HashSet<Guid> AuControle, List<(DemandeRdv Rdv, Passage Passage)> Arrivees,
        List<Affectation> Affectations)
    {
        public bool EquipePrevue => Creneaux.Count > 0;
    }

    private static (DateTimeOffset Debut, DateTimeOffset Fin) Bornes(DateOnly jour) => (HeureTunisie.DebutJourUtc(jour), HeureTunisie.DebutJourUtc(jour.AddDays(1)));

    private static async Task<Journee> ChargerAsync(AounAutoDbContext db, DateOnly jour, DateTimeOffset maintenant, CancellationToken ct)
    {
        var (debut, fin) = Bornes(jour);
        var reglages = await db.Reglages.AsNoTracking().SingleAsync(ct);
        var employes = await db.Employes.AsNoTracking().Where(e => e.Actif).ToListAsync(ct);
        var creneaux = (await db.Planning.AsNoTracking().Where(p => p.Jour == jour).ToListAsync(ct)).Where(c => employes.Any(e => e.Id == c.EmployeId)).ToList();
        var presences = await db.Presences.AsNoTracking().Where(p => p.Jour == jour).ToDictionaryAsync(p => p.EmployeId, ct);
        var rdvs = await db.RendezVous.AsNoTracking().Include(r => r.Client).Include(r => r.Service)
            .Where(r => r.Debut >= debut && r.Debut < fin && (r.Statut == StatutRdv.Valide || r.Statut == StatutRdv.EnAttente)).OrderBy(r => r.Debut).ToListAsync(ct);

        // Voitures au garage : celles d'aujourd'hui, et pour un jour à venir celles qui y seront encore.
        var passages = await db.Passages.AsNoTracking().Include(p => p.Client).Include(p => p.Vehicule)
            .Where(p => (p.Etape == EtapePassage.Recue || p.Etape == EtapePassage.EnCours) && p.RecueLe < fin).ToListAsync(ct);
        if (jour != HeureTunisie.Jour(maintenant))
            passages = passages.Where(p => p.FinPrevueLe > debut).ToList();
        // Une voiture arrivée, même déjà finie, remplace son rendez-vous.
        var recues = await db.Passages.AsNoTracking().Where(p => p.RecueLe >= debut && p.RecueLe < fin).ToListAsync(ct);
        var arrivees = new List<(DemandeRdv, Passage)>();
        foreach (var r in rdvs.Where(r => r.Statut == StatutRdv.Valide).ToList())
        {
            var poste = Postes.Pour(r.Service.Categorie);
            if (recues.Where(p => r.VehiculeId is { } v ? p.VehiculeId == v : p.ClientId == r.ClientId)
                    .OrderBy(p => p.Poste == poste ? 0 : 1).ThenBy(p => p.RecueLe).FirstOrDefault() is not { } passage)
                continue;
            arrivees.Add((r, passage));
            recues.Remove(passage);
            rdvs.Remove(r);
        }

        var rdvIds = rdvs.Select(r => r.Id).Concat(arrivees.Select(a => a.Item1.Id)).ToList();
        var passageIds = passages.Select(p => p.Id).Concat(arrivees.Select(a => a.Item2.Id)).ToList();
        var affectations = await db.Affectations
            .Where(a => (a.RdvId != null && rdvIds.Contains(a.RdvId.Value)) || (a.PassageId != null && passageIds.Contains(a.PassageId.Value))).ToListAsync(ct);
        var auControle = (await db.ControlesQualite.AsNoTracking().Where(c => passageIds.Contains(c.PassageId) && c.Statut != StatutControle.ARetoucher)
            .Select(c => c.PassageId).ToListAsync(ct)).ToHashSet();
        return new Journee(reglages, jour, employes, creneaux, presences, rdvs.Where(r => r.Statut == StatutRdv.Valide).ToList(),
            rdvs.Where(r => r.Statut == StatutRdv.EnAttente).ToList(), passages, auControle, arrivees, affectations);
    }

    private static List<Placement> Repartir(Journee j, DateTimeOffset maintenant)
    {
        var equipe = j.Creneaux.Where(c => j.Presences.GetValueOrDefault(c.EmployeId) is not { ATravaille: false })
            .Join(j.Employes, c => c.EmployeId, e => e.Id, (c, e) => new Disponible(e.Id, e.Nom, e.Postes, c.Poste, HeureTunisie.Le(j.Jour, c.Debut),
                // Parti plus tôt que prévu : il ne prend plus rien après.
                HeureTunisie.Le(j.Jour, j.Presences.GetValueOrDefault(c.EmployeId)?.Depart is { } d && d < c.Fin ? d : c.Fin))).ToList();

        TravailAPlacer Travail(Guid id, TypePoste poste, DateTimeOffset debut, DateTimeOffset fin, bool dejaLa)
        {
            var a = j.Affectations.SingleOrDefault(x => (x.RdvId ?? x.PassageId) == id);
            return new TravailAPlacer(id, poste, debut, fin, a?.EmployeId, a?.Manuelle ?? false, dejaLa);
        }

        // Rendez-vous dont l'heure est passée sans que la voiture arrive : plus personne n'est réservé pour lui.
        var travaux = j.Rdvs.Where(r => r.Fin > maintenant).Select(r => Travail(r.Id, Postes.Pour(r.Service.Categorie), r.Debut, r.Fin, false)).ToList();
        // Une voiture déjà là compte à partir de maintenant (ou de l'ouverture), jusqu'à sa fin prévue.
        var ouverture = HeureTunisie.Le(j.Jour, j.Reglages.Ouverture);
        var fermeture = HeureTunisie.Le(j.Jour, j.Reglages.Fermeture);
        var debut = maintenant > ouverture ? maintenant : ouverture;
        if (debut < fermeture)
            foreach (var p in j.Passages.Where(p => !j.AuControle.Contains(p.Id)))
            {
                var fin = p.FinPrevueLe > debut + ResteMinimum ? p.FinPrevueLe : debut + ResteMinimum;
                travaux.Add(Travail(p.Id, p.Poste, debut, fin < fermeture ? fin : fermeture, true));
            }
        return RepartitionAtelier.Repartir(travaux, equipe);
    }

    private static string RaisonChangement(Journee j, Guid avant)
    {
        var nom = j.Employes.SingleOrDefault(e => e.Id == avant)?.Nom;
        if (nom is null)
            return "La personne prévue ne fait plus partie de l'équipe";
        return j.Presences.GetValueOrDefault(avant)?.Statut switch
        {
            StatutPresence.Absent => $"{nom} est absent(e)",
            StatutPresence.Conge => $"{nom} est en congé",
            StatutPresence.Malade => $"{nom} est malade",
            _ => $"{nom} n'est plus disponible à cette heure",
        };
    }
}
