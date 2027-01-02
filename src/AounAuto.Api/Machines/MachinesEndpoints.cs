using System.Globalization;
using System.Security.Claims;
using AounAuto.Api.Achats;
using AounAuto.Api.Caisse;
using AounAuto.Api.Comptes;
using AounAuto.Domain.Achats;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Machines;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Atelier;
using AounAuto.Infrastructure.Donnees;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Machines;

public sealed record PanneDto(Guid Id, Guid MachineId, string Machine, string Description, bool Arretee, Guid? PhotoId, string SignaleePar,
    DateTimeOffset SignaleeLe, string? Reparation, string? RepareePar, DateTimeOffset? RepareeLe);

/// <param name="FaitePar">Qui l'a fait aujourd'hui ; null = pas encore fait aujourd'hui.</param>
public sealed record TacheMachineDto(Guid Id, Guid MachineId, string Machine, string Libelle, string? Consigne, FaitPar Qui, int Nombre,
    UniteFrequence Unite, MomentJournee? Moment, string? Mesure, string? UniteMesure, decimal? MesureMin, decimal? MesureMax, int? ApresVoitures,
    int VoituresDepuis, DateOnly Echeance, EtatTache Etat, bool Active, string? FaitePar, Guid? ExecutionId, bool PeutAnnuler);

public sealed record MachineResumeDto(Guid Id, string Nom, string? Emplacement, Guid? PhotoId, bool Active, int AFaire, int EnRetard, DateOnly? Prochaine);

/// <summary>Dernière mesure d'un geste, hors de ses limites.</summary>
public sealed record MesureHorsLimiteDto(Guid MachineId, string Machine, string Mesure, decimal Valeur, string? Unite, DateOnly Jour);

public sealed record ModeleMachineDto(string Cle, string Nom, int Gestes);

public sealed record MachinesDto(DateOnly Jour, bool Ferme, bool PeutGerer, List<PanneDto> Pannes, List<MesureHorsLimiteDto> HorsLimite,
    List<TacheMachineDto> Taches, List<MachineResumeDto> Machines, List<ModeleMachineDto> Modeles);

public sealed record ExecutionDto(Guid Id, string Geste, DateTimeOffset Le, string Par, decimal? Mesure, string? UniteMesure, bool HorsLimite,
    string? Note, Guid? PhotoId);

public sealed record AchatMachineDto(Guid Id, DateOnly Date, string? Fournisseur, decimal TotalTtc);

/// <param name="Part">Coût des 12 derniers mois en % du prix de la machine ; null si le prix n'est pas noté.</param>
public sealed record CoutMachineDto(decimal Total, decimal DouzeMois, decimal? PrixAchat, int? Part, List<AchatMachineDto> Achats);

public sealed record FicheMachineDto(Guid Id, string Nom, string? Emplacement, string? Marque, string? NumeroSerie, DateOnly? MiseEnServiceLe,
    DateOnly? GarantieJusquau, decimal? PrixAchat, string? Technicien1, string? Telephone1, string? Technicien2, string? Telephone2, string? Note, Guid? PhotoId,
    Guid? NoticeId, bool Active, bool PeutGerer, PanneDto? Panne, List<TacheMachineDto> Taches, List<ExecutionDto> Historique,
    List<PanneDto> Pannes, CoutMachineDto? Cout);

public sealed record AjoutMachines(List<string>? Modeles, string? Nom);

public sealed record SaisieReparation(string? Reparation);

/// <summary>Entretien des machines : gestes à cocher, pannes, techniciens, coût. L'équipe coche et signale, l'admin règle machines et fréquences.</summary>
public static class MachinesEndpoints
{
    private const long TaillePhoto = 2 * 1024 * 1024;
    private const long TailleNotice = 10 * 1024 * 1024;

    public static IEndpointRouteBuilder MapMachines(this IEndpointRouteBuilder app)
    {
        var equipe = app.MapGroup("/api/machines").RequireAuthorization(AccesModuleHandler.Politique(Modules.Machines)).WithTags("Machines");

        equipe.MapGet("", ListeAsync);
        equipe.MapGet("/{id:guid}", FicheAsync);

        equipe.MapPost("/taches/{id:guid}/faite", async (Guid id, [FromForm] string? mesure, [FromForm] string? note, IFormFile? photo,
            ClaimsPrincipal moi, AounAutoDbContext db, IStockagePhotos stockage, TimeProvider horloge, CancellationToken ct) =>
        {
            var tache = await db.TachesEntretien.SingleOrDefaultAsync(t => t.Id == id, ct);
            if (tache is null || !await db.Machines.AnyAsync(m => m.Id == tache.MachineId && m.Active, ct))
                return Results.NotFound();
            decimal? valeur = null;
            if (!string.IsNullOrWhiteSpace(mesure))
            {
                if (!decimal.TryParse(mesure.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var v))
                    return Erreur("Vérifiez la mesure.");
                valeur = v;
            }
            var maintenant = horloge.GetUtcNow();
            var jour = HeureTunisie.Jour(maintenant);
            if (await db.ExecutionsEntretien.AnyAsync(e => e.TacheId == id && e.Jour == jour, ct))
                return Results.Conflict(new { erreur = "Ce geste est déjà coché aujourd'hui." });
            var (fichier, contenu, refus) = await LireAsync(photo, tache.MachineId, false, maintenant, ct);
            if (refus is not null)
                return refus;
            ExecutionEntretien execution;
            try
            {
                execution = tache.Faire(valeur, note, fichier?.Id, CaisseEndpoints.IdDe(moi), moi.FindFirstValue("name"), jour, maintenant);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                return Erreur(e.Message);
            }
            db.ExecutionsEntretien.Add(execution);
            if (!await EnregistrerAsync(db, stockage, fichier, contenu, ct))
                return Results.Conflict(new { erreur = "Ce geste est déjà coché aujourd'hui." });
            return Results.Ok(new { execution.Id, execution.HorsLimite });
        }).DisableAntiforgery(); // appel authentifié par jeton Bearer, pas par cookie : pas de risque CSRF

        // Coché par erreur : le jour même, par la personne qui a coché ou par l'admin.
        equipe.MapDelete("/executions/{id:guid}", async (Guid id, ClaimsPrincipal moi, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            var execution = await db.ExecutionsEntretien.SingleOrDefaultAsync(e => e.Id == id, ct);
            if (execution is null)
                return Results.NotFound();
            if (!PeutAnnuler(execution, moi, HeureTunisie.Jour(horloge.GetUtcNow())))
                return Erreur("Seule la personne qui a coché peut l'annuler, le jour même.");
            (await db.TachesEntretien.SingleAsync(t => t.Id == execution.TacheId, ct)).Annuler(execution);
            db.ExecutionsEntretien.Remove(execution);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        equipe.MapPost("/{id:guid}/panne", async (Guid id, [FromForm] string? description, [FromForm] bool? arretee, IFormFile? photo,
            ClaimsPrincipal moi, AounAutoDbContext db, IStockagePhotos stockage, AlerteMachines alerte, TimeProvider horloge, CancellationToken ct) =>
        {
            var machine = await db.Machines.AsNoTracking().SingleOrDefaultAsync(m => m.Id == id && m.Active, ct);
            if (machine is null)
                return Results.NotFound();
            if (await db.PannesMachines.AnyAsync(p => p.MachineId == id && p.RepareeLe == null, ct))
                return Results.Conflict(new { erreur = "Cette panne est déjà signalée." });
            var maintenant = horloge.GetUtcNow();
            var (fichier, contenu, refus) = await LireAsync(photo, id, false, maintenant, ct);
            if (refus is not null)
                return refus;
            PanneMachine panne;
            try
            {
                panne = PanneMachine.Signaler(id, description, arretee ?? true, fichier?.Id, moi.FindFirstValue("name"), maintenant);
            }
            catch (ArgumentException e)
            {
                return Erreur(e.Message);
            }
            db.PannesMachines.Add(panne);
            if (!await EnregistrerAsync(db, stockage, fichier, contenu, ct))
                return Results.Conflict(new { erreur = "Cette panne est déjà signalée." });
            var compte = CaisseEndpoints.IdDe(moi);
            var auteur = await db.Users.Where(u => u.Id == compte).Select(u => u.UserName).SingleOrDefaultAsync(ct);
            await alerte.PanneAsync(machine, panne, auteur, ct);
            return Results.Created($"/api/machines/{id}", new { panne.Id });
        }).DisableAntiforgery();

        equipe.MapPost("/pannes/{id:guid}/reparee", async (Guid id, SaisieReparation s, ClaimsPrincipal moi, AounAutoDbContext db,
            TimeProvider horloge, CancellationToken ct) =>
        {
            var panne = await db.PannesMachines.SingleOrDefaultAsync(p => p.Id == id, ct);
            if (panne is null)
                return Results.NotFound();
            try
            {
                panne.Reparer(s.Reparation, moi.FindFirstValue("name"), horloge.GetUtcNow());
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                return Erreur(e.Message);
            }
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        equipe.MapGet("/fichiers/{id:guid}", async (Guid id, AounAutoDbContext db, IStockagePhotos stockage, HttpContext http, CancellationToken ct) =>
        {
            var fichier = await db.FichiersMachines.AsNoTracking().SingleOrDefaultAsync(f => f.Id == id, ct);
            if (fichier is null || stockage.Ouvrir(fichier.Fichier) is not { } flux)
                return Results.NotFound();
            http.Response.Headers.CacheControl = "private, max-age=31536000, immutable"; // un fichier ne change jamais
            return Results.File(flux, fichier.TypeContenu);
        });

        // Les machines, leurs fiches et leurs fréquences : l'admin seulement.
        var admin = app.MapGroup("/api/admin/machines").RequireAuthorization("Admin")
            .RequireAuthorization(AccesModuleHandler.Politique(Modules.Machines)).WithTags("Machines");

        // Un même modèle peut être ajouté plusieurs fois (deux osmoseurs) : le deuxième devient « Osmoseur 2 ».
        admin.MapPost("", async (AjoutMachines a, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            var cles = a.Modeles ?? [];
            if (cles.Count > 20 || cles.Any(c => ModelesMachines.Tous.All(m => m.Cle != c)))
                return Erreur("Modèle de machine inconnu.");
            if (cles.Count == 0 && string.IsNullOrWhiteSpace(a.Nom))
                return Erreur("Choisissez une machine ou donnez-lui un nom.");
            var maintenant = horloge.GetUtcNow();
            var jour = HeureTunisie.Jour(maintenant);
            var noms = (await db.Machines.Select(m => m.Nom).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var ids = new List<Guid>();
            try
            {
                foreach (var modele in cles.Select(c => ModelesMachines.Tous.Single(m => m.Cle == c)))
                {
                    var machine = Ajouter(modele.Nom);
                    db.TachesEntretien.AddRange(modele.Taches.Select(t => TacheEntretien.Creer(machine.Id, t, jour, maintenant)));
                }
                if (!string.IsNullOrWhiteSpace(a.Nom))
                    Ajouter(a.Nom.Trim());
            }
            catch (ArgumentException e)
            {
                return Erreur(e.Message);
            }
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { ids });

            Machine Ajouter(string nom)
            {
                var libre = nom;
                for (var n = 2; !noms.Add(libre); n++)
                    libre = $"{nom} {n}";
                var machine = Machine.Creer(new SaisieMachine(libre, null, null, null, null, null, null, null, null, null, null, null), maintenant);
                db.Machines.Add(machine);
                ids.Add(machine.Id);
                return machine;
            }
        });

        admin.MapPut("/{id:guid}", async (Guid id, SaisieMachine s, AounAutoDbContext db, CancellationToken ct) =>
        {
            var machine = await db.Machines.SingleOrDefaultAsync(m => m.Id == id, ct);
            if (machine is null)
                return Results.NotFound();
            try
            {
                machine.Modifier(s);
            }
            catch (ArgumentException e)
            {
                return Erreur(e.Message);
            }
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        admin.MapPost("/{id:guid}/fichier", async (Guid id, bool notice, IFormFile? fichier, AounAutoDbContext db, IStockagePhotos stockage,
            TimeProvider horloge, CancellationToken ct) =>
        {
            var machine = await db.Machines.SingleOrDefaultAsync(m => m.Id == id, ct);
            if (machine is null)
                return Results.NotFound();
            var (nouveau, contenu, refus) = await LireAsync(fichier, id, notice, horloge.GetUtcNow(), ct);
            if (refus is not null)
                return refus;
            if (nouveau is null)
                return Erreur("Aucun fichier reçu.");
            var ancienId = notice ? machine.NoticeId : machine.PhotoId;
            if (notice)
                machine.NoticeId = nouveau.Id;
            else
                machine.PhotoId = nouveau.Id;
            var ancien = ancienId is null ? null : await db.FichiersMachines.SingleOrDefaultAsync(f => f.Id == ancienId, ct);
            if (ancien is not null)
                db.FichiersMachines.Remove(ancien);
            if (!await EnregistrerAsync(db, stockage, nouveau, contenu, ct))
                return Erreur("Le fichier n'a pas pu être enregistré.");
            if (ancien is not null)
                stockage.Supprimer(ancien.Fichier);
            return Results.NoContent();
        }).DisableAntiforgery().WithMetadata(new RequestSizeLimitAttribute(TailleNotice + 1024 * 1024));

        admin.MapPost("/{id:guid}/taches", async (Guid id, SaisieTacheEntretien s, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            if (!await db.Machines.AnyAsync(m => m.Id == id, ct))
                return Results.NotFound();
            var maintenant = horloge.GetUtcNow();
            try
            {
                db.TachesEntretien.Add(TacheEntretien.Creer(id, s, HeureTunisie.Jour(maintenant), maintenant));
            }
            catch (ArgumentException e)
            {
                return Erreur(e.Message);
            }
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        admin.MapPut("/taches/{id:guid}", async (Guid id, SaisieTacheEntretien s, AounAutoDbContext db, CancellationToken ct) =>
        {
            var tache = await db.TachesEntretien.SingleOrDefaultAsync(t => t.Id == id, ct);
            if (tache is null)
                return Results.NotFound();
            try
            {
                tache.Modifier(s);
            }
            catch (ArgumentException e)
            {
                return Erreur(e.Message);
            }
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        return app;
    }

    /// <summary>Pannes ouvertes et entretiens en retard : pour la page du matin et le tableau de bord de l'admin.</summary>
    internal static async Task<(List<(string Machine, PanneMachine Panne)> Pannes, int EnRetard, int HorsLimite)> ASuivreAsync(AounAutoDbContext db, DateOnly jour,
        CancellationToken ct)
    {
        var machines = await db.Machines.AsNoTracking().Where(m => m.Active).ToDictionaryAsync(m => m.Id, m => m.Nom, ct);
        var fermeture = (await db.Reglages.AsNoTracking().SingleAsync(ct)).JoursFermeture;
        var pannes = (await db.PannesMachines.AsNoTracking().Where(p => p.RepareeLe == null).OrderBy(p => p.SignaleeLe).ToListAsync(ct))
            .Where(p => machines.ContainsKey(p.MachineId)).Select(p => (machines[p.MachineId], p)).ToList();
        var taches = (await db.TachesEntretien.AsNoTracking().Where(t => t.Active).ToListAsync(ct)).Where(t => machines.ContainsKey(t.MachineId)).ToList();
        return (pannes, taches.Count(t => t.Etat(jour, fermeture) == EtatTache.EnRetard), (await HorsLimiteAsync(db, taches, machines, ct)).Count);
    }

    private static async Task<MachinesDto> ListeAsync(ClaimsPrincipal moi, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct)
    {
        var jour = HeureTunisie.Jour(horloge.GetUtcNow());
        var gere = moi.IsInRole(Roles.Admin);
        var fermeture = (await db.Reglages.AsNoTracking().SingleAsync(ct)).JoursFermeture;
        var machines = (await db.Machines.AsNoTracking().Where(m => gere || m.Active).OrderBy(m => m.CreeLe).ThenBy(m => m.Nom).ToListAsync(ct));
        var noms = machines.Where(m => m.Active).ToDictionary(m => m.Id, m => m.Nom);
        var actives = (await db.TachesEntretien.AsNoTracking().Where(t => t.Active).ToListAsync(ct)).Where(t => noms.ContainsKey(t.MachineId)).ToList();
        var taches = (await TachesAsync(db, actives, noms, fermeture, moi, jour, ct))
            .OrderByDescending(t => t.Etat).ThenBy(t => t.Echeance).ThenBy(t => t.Machine).ToList();
        var pannes = (await db.PannesMachines.AsNoTracking().Where(p => p.RepareeLe == null).OrderBy(p => p.SignaleeLe).ToListAsync(ct))
            .Where(p => noms.ContainsKey(p.MachineId)).Select(p => Panne(p, noms[p.MachineId])).ToList();
        return new MachinesDto(jour, fermeture.Contains(jour.DayOfWeek), gere, pannes, await HorsLimiteAsync(db, actives, noms, ct),
            taches.Where(t => t.Etat != EtatTache.AVenir || t.FaitePar is not null).ToList(),
            machines.Select(m =>
            {
                var siennes = taches.Where(t => t.MachineId == m.Id).ToList();
                return new MachineResumeDto(m.Id, m.Nom, m.Emplacement, m.PhotoId, m.Active, siennes.Count(t => t.Etat == EtatTache.AFaire),
                    siennes.Count(t => t.Etat == EtatTache.EnRetard), siennes.Count == 0 ? null : siennes.Min(t => t.Echeance));
            }).ToList(),
            gere ? ModelesMachines.Tous.Select(m => new ModeleMachineDto(m.Cle, m.Nom, m.Taches.Count)).ToList() : []);
    }

    private static async Task<IResult> FicheAsync(Guid id, ClaimsPrincipal moi, AounAutoDbContext db, VerificationDroits droits, TimeProvider horloge,
        CancellationToken ct)
    {
        var gere = moi.IsInRole(Roles.Admin);
        var m = await db.Machines.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && (gere || x.Active), ct);
        if (m is null)
            return Results.NotFound();
        var jour = HeureTunisie.Jour(horloge.GetUtcNow());
        var fermeture = (await db.Reglages.AsNoTracking().SingleAsync(ct)).JoursFermeture;
        var toutes = await db.TachesEntretien.AsNoTracking().Where(t => t.MachineId == id).ToListAsync(ct);
        var parId = toutes.ToDictionary(t => t.Id);
        var taches = await TachesAsync(db, toutes.Where(t => gere || t.Active).ToList(), new() { [id] = m.Nom }, fermeture, moi, jour, ct);
        var historique = await db.ExecutionsEntretien.AsNoTracking().Where(e => e.MachineId == id).OrderByDescending(e => e.Le).Take(30).ToListAsync(ct);
        var pannes = await db.PannesMachines.AsNoTracking().Where(p => p.MachineId == id).OrderByDescending(p => p.SignaleeLe).Take(20).ToListAsync(ct);

        CoutMachineDto? cout = null;
        if (await droits.AAsync(moi, Modules.AchatsTous))
        {
            var achats = await db.Achats.AsNoTracking().Where(a => a.MachineId == id && a.Statut != StatutAchat.Annule)
                .OrderByDescending(a => a.Date).Select(a => new AchatMachineDto(a.Id, a.Date,
                    db.Fournisseurs.Where(f => f.Id == a.FournisseurId).Select(f => f.Nom).FirstOrDefault(), a.TotalTtc)).ToListAsync(ct);
            var douzeMois = achats.Where(a => a.Date > jour.AddMonths(-12)).Sum(a => a.TotalTtc);
            cout = new CoutMachineDto(achats.Sum(a => a.TotalTtc), douzeMois, m.PrixAchat,
                m.PrixAchat is > 0 and var prix ? (int)Math.Round(100 * douzeMois / prix, MidpointRounding.AwayFromZero) : null, achats.Take(10).ToList());
        }

        return Results.Ok(new FicheMachineDto(m.Id, m.Nom, m.Emplacement, m.Marque, m.NumeroSerie, m.MiseEnServiceLe, m.GarantieJusquau,
            gere ? m.PrixAchat : null, m.Technicien1, m.Telephone1, m.Technicien2, m.Telephone2, m.Note, m.PhotoId, m.NoticeId, m.Active, gere,
            pannes.Where(p => p.RepareeLe is null).Select(p => Panne(p, m.Nom)).FirstOrDefault(),
            taches.OrderBy(t => t.Qui).ThenBy(t => t.Unite).ThenBy(t => t.Nombre).ThenBy(t => t.Libelle).ToList(),
            historique.Select(e => new ExecutionDto(e.Id, parId[e.TacheId].Libelle, e.Le, e.Par, e.Mesure, parId[e.TacheId].UniteMesure, e.HorsLimite,
                e.Note, e.PhotoId)).ToList(),
            pannes.Where(p => p.RepareeLe is not null).Select(p => Panne(p, m.Nom)).ToList(), cout));
    }

    private static async Task<List<TacheMachineDto>> TachesAsync(AounAutoDbContext db, List<TacheEntretien> taches, Dictionary<Guid, string> noms,
        IReadOnlyCollection<DayOfWeek> fermeture, ClaimsPrincipal moi, DateOnly jour, CancellationToken ct)
    {
        var ids = taches.Select(t => t.Id).ToList();
        var faites = await db.ExecutionsEntretien.AsNoTracking().Where(e => e.Jour == jour && ids.Contains(e.TacheId)).ToDictionaryAsync(e => e.TacheId, ct);
        var resultat = new List<TacheMachineDto>();
        foreach (var t in taches)
        {
            // Voitures lavées ou détaillées depuis le dernier passage (seulement pour les gestes comptés en voitures).
            var voitures = 0;
            if (t.ApresVoitures is not null)
            {
                var depuis = await db.ExecutionsEntretien.Where(e => e.TacheId == t.Id).MaxAsync(e => (DateTimeOffset?)e.Le, ct) ?? t.CreeLe;
                voitures = await db.Passages.CountAsync(p => p.RecueLe >= depuis && (p.Poste == TypePoste.Lavage || p.Poste == TypePoste.Detailing)
                    && (p.Etape == EtapePassage.Prete || p.Etape == EtapePassage.Payee), ct);
            }
            var faite = faites.GetValueOrDefault(t.Id);
            resultat.Add(new TacheMachineDto(t.Id, t.MachineId, noms[t.MachineId], t.Libelle, t.Consigne, t.FaitPar, t.Nombre, t.Unite, t.Moment, t.Mesure,
                t.UniteMesure, t.MesureMin, t.MesureMax, t.ApresVoitures, voitures, t.Echeance(fermeture), t.Etat(jour, fermeture, voitures), t.Active,
                faite?.Par, faite?.Id, faite is not null && PeutAnnuler(faite, moi, jour)));
        }
        return resultat;
    }

    private static async Task<List<MesureHorsLimiteDto>> HorsLimiteAsync(AounAutoDbContext db, List<TacheEntretien> taches, Dictionary<Guid, string> noms,
        CancellationToken ct)
    {
        var resultat = new List<MesureHorsLimiteDto>();
        foreach (var t in taches.Where(t => t.Mesure is not null && (t.MesureMin is not null || t.MesureMax is not null)))
            if (await db.ExecutionsEntretien.AsNoTracking().Where(e => e.TacheId == t.Id).OrderByDescending(e => e.Jour).FirstOrDefaultAsync(ct)
                is { HorsLimite: true, Mesure: { } valeur } e)
                resultat.Add(new MesureHorsLimiteDto(t.MachineId, noms[t.MachineId], t.Mesure!, valeur, t.UniteMesure, e.Jour));
        return resultat;
    }

    private static bool PeutAnnuler(ExecutionEntretien e, ClaimsPrincipal moi, DateOnly jour) =>
        e.Jour == jour && (moi.IsInRole(Roles.Admin) || e.ParId == CaisseEndpoints.IdDe(moi));

    private static PanneDto Panne(PanneMachine p, string machine) => new(p.Id, p.MachineId, machine, p.Description, p.Arretee, p.PhotoId, p.SignaleePar,
        p.SignaleeLe, p.Reparation, p.RepareePar, p.RepareeLe);

    /// <summary>Contrôle la photo (ou la notice PDF) sans l'enregistrer ; rien reçu = tout à null.</summary>
    private static async Task<(FichierMachine?, byte[], IResult?)> LireAsync(IFormFile? fichier, Guid machineId, bool notice, DateTimeOffset le,
        CancellationToken ct)
    {
        if (fichier is null || fichier.Length == 0)
            return (null, [], null);
        if (fichier.Length > (notice ? TailleNotice : TaillePhoto))
            return (null, [], Erreur(notice ? "Notice trop lourde (10 Mo au maximum)." : "Photo trop lourde (2 Mo au maximum)."));
        using var memoire = new MemoryStream((int)fichier.Length);
        await fichier.CopyToAsync(memoire, ct);
        var contenu = memoire.ToArray();
        if ((notice ? FormatJustificatif.Detecter(contenu) : FormatImage.Detecter(contenu)) is not var (type, extension))
            return (null, [], Erreur(notice ? "La notice doit être un PDF ou une photo." : "Ce fichier n'est pas une photo (JPEG, PNG ou WebP)."));
        return (new FichierMachine
        {
            Id = Guid.NewGuid(), MachineId = machineId, Fichier = $"machines/{le:yyyy-MM}/{Guid.NewGuid():N}.{extension}", TypeContenu = type, AjouteLe = le,
        }, contenu, null);
    }

    /// <summary>Enregistre le fichier puis la base ; faux si la base refuse un doublon (deux personnes en même temps).</summary>
    private static async Task<bool> EnregistrerAsync(AounAutoDbContext db, IStockagePhotos stockage, FichierMachine? fichier, byte[] contenu,
        CancellationToken ct)
    {
        if (fichier is not null)
        {
            await stockage.EnregistrerAsync(fichier.Fichier, new MemoryStream(contenu), ct);
            db.FichiersMachines.Add(fichier);
        }
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (Exception e)
        {
            if (fichier is not null)
                stockage.Supprimer(fichier.Fichier); // pas de fichier orphelin si la base refuse
            if (e is DbUpdateException { InnerException: Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation } })
                return false;
            throw;
        }
    }

    private static IResult Erreur(string message) => Results.BadRequest(new { erreur = message });
}
