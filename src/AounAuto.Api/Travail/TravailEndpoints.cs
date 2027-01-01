using System.Security.Claims;
using AounAuto.Api.Comptes;
using AounAuto.Api.Equipe;
using AounAuto.Domain.Atelier;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Qualite;
using AounAuto.Domain.RendezVous;
using AounAuto.Domain.Travail;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.Travail;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Travail;

public sealed record FicheTravailDto(Guid PassageId, string Immatriculation, string? Modele, string? Couleur, string Travaux, TypePoste Poste,
    EtapePassage Etape, bool PeutAgir, bool Commencee, StatutControle? Controle, string? RemarqueControle, List<DefautDto> Defauts,
    List<LigneTravailDto> Etapes, CompteRenduDto? CompteRendu, int? KilometrageReception, List<SignalementDto> Signalements,
    RappelReceptionDto? Reception, List<TravailPasseDto> Historique,
    bool ParBloc, List<string> SouventRepris, bool EstVidange, VidangeDto? Vidange, bool ControleParUnAutre = false);

public sealed record SaisieEtape(StatutLigne Statut, string? Note);

public sealed record SaisieBloc(string? Section);

public sealed record SaisieCompteRendu(int? Kilometrage, string? Constat, string? TravauxFaits, string? Pieces, string? AFairePlusTard,
    int? ProchainKilometrage, DateOnly? ProchaineDate, bool Confirmer = false);

public sealed record SaisieSignalement(TypeSignalement Type, string? Texte);

public sealed record SaisieReponse(string? Reponse);

public sealed record VehiculeTrouveDto(Guid Id, string Immatriculation, string? Modele, string? Client, int Passages, DateTimeOffset? DernierPassage);

public sealed record EtapeMethodeDto(int Id, int? ServiceId, TypePoste Poste, string Section, string Libelle, string? Consigne, bool Securite, int Ordre, bool Actif);

/// <summary>Une méthode : un service du catalogue, ou la méthode générale d'un poste (ServiceId null).</summary>
public sealed record MethodeDto(int? ServiceId, TypePoste Poste, string Nom, List<EtapeMethodeDto> Etapes);

public sealed record NouvelleEtape(int? ServiceId, TypePoste Poste, string? Section, string? Libelle, string? Consigne, bool Securite, int? Ordre);

public sealed record ModificationEtape(string? Section, string? Libelle, string? Consigne, bool Securite, int Ordre, bool Actif);

/// <summary>
/// Fiche de travail d'une voiture : le technicien coche chaque étape de la méthode, remplit le compte rendu en mécanique,
/// lit l'historique de la voiture et signale un blocage. L'admin écrit les méthodes.
/// </summary>
public static class TravailEndpoints
{
    /// <summary>Modèle Meta à faire valider (Utilité) : « Blocage à l'atelier, voiture {{1}} : {{2}}. Ouvrez l'appli pour répondre. »</summary>
    public const string ModeleSignalement = "blocage_atelier";

    public static IEndpointRouteBuilder MapTravail(this IEndpointRouteBuilder app)
    {
        var poste = app.MapGroup("/api/poste/voitures/{id:guid}").RequireAuthorization(AccesModuleHandler.Politique(Modules.Postes)).WithTags("Postes");

        poste.MapGet("/fiche", async (Guid id, ClaimsPrincipal moi, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            var droits = await PostesAutorises.LireAsync(moi, db, horloge, ct);
            var passage = await db.Passages.AsNoTracking().Include(p => p.Vehicule).SingleOrDefaultAsync(p => p.Id == id, ct);
            return passage is null || !droits.Postes.Contains(passage.Poste) ? Results.NotFound() : Results.Ok(await FicheAsync(passage, droits.PeutAgir, db, horloge.GetUtcNow(), ct));
        });

        poste.MapPut("/etapes/{ligneId:guid}", async (Guid id, Guid ligneId, SaisieEtape s, ClaimsPrincipal moi, AounAutoDbContext db,
            TimeProvider horloge, CancellationToken ct) =>
        {
            var (passage, erreur) = await OuvrirAsync(id, moi, db, horloge, ct);
            if (erreur is not null)
                return erreur;
            var ligne = await db.LignesTravail.SingleOrDefaultAsync(l => l.Id == ligneId && l.PassageId == id, ct);
            if (ligne is null)
                return Results.NotFound();
            var controle = await db.ControlesQualite.AsNoTracking().Where(c => c.PassageId == id).Select(c => (StatutControle?)c.Statut).SingleOrDefaultAsync(ct);
            if (controle is StatutControle.AControler or StatutControle.Valide)
                return Erreur("La voiture est au contrôle : ses étapes ne changent plus.");
            try
            {
                ligne.Cocher(s.Statut, s.Note, IdDe(moi), moi.FindFirstValue("name"), horloge.GetUtcNow());
            }
            catch (ArgumentException e)
            {
                return Erreur(e.Message);
            }
            if (passage!.Etape == EtapePassage.Recue)
                passage.Etape = EtapePassage.EnCours;
            await db.SaveChangesAsync(ct);
            return Results.Ok(FichesTravail.Dto(ligne));
        });

        // Un moment du travail confirmé d'un coup, à la pause. Les étapes de sécurité ont déjà été cochées une par une.
        poste.MapPut("/blocs", async (Guid id, SaisieBloc s, ClaimsPrincipal moi, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct) =>
        {
            var (passage, erreur) = await OuvrirAsync(id, moi, db, horloge, ct);
            if (erreur is not null)
                return erreur;
            if (!await ParBlocAsync(db, passage!, ct))
                return Erreur("Ces étapes se cochent une par une.");
            var controle = await db.ControlesQualite.AsNoTracking().Where(c => c.PassageId == id).Select(c => (StatutControle?)c.Statut).SingleOrDefaultAsync(ct);
            if (controle is StatutControle.AControler or StatutControle.Valide)
                return Erreur("La voiture est au contrôle : ses étapes ne changent plus.");
            var lignes = await db.LignesTravail.Where(l => l.PassageId == id && l.Section == s.Section && l.Statut == StatutLigne.AFaire).ToListAsync(ct);
            if (lignes.FirstOrDefault(l => l.Securite) is { } securite)
                return Erreur($"Cochez d'abord l'étape de sécurité « {securite.Libelle} ».");
            foreach (var ligne in lignes)
                ligne.Cocher(StatutLigne.Faite, null, IdDe(moi), moi.FindFirstValue("name"), horloge.GetUtcNow());
            if (passage!.Etape == EtapePassage.Recue)
                passage.Etape = EtapePassage.EnCours;
            await db.SaveChangesAsync(ct);
            return Results.Ok((await db.LignesTravail.AsNoTracking().Where(l => l.PassageId == id).OrderBy(l => l.Ordre).ToListAsync(ct)).Select(FichesTravail.Dto));
        });

        poste.MapPut("/compte-rendu", async (Guid id, SaisieCompteRendu s, ClaimsPrincipal moi, AounAutoDbContext db, TimeProvider horloge,
            CancellationToken ct) =>
        {
            var (passage, erreur) = await OuvrirAsync(id, moi, db, horloge, ct);
            if (erreur is not null)
                return erreur;
            if (passage!.Poste != TypePoste.Mecanique)
                return Erreur("Le compte rendu concerne les voitures de la mécanique.");
            var compteRendu = await db.ComptesRendusMecanique.SingleOrDefaultAsync(c => c.PassageId == id, ct);
            if (compteRendu is null)
                db.ComptesRendusMecanique.Add(compteRendu = CompteRenduMecanique.Creer(id));
            try
            {
                compteRendu.Remplir(s.Kilometrage, s.Constat, s.TravauxFaits, s.Pieces, s.AFairePlusTard, s.ProchainKilometrage, s.ProchaineDate,
                    moi.FindFirstValue("name"), horloge.GetUtcNow());
            }
            catch (ArgumentException e)
            {
                return Erreur(e.Message);
            }
            // Un compteur qui recule est presque toujours une faute de frappe : on demande de confirmer.
            var dernier = (await FichesTravail.HistoriqueAsync(db, passage.Vehicule.Immatriculation, ct))
                .Where(p => p.PassageId != id && p.RecueLe < passage.RecueLe).Max(p => p.Kilometrage);
            if (!s.Confirmer && dernier > s.Kilometrage)
                return Results.Conflict(new { erreur = $"Le dernier passage était à {dernier} km. Vérifiez le compteur, puis cochez « Le kilométrage est juste »." });
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                return Results.Conflict(new { erreur = "Le compte rendu vient d'être enregistré par quelqu'un d'autre : rouvrez la fiche." });
            }
            return Results.Ok(FichesTravail.Dto(compteRendu));
        });

        poste.MapPost("/signalements", async (Guid id, SaisieSignalement s, ClaimsPrincipal moi, AounAutoDbContext db, TimeProvider horloge,
            AlerteResponsables alerte, CancellationToken ct) =>
        {
            var (passage, erreur) = await OuvrirAsync(id, moi, db, horloge, ct);
            if (erreur is not null)
                return erreur;
            Signalement signalement;
            try
            {
                signalement = Signalement.Creer(id, s.Type, s.Texte, moi.FindFirstValue("name"), horloge.GetUtcNow());
            }
            catch (ArgumentException e)
            {
                return Erreur(e.Message);
            }
            db.Signalements.Add(signalement);
            await db.SaveChangesAsync(ct);
            // Un paramètre de modèle WhatsApp n'accepte pas de retour à la ligne.
            var texte = $"{Signalement.Libelle(signalement.Type)}, {string.Join(' ', signalement.Texte.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))}";
            await alerte.EnvoyerAsync(ModeleSignalement, [passage!.Vehicule.Immatriculation, texte], ct);
            return Results.Created($"/api/gerant/signalements/{signalement.Id}", FichesTravail.Dto(signalement));
        });

        var atelier = app.MapGroup("/api/gerant").RequireAuthorization(AccesModuleHandler.Politique(Modules.Atelier)).WithTags("Atelier");

        atelier.MapPost("/signalements/{id:guid}/reponse", async (Guid id, SaisieReponse s, ClaimsPrincipal moi, AounAutoDbContext db,
            TimeProvider horloge, CancellationToken ct) =>
        {
            var signalement = await db.Signalements.SingleOrDefaultAsync(x => x.Id == id, ct);
            if (signalement is null)
                return Results.NotFound();
            try
            {
                signalement.Repondre(s.Reponse, moi.FindFirstValue("name"), horloge.GetUtcNow());
            }
            catch (ArgumentException e)
            {
                return Erreur(e.Message);
            }
            catch (InvalidOperationException e)
            {
                return Results.Conflict(new { erreur = e.Message });
            }
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        // Retrouver une voiture qui n'est plus au garage, par sa plaque, son modèle ou son client.
        atelier.MapGet("/vehicules", async (string? recherche, AounAutoDbContext db, CancellationToken ct) =>
        {
            var texte = (recherche ?? "").Trim().ToLowerInvariant();
            var plaque = texte.Replace(" ", "");
            return await db.Vehicules.AsNoTracking()
                .Where(v => texte == "" || v.Immatriculation.ToLower().Replace(" ", "").Contains(plaque)
                    || (v.Modele != null && v.Modele.ToLower().Contains(texte)) || (v.Client.Nom != null && v.Client.Nom.ToLower().Contains(texte))
                    || v.Client.Telephone.Contains(plaque))
                .Select(v => new { Vehicule = v, v.Client.Nom, Passages = db.Passages.Count(p => p.VehiculeId == v.Id),
                    Dernier = db.Passages.Where(p => p.VehiculeId == v.Id).Max(p => (DateTimeOffset?)p.RecueLe) })
                .Where(v => v.Passages > 0).OrderByDescending(v => v.Dernier).Take(30)
                .Select(v => new VehiculeTrouveDto(v.Vehicule.Id, v.Vehicule.Immatriculation, v.Vehicule.Modele, v.Nom, v.Passages, v.Dernier)).ToListAsync(ct);
        });

        var admin = app.MapGroup("/api/admin/etapes").RequireAuthorization("Admin").WithTags("Méthodes de travail");

        admin.MapGet("", async (AounAutoDbContext db, CancellationToken ct) =>
        {
            var etapes = (await db.EtapesTravail.AsNoTracking().OrderBy(e => e.Ordre).ThenBy(e => e.Id).ToListAsync(ct))
                .Select(e => new EtapeMethodeDto(e.Id, e.ServiceId, e.Poste, e.Section, e.Libelle, e.Consigne, e.Securite, e.Ordre, e.Actif)).ToList();
            var services = await db.Services.AsNoTracking().OrderBy(s => s.Categorie).ThenBy(s => s.Ordre).ToListAsync(ct);
            return services.OrderBy(s => (int)s.Categorie).ThenBy(s => s.Ordre)
                .Select(s => new MethodeDto(s.Id, Postes.Pour(s.Categorie), s.Nom, etapes.Where(e => e.ServiceId == s.Id).ToList()))
                .Concat(new[] { TypePoste.Lavage, TypePoste.Detailing, TypePoste.Mecanique }
                    .Select(p => new MethodeDto(null, p, "Méthode générale", etapes.Where(e => e.ServiceId is null && e.Poste == p).ToList())))
                .ToList();
        });

        admin.MapPost("", async (NouvelleEtape n, AounAutoDbContext db, CancellationToken ct) =>
        {
            var posteEtape = n.Poste;
            if (n.ServiceId is { } sid)
            {
                if (await db.Services.AsNoTracking().SingleOrDefaultAsync(s => s.Id == sid, ct) is not { } service)
                    return Erreur("Ce service n'existe pas.");
                posteEtape = Postes.Pour(service.Categorie);
            }
            var ordre = n.Ordre ?? (await db.EtapesTravail.Where(e => e.ServiceId == n.ServiceId && e.Poste == posteEtape).MaxAsync(e => (int?)e.Ordre, ct) ?? 0) + 10;
            try
            {
                var etape = EtapeTravail.Creer(n.ServiceId, posteEtape, n.Section, n.Libelle, n.Consigne, n.Securite, ordre);
                db.EtapesTravail.Add(etape);
                await db.SaveChangesAsync(ct);
                return Results.Created($"/api/admin/etapes/{etape.Id}", new { etape.Id });
            }
            catch (ArgumentException e)
            {
                return Erreur(e.Message);
            }
        });

        admin.MapPut("/{id:int}", async (int id, ModificationEtape m, AounAutoDbContext db, CancellationToken ct) =>
        {
            if (await db.EtapesTravail.SingleOrDefaultAsync(e => e.Id == id, ct) is not { } etape)
                return Results.NotFound();
            try
            {
                etape.Modifier(m.Section, m.Libelle, m.Consigne, m.Securite, m.Ordre, m.Actif);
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

    internal static async Task<FicheTravailDto> FicheAsync(Passage p, bool peutAgir, AounAutoDbContext db, DateTimeOffset maintenant, CancellationToken ct)
    {
        var historique = await FichesTravail.HistoriqueAsync(db, p.Vehicule.Immatriculation, ct);
        var actuel = historique.Single(h => h.PassageId == p.Id);
        // Pas encore commencée : on montre la méthode, sans rien pouvoir cocher.
        var etapes = actuel.Etapes.Count > 0 ? actuel.Etapes
            : (await FichesTravail.MethodeAsync(db, p, ct)).Select(e => new LigneTravailDto(Guid.Empty, e.Section, e.Libelle, e.Consigne, e.Securite,
                StatutLigne.AFaire, null, null, null)).ToList();
        var controle = await db.ControlesQualite.AsNoTracking().SingleOrDefaultAsync(c => c.PassageId == p.Id, ct);
        var retouche = controle?.Statut == StatutControle.ARetoucher;
        var reception = await db.Inspections.AsNoTracking().Where(i => i.PassageId == p.Id)
            .Select(i => new RappelReceptionDto(i.Kilometrage, i.Carburant, i.ObjetsLaisses, i.Degats.Count, i.Photos.Count)).SingleOrDefaultAsync(ct);
        // Ce que le contrôle renvoie souvent à ce poste : le rappel utile juste avant l'envoi.
        var depuis = maintenant.AddDays(-60);
        var souvent = await db.DefautsReleves.AsNoTracking().Where(d => d.Poste == p.Poste && d.Le >= depuis).GroupBy(d => d.Libelle)
            .Where(g => g.Count() >= 2).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Take(3).Select(g => g.Key).ToListAsync(ct);
        return new FicheTravailDto(p.Id, p.Vehicule.Immatriculation, p.Vehicule.Modele, p.Vehicule.Couleur, p.Travaux, p.Poste, p.Etape,
            peutAgir && p.Etape is EtapePassage.Recue or EtapePassage.EnCours,
            actuel.Etapes.Count > 0 || (etapes.Count == 0 && p.Etape != EtapePassage.Recue), controle?.Statut, retouche ? controle!.Remarque : null,
            retouche ? controle!.Defauts.Select(d => new DefautDto(d.Section, d.Libelle, d.Note)).ToList() : [],
            etapes, actuel.CompteRendu, reception?.Kilometrage, actuel.Signalements, reception,
            historique.Where(h => h.PassageId != p.Id && h.RecueLe <= p.RecueLe).ToList(), await ParBlocAsync(db, p, ct), souvent,
            await FichesTravail.EstVidangeAsync(db, p, ct), await VidangeEndpoints.LireAsync(db, p.Id, ct),
            await db.Reglages.Select(r => r.VidangeControleeParUnAutre).SingleAsync(ct));
    }

    private static async Task<bool> ParBlocAsync(AounAutoDbContext db, Passage p, CancellationToken ct) =>
        p.Poste != TypePoste.Mecanique && await db.Reglages.Select(r => r.ValiderParBloc).SingleAsync(ct);

    /// <summary>Voiture du poste de la personne, encore à l'atelier, qu'elle a le droit de faire avancer.</summary>
    internal static async Task<(Passage?, IResult?)> OuvrirAsync(Guid id, ClaimsPrincipal moi, AounAutoDbContext db, TimeProvider horloge, CancellationToken ct)
    {
        var droits = await PostesAutorises.LireAsync(moi, db, horloge, ct);
        if (!droits.PeutAgir)
            return (null, Results.Forbid());
        var passage = await db.Passages.Include(p => p.Vehicule).SingleOrDefaultAsync(p => p.Id == id, ct);
        if (passage is null || !droits.Postes.Contains(passage.Poste))
            return (null, Results.NotFound());
        return passage.Etape is EtapePassage.Recue or EtapePassage.EnCours ? (passage, null) : (null, Erreur("Cette voiture n'est plus à l'atelier."));
    }

    internal static Guid IdDe(ClaimsPrincipal moi) => Guid.Parse(moi.FindFirstValue("sub")!);

    internal static IResult Erreur(string message) => Results.BadRequest(new { erreur = message });
}
