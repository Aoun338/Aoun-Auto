using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using AounAuto.Api.Caisse;
using AounAuto.Api.Comptes;
using AounAuto.Domain.Achats;
using AounAuto.Domain.Caisse;
using AounAuto.Domain.Comptes;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using AounAuto.Infrastructure.WhatsApp;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Achats;

public sealed record SaisieDemandeRemboursement(decimal? Montant, string? Note);
public sealed record SaisieApprobation(decimal? Montant);
public sealed record SaisieMotif(string? Motif);
public sealed record SaisieReglement(decimal Montant, DateOnly? Jour, ModePaiement Mode, string? Note, bool ConfirmerEspeces = false);

public sealed record ReglementDto(Guid Id, TypeReglement Type, decimal Montant, DateOnly Jour, ModePaiement Mode, string? Note, string FaitPar,
    DateTimeOffset FaitLe, bool Annule, bool EstAnnulation, Guid? DepenseId);

public sealed record RemboursementDto(Guid Id, Guid AchatId, string Beneficiaire, decimal MontantDemande, decimal? MontantApprouve, decimal TotalVerse,
    decimal Reste, StatutRemboursement Statut, string? Note, string? MotifRefus, bool AutoApprouvee, string CreePar, DateTimeOffset CreeLe,
    DateTimeOffset? SoumiseLe, string? DecidePar, DateTimeOffset? DecideLe, List<ReglementDto> Versements);

public sealed record EcritureDto(string Objet, string Action, string? Details, string? Motif, string FaitPar, DateTimeOffset Le);

public sealed record SuiviAchatDto(decimal? ResteAPayer, List<ReglementDto> Paiements, RemboursementDto? Remboursement, int DemandesRefusees,
    bool PeutDemander, bool PeutApprouver, bool PeutPayer, List<EcritureDto> Historique);

public sealed record RemboursementResumeDto(Guid Id, Guid AchatId, DateOnly DateAchat, string? Fournisseur, string Beneficiaire,
    decimal MontantDemande, decimal? MontantApprouve, decimal TotalVerse, decimal Reste, StatutRemboursement Statut, DateTimeOffset? SoumiseLe);

public sealed record ListeRemboursementsDto(List<RemboursementResumeDto> Demandes, decimal AVerser, decimal EnAttente);

public sealed record FactureAPayerDto(Guid AchatId, DateOnly Date, string? Fournisseur, string? NumeroFacture, decimal TotalTtc, decimal DejaPaye,
    decimal Reste);

/// <summary>Journal financier : une ligne par action sur l'argent (achat, règlement, remboursement, stock). Écrit dans la même sauvegarde.</summary>
public static class JournalFinancier
{
    public static void Ecrire(AounAutoDbContext db, string objet, Guid objetId, Guid? achatId, string action, object? details, string? motif,
        Guid par, DateTimeOffset le) =>
        db.JournalFinancier.Add(new EcritureJournal
        {
            Id = Guid.NewGuid(), Objet = objet, ObjetId = objetId, AchatId = achatId, Action = action,
            Details = details is null ? null : JsonSerializer.Serialize(details),
            Motif = motif is null ? null : motif.Length > EcritureJournal.MotifMaximum ? motif[..EcritureJournal.MotifMaximum] : motif,
            FaitPar = par, Le = le,
        });
}

/// <summary>Alerte WhatsApp à l'admin quand une demande de remboursement arrive (sauf si c'est lui qui l'envoie).</summary>
public sealed class AlerteRemboursement(AounAutoDbContext db, IEnvoiWhatsApp envoi, IConfiguration configuration,
    ILogger<AlerteRemboursement> journal)
{
    /// <summary>Modèle Meta à faire valider (Utilité) : « {{1}} demande le remboursement de {{2}} DT ({{3}}). Ouvrez l'appli pour décider. »</summary>
    public const string Modele = "demande_remboursement";

    public async Task PrevenirAdminAsync(DemandeRemboursement demande, Achat achat, ClaimsPrincipal moi, CancellationToken ct)
    {
        if (moi.IsInRole(Roles.Admin))
            return;
        if (!NumeroTelephone.TryNormaliser(configuration["Comptes:TelephoneGerant"], out var admin))
        {
            journal.LogWarning("Comptes:TelephoneGerant manquant : demande de remboursement {Id} visible seulement dans l'appli", demande.Id);
            return;
        }
        var nom = moi.Identity?.Name ?? "L'équipe";
        var fournisseur = achat.FournisseurId is { } fid
            ? await db.Fournisseurs.AsNoTracking().Where(f => f.Id == fid).Select(f => f.Nom).SingleOrDefaultAsync(ct)
            : null;
        var resume = $"achat du {achat.Date.ToString("dd/MM", CultureInfo.InvariantCulture)}{(fournisseur is null ? "" : " chez " + fournisseur)}";
        try
        {
            await envoi.EnvoyerModeleAsync(admin, Modele, "fr",
                [nom, demande.MontantDemande.ToString("0.000", CultureInfo.InvariantCulture), resume], ct);
        }
        catch (ErreurWhatsApp e)
        {
            journal.LogError(e, "Alerte de remboursement {Id} non envoyée à l'admin ; la demande reste visible dans l'appli", demande.Id);
        }
    }
}

/// <summary>
/// Remboursements des achats payés de sa poche, paiements des factures fournisseurs « à payer », journal financier.
/// Rien ne s'efface : un versement se corrige par une annulation.
/// </summary>
public static class RemboursementsEndpoints
{
    public static IEndpointRouteBuilder MapRemboursements(this IEndpointRouteBuilder app)
    {
        var saisir = app.MapGroup("/api").RequireAuthorization(AccesModuleHandler.Politique(Modules.Achats)).WithTags("Remboursements");

        saisir.MapGet("/achats/{id:guid}/suivi", async (Guid id, AounAutoDbContext db, VerificationDroits droits, ClaimsPrincipal moi,
            CancellationToken ct) =>
        {
            var achat = await db.Achats.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, ct);
            if (achat is null || !await AchatsEndpoints.PeutVoirAsync(achat, droits, moi))
                return Results.NotFound();
            var reglements = await db.Reglements.AsNoTracking().Where(r => r.AchatId == id).OrderBy(r => r.FaitLe).ToListAsync(ct);
            var demandes = await db.DemandesRemboursement.AsNoTracking().Where(d => d.AchatId == id).OrderByDescending(d => d.CreeLe).ToListAsync(ct);
            var historique = await db.JournalFinancier.AsNoTracking().Where(e => e.AchatId == id).OrderBy(e => e.Le).ToListAsync(ct);
            var noms = await AchatsEndpoints.NomsAsync(db,
                reglements.Select(r => r.FaitPar).Concat(historique.Select(e => e.FaitPar))
                    .Concat(demandes.SelectMany(d => new[] { d.CreePar, d.DecidePar ?? Guid.Empty })), ct);
            var active = demandes.FirstOrDefault(d => d.Statut != StatutRemboursement.Refusee) ?? demandes.FirstOrDefault();
            var paiements = reglements.Where(r => r.Type == TypeReglement.PaiementFournisseur).ToList();
            decimal? resteAPayer = achat.PayePar == PayePar.Garage && achat.Statut != StatutAchat.Annule && (!achat.Paye || paiements.Count > 0)
                ? achat.TotalTtc - paiements.Sum(r => r.Montant)
                : null;
            return Results.Ok(new SuiviAchatDto(
                resteAPayer,
                paiements.Select(r => Dto(r, noms)).ToList(),
                active is null ? null : await DtoAsync(db, active, reglements, noms, ct),
                demandes.Count(d => d.Statut == StatutRemboursement.Refusee),
                achat.PayePar != PayePar.Garage && achat.Statut != StatutAchat.Annule && demandes.All(d => d.Statut == StatutRemboursement.Refusee),
                await droits.AAsync(moi, Modules.RemboursementsApprouver),
                await droits.AAsync(moi, Modules.FournisseursPayer),
                historique.Select(e => new EcritureDto(e.Objet, e.Action, e.Details, e.Motif, noms.GetValueOrDefault(e.FaitPar, "?"), e.Le)).ToList()));
        });

        saisir.MapGet("/remboursements", async (StatutRemboursement? statut, AounAutoDbContext db, VerificationDroits droits, ClaimsPrincipal moi,
            CancellationToken ct) =>
        {
            var requete = from d in db.DemandesRemboursement.AsNoTracking()
                          join a in db.Achats.AsNoTracking() on d.AchatId equals a.Id
                          select new { d, a };
            if (!await droits.AAsync(moi, Modules.AchatsTous) && !await droits.AAsync(moi, Modules.RemboursementsApprouver))
            {
                var moiId = CaisseEndpoints.IdDe(moi);
                requete = requete.Where(x => x.a.CreePar == moiId);
            }
            var toutes = await requete.OrderByDescending(x => x.d.SoumiseLe ?? x.d.CreeLe).Take(500).ToListAsync(ct);
            var idsFournisseurs = toutes.Where(x => x.a.FournisseurId != null).Select(x => x.a.FournisseurId!.Value).Distinct().ToList();
            var fournisseurs = await db.Fournisseurs.AsNoTracking().Where(f => idsFournisseurs.Contains(f.Id)).ToDictionaryAsync(f => f.Id, f => f.Nom, ct);
            var employes = await NomsEmployesAsync(db, toutes.Select(x => x.d.EmployeId), ct);
            var liste = toutes.Where(x => statut is null || x.d.Statut == statut).Select(x => new RemboursementResumeDto(x.d.Id, x.a.Id, x.a.Date,
                x.a.FournisseurId is { } fid ? fournisseurs.GetValueOrDefault(fid) : null, Beneficiaire(x.d.Beneficiaire, x.d.EmployeId, employes),
                x.d.MontantDemande, x.d.MontantApprouve, x.d.TotalVerse, x.d.Reste, x.d.Statut, x.d.SoumiseLe)).ToList();
            return Results.Ok(new ListeRemboursementsDto(liste,
                toutes.Where(x => x.d.Statut is StatutRemboursement.Approuvee or StatutRemboursement.PartiellementRemboursee).Sum(x => x.d.Reste),
                toutes.Where(x => x.d.Statut == StatutRemboursement.Soumise).Sum(x => x.d.MontantDemande)));
        });

        // Demande faite après coup (achat enregistré sans la case « Demander le remboursement », ou nouvelle demande après un refus).
        saisir.MapPost("/achats/{id:guid}/remboursement", async (Guid id, SaisieDemandeRemboursement s, AounAutoDbContext db, VerificationDroits droits,
            AlerteRemboursement alerte, TimeProvider horloge, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            var achat = await db.Achats.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, ct);
            if (achat is null || !await AchatsEndpoints.PeutVoirAsync(achat, droits, moi))
                return Results.NotFound();
            if (await db.DemandesRemboursement.AnyAsync(d => d.AchatId == id && d.Statut != StatutRemboursement.Refusee, ct))
                return Results.Conflict(new { erreur = "Une demande de remboursement est déjà en cours pour cet achat." });
            var maintenant = horloge.GetUtcNow();
            var par = CaisseEndpoints.IdDe(moi);
            DemandeRemboursement demande;
            try
            {
                demande = DemandeRemboursement.Creer(achat, s.Montant, s.Note, par, maintenant);
                demande.Soumettre(par, maintenant);
            }
            catch (ArgumentException e)
            {
                return Erreur(e.Message);
            }
            db.DemandesRemboursement.Add(demande);
            JournalFinancier.Ecrire(db, "Remboursement", demande.Id, id, "Demande envoyée", new { demande.MontantDemande }, s.Note, par, maintenant);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                return Results.Conflict(new { erreur = "Une demande de remboursement vient d'être envoyée pour cet achat." });
            }
            await alerte.PrevenirAdminAsync(demande, achat, moi, ct);
            return Results.Created($"/api/remboursements/{demande.Id}", new { demande.Id });
        });

        var approuver = app.MapGroup("/api/remboursements").RequireAuthorization(AccesModuleHandler.Politique(Modules.RemboursementsApprouver))
            .WithTags("Remboursements");

        approuver.MapPost("/{id:guid}/approuver", async (Guid id, SaisieApprobation s, AounAutoDbContext db, TimeProvider horloge, ClaimsPrincipal moi,
            CancellationToken ct) =>
        {
            var demande = await db.DemandesRemboursement.SingleOrDefaultAsync(d => d.Id == id, ct);
            if (demande is null)
                return Results.NotFound();
            var maintenant = horloge.GetUtcNow();
            var par = CaisseEndpoints.IdDe(moi);
            // Le propriétaire est le seul admin : il approuve ses propres remboursements, et le journal le dit.
            var auto = demande.Beneficiaire == PayePar.Proprietaire && moi.IsInRole(Roles.Admin);
            try
            {
                demande.Approuver(s.Montant, auto, par, maintenant);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                return Erreur(e.Message);
            }
            JournalFinancier.Ecrire(db, "Remboursement", demande.Id, demande.AchatId, auto ? "Approbation (auto-approuvée)" : "Approbation",
                new { demande.MontantDemande, demande.MontantApprouve }, null, par, maintenant);
            return await SauverAsync(db, ct);
        });

        approuver.MapPost("/{id:guid}/refuser", async (Guid id, SaisieMotif s, AounAutoDbContext db, TimeProvider horloge, ClaimsPrincipal moi,
            CancellationToken ct) =>
        {
            var demande = await db.DemandesRemboursement.SingleOrDefaultAsync(d => d.Id == id, ct);
            if (demande is null)
                return Results.NotFound();
            var maintenant = horloge.GetUtcNow();
            var par = CaisseEndpoints.IdDe(moi);
            try
            {
                demande.Refuser(s.Motif, par, maintenant);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                return Erreur(e.Message);
            }
            JournalFinancier.Ecrire(db, "Remboursement", demande.Id, demande.AchatId, "Refus", null, demande.MotifRefus, par, maintenant);
            return await SauverAsync(db, ct);
        });

        approuver.MapPost("/{id:guid}/versements", async (Guid id, SaisieReglement s, AounAutoDbContext db, TimeProvider horloge, ClaimsPrincipal moi,
            CancellationToken ct) =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var demande = await db.DemandesRemboursement.SingleOrDefaultAsync(d => d.Id == id, ct);
            if (demande is null)
                return Results.NotFound();
            var achat = await db.Achats.SingleAsync(a => a.Id == demande.AchatId, ct);
            try
            {
                demande.Verser(s.Montant);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                return Erreur(e.Message);
            }
            var resultat = await ReglerAsync(TypeReglement.Remboursement, achat, demande, s, db, horloge, moi, ct);
            if (resultat is not null)
                return resultat;
            var sauve = await SauverAsync(db, ct);
            await transaction.CommitAsync(ct);
            return sauve;
        });

        app.MapGet("/api/achats/a-payer", async (AounAutoDbContext db, CancellationToken ct) =>
        {
            var achats = await db.Achats.AsNoTracking()
                .Where(a => a.PayePar == PayePar.Garage && !a.Paye && a.Statut != StatutAchat.Annule).OrderBy(a => a.Date).ToListAsync(ct);
            var ids = achats.Select(a => a.Id).ToList();
            var payes = await db.Reglements.AsNoTracking().Where(r => ids.Contains(r.AchatId) && r.Type == TypeReglement.PaiementFournisseur)
                .GroupBy(r => r.AchatId).Select(g => new { g.Key, Total = g.Sum(r => r.Montant) }).ToDictionaryAsync(x => x.Key, x => x.Total, ct);
            var idsFournisseurs = achats.Where(a => a.FournisseurId != null).Select(a => a.FournisseurId!.Value).Distinct().ToList();
            var fournisseurs = await db.Fournisseurs.AsNoTracking().Where(f => idsFournisseurs.Contains(f.Id)).ToDictionaryAsync(f => f.Id, f => f.Nom, ct);
            return Results.Ok(achats.Select(a =>
            {
                var deja = payes.GetValueOrDefault(a.Id);
                return new FactureAPayerDto(a.Id, a.Date, a.FournisseurId is { } fid ? fournisseurs.GetValueOrDefault(fid) : null, a.NumeroFacture,
                    a.TotalTtc, deja, a.TotalTtc - deja);
            }).ToList());
        }).RequireAuthorization(AccesModuleHandler.Politique(Modules.FournisseursPayer)).WithTags("Remboursements");

        app.MapPost("/api/achats/{id:guid}/paiements", async (Guid id, SaisieReglement s, AounAutoDbContext db, TimeProvider horloge,
            ClaimsPrincipal moi, CancellationToken ct) =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            // Verrou sur l'achat : deux paiements en même temps ne dépassent pas le reste à payer.
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Achats\" WHERE \"Id\" = {id} FOR UPDATE", ct);
            var achat = await db.Achats.SingleOrDefaultAsync(a => a.Id == id, ct);
            if (achat is null)
                return Results.NotFound();
            if (achat.PayePar != PayePar.Garage)
                return Erreur("Cet achat a été payé de sa poche : il se règle par un remboursement.");
            if (achat.Statut == StatutAchat.Annule)
                return Erreur("Cet achat est annulé.");
            if (achat.Paye)
                return Erreur("Cette facture est déjà payée.");
            var deja = await db.Reglements.Where(r => r.AchatId == id && r.Type == TypeReglement.PaiementFournisseur).SumAsync(r => (decimal?)r.Montant, ct) ?? 0;
            var reste = achat.TotalTtc - deja;
            if (Arrondi.Dinars(s.Montant) > reste)
                return Erreur($"Il ne reste que {reste:0.000} DT à payer sur cette facture.");
            var resultat = await ReglerAsync(TypeReglement.PaiementFournisseur, achat, null, s, db, horloge, moi, ct);
            if (resultat is not null)
                return resultat;
            if (reste - Arrondi.Dinars(s.Montant) <= 0)
                achat.ChangerEtatPaiement(true);
            var sauve = await SauverAsync(db, ct);
            await transaction.CommitAsync(ct);
            return sauve;
        }).RequireAuthorization(AccesModuleHandler.Politique(Modules.FournisseursPayer)).WithTags("Remboursements");

        // Un règlement ne s'efface pas : il s'annule par un règlement inverse, avec un motif.
        app.MapPost("/api/reglements/{id:guid}/annuler", async (Guid id, SaisieMotif s, AounAutoDbContext db, VerificationDroits droits,
            TimeProvider horloge, ClaimsPrincipal moi, CancellationToken ct) =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var reglement = await db.Reglements.SingleOrDefaultAsync(r => r.Id == id, ct);
            if (reglement is null)
                return Results.NotFound();
            var module = reglement.Type == TypeReglement.Remboursement ? Modules.RemboursementsApprouver : Modules.FournisseursPayer;
            if (!await droits.AAsync(moi, module))
                return Results.Forbid();
            var maintenant = horloge.GetUtcNow();
            var par = CaisseEndpoints.IdDe(moi);
            Reglement annulation;
            try
            {
                annulation = reglement.Annuler(s.Motif, HeureTunisie.Jour(maintenant), par, maintenant);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                return Erreur(e.Message);
            }

            // L'argent revient dans le tiroir : la dépense du jour disparaît, aux mêmes conditions qu'une dépense de la caisse.
            if (reglement.DepenseId is { } depenseId && await db.Depenses.SingleOrDefaultAsync(d => d.Id == depenseId, ct) is { } depense)
            {
                var fermee = await db.CloturesCaisse.AnyAsync(c => c.Jour == depense.Jour, ct);
                if (!moi.IsInRole(Roles.Admin) && !LectureCaisse.ModifiableParComptoir(depense.Jour, fermee, maintenant))
                    return Erreur("Ce versement est compté dans la caisse d'un jour passé ou fermé : seul l'admin peut l'annuler.");
                db.Depenses.Remove(depense); // avec le reste : si l'annulation est refusée, la caisse ne bouge pas
            }

            if (reglement.DemandeRemboursementId is { } demandeId)
                (await db.DemandesRemboursement.SingleAsync(d => d.Id == demandeId, ct)).AnnulerVersement(reglement.Montant);
            else if (reglement.Type == TypeReglement.PaiementFournisseur)
                (await db.Achats.SingleAsync(a => a.Id == reglement.AchatId, ct)).ChangerEtatPaiement(false);
            db.Reglements.Add(annulation);
            JournalFinancier.Ecrire(db, "Reglement", reglement.Id, reglement.AchatId,
                reglement.Type == TypeReglement.Remboursement ? "Versement annulé" : "Paiement annulé", new { reglement.Montant }, annulation.Note, par,
                maintenant);
            var sauve = await SauverAsync(db, ct);
            await transaction.CommitAsync(ct);
            return sauve;
        }).RequireAuthorization(p => p.RequireAuthenticatedUser().AddRequirements(new CompteActifRequirement())).WithTags("Remboursements");

        return app;
    }

    /// <summary>Crée le règlement (et sa dépense de caisse s'il est payé en espèces de la caisse). null = tout va bien.</summary>
    private static async Task<IResult?> ReglerAsync(TypeReglement type, Achat achat, DemandeRemboursement? demande, SaisieReglement s,
        AounAutoDbContext db, TimeProvider horloge, ClaimsPrincipal moi, CancellationToken ct)
    {
        var maintenant = horloge.GetUtcNow();
        var aujourdhui = HeureTunisie.Jour(maintenant);
        var par = CaisseEndpoints.IdDe(moi);
        var jour = s.Jour ?? aujourdhui;
        if (jour > aujourdhui)
            return Erreur("La date ne peut pas être dans le futur.");
        if (jour < achat.Date)
            return Erreur("La date ne peut pas être avant celle de l'achat.");
        if (s.Mode is ModePaiement.EspecesCaisse or ModePaiement.EspecesHorsCaisse && s.Montant > Achat.SeuilEspeces && !s.ConfirmerEspeces)
            return Results.Conflict(new
            {
                erreur = $"Paiement en espèces de plus de {Achat.SeuilEspeces:0} DT : en Tunisie, il expose à une amende fiscale. Confirmez-vous ?",
                confirmation = "especes",
            });

        Reglement reglement;
        try
        {
            reglement = Reglement.Creer(type, achat.Id, demande?.Id, s.Montant, jour, s.Mode, s.Note, par, maintenant);
        }
        catch (ArgumentException e)
        {
            return Erreur(e.Message);
        }

        if (reglement.SortDeLaCaisse)
        {
            var fermee = await db.CloturesCaisse.AnyAsync(c => c.Jour == jour, ct);
            if (!moi.IsInRole(Roles.Admin) && !LectureCaisse.ModifiableParComptoir(jour, fermee, maintenant))
                return Erreur("Payé avec la caisse d'un jour passé ou fermé : seul l'admin peut l'enregistrer ainsi.");
            var colonne = await db.CategoriesProduit.AsNoTracking().Where(c => c.Id == achat.CategorieId).Select(c => c.ColonneCaisse)
                .SingleOrDefaultAsync(ct);
            var fournisseur = achat.FournisseurId is { } fid
                ? await db.Fournisseurs.AsNoTracking().Where(f => f.Id == fid).Select(f => f.Nom).SingleOrDefaultAsync(ct)
                : null;
            var libelle = (type == TypeReglement.Remboursement ? "Remboursement achat" : "Paiement facture")
                          + (fournisseur is null ? "" : " " + fournisseur) + (achat.NumeroFacture is { } n ? " n° " + n : "")
                          + $" du {achat.Date.ToString("dd/MM", CultureInfo.InvariantCulture)}";
            var depense = Depense.CreerPourReglement(jour, libelle, reglement.Montant, colonne, achat.Id, reglement.Id, par, maintenant);
            db.Depenses.Add(depense);
            reglement.LierDepense(depense.Id);
        }
        db.Reglements.Add(reglement);
        JournalFinancier.Ecrire(db, "Reglement", reglement.Id, achat.Id, type == TypeReglement.Remboursement ? "Versement" : "Paiement fournisseur",
            new { reglement.Montant, Mode = reglement.Mode.ToString(), Jour = reglement.Jour.ToString("yyyy-MM-dd"), Reste = demande?.Reste }, s.Note,
            par, maintenant);
        return null;
    }

    private static async Task<IResult> SauverAsync(AounAutoDbContext db, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Results.Conflict(new { erreur = "Quelqu'un vient de modifier ce remboursement : rechargez la page." });
        }
        catch (DbUpdateException)
        {
            return Results.Conflict(new { erreur = "Ce règlement vient déjà d'être annulé." });
        }
        return Results.NoContent();
    }

    private static async Task<RemboursementDto> DtoAsync(AounAutoDbContext db, DemandeRemboursement d, List<Reglement> reglements,
        Dictionary<Guid, string> noms, CancellationToken ct)
    {
        var employes = await NomsEmployesAsync(db, [d.EmployeId], ct);
        return new RemboursementDto(d.Id, d.AchatId, Beneficiaire(d.Beneficiaire, d.EmployeId, employes), d.MontantDemande, d.MontantApprouve,
            d.TotalVerse, d.Reste, d.Statut, d.Note, d.MotifRefus, d.AutoApprouvee, noms.GetValueOrDefault(d.CreePar, "?"), d.CreeLe, d.SoumiseLe,
            d.DecidePar is { } p ? noms.GetValueOrDefault(p, "?") : null, d.DecideLe,
            reglements.Where(r => r.DemandeRemboursementId == d.Id).Select(r => Dto(r, noms)).ToList());
    }

    private static ReglementDto Dto(Reglement r, Dictionary<Guid, string> noms) =>
        new(r.Id, r.Type, r.Montant, r.Jour, r.Mode, r.Note, noms.GetValueOrDefault(r.FaitPar, "?"), r.FaitLe, r.Annule, r.EstAnnulation, r.DepenseId);

    private static async Task<Dictionary<Guid, string>> NomsEmployesAsync(AounAutoDbContext db, IEnumerable<Guid?> ids, CancellationToken ct)
    {
        var liste = ids.Where(i => i is not null).Select(i => i!.Value).Distinct().ToList();
        return liste.Count == 0 ? [] : await db.Employes.AsNoTracking().Where(e => liste.Contains(e.Id)).ToDictionaryAsync(e => e.Id, e => e.Nom, ct);
    }

    private static string Beneficiaire(PayePar payePar, Guid? employeId, Dictionary<Guid, string> employes) =>
        payePar == PayePar.Proprietaire ? "Propriétaire" : employeId is { } e ? employes.GetValueOrDefault(e, "Employé") : "Employé";

    private static IResult Erreur(string message) => Results.BadRequest(new { erreur = message });
}
