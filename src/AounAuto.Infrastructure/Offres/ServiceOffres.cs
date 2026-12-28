using AounAuto.Domain.Atelier;
using AounAuto.Domain.Garage;
using AounAuto.Domain.Offres;
using AounAuto.Domain.Reglages;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AounAuto.Infrastructure.Offres;

/// <summary>Un avantage qu'un client peut utiliser. Ref : « bon:{id} » (bon individuel) ou « offre:{id} » (premier passage, campagne).</summary>
public sealed record AvantageDto(string Ref, int OffreId, string Nom, TypeCadeau Cadeau, decimal? Pourcentage, TypePoste? Poste,
    DateTimeOffset? ExpireLe);

/// <param name="Complete">Plus de place dans l'offre et le client n'y est pas entré.</param>
public sealed record CarteDto(int OffreId, string Nom, int Tampons, int Sur, bool Inscrit, bool Complete);

public enum ResultatUtilisation
{
    Ok,
    DejaUnAvantage,
    NonApplicable,
    Introuvable,
}

/// <summary>Crée, retire et utilise les bons des offres. Les offres se cumulent ; un passage payé 0 DT ne compte jamais.</summary>
public sealed class ServiceOffres(AounAutoDbContext db, TimeProvider horloge)
{
    /// <summary>À appeler quand un passage vient de passer à « payée » : inscrit le client et crée les bons gagnés.</summary>
    public async Task AttribuerApresPaiementAsync(Guid passageId, CancellationToken ct)
    {
        if (!await db.ModuleActifAsync(ModulesGarage.Offres, ct))
            return; // module « Offres et fidélité » éteint pour ce garage
        var passage = await db.Passages.AsNoTracking().SingleOrDefaultAsync(p => p.Id == passageId && p.Etape == EtapePassage.Payee, ct);
        if (passage is not { MontantTtc: > 0, PayeeLe: { } payeeLe })
            return;
        var maintenant = horloge.GetUtcNow();
        var paye = new PassageCompte(passage.Id, passage.Poste, passage.MontantTtc.Value, payeeLe);
        var offres = (await db.Offres.AsNoTracking()
                .Where(o => o.Etat == EtatOffre.Active && o.PosteDeclencheur == passage.Poste
                    && (o.Declencheur == TypeDeclencheur.CumulPassages || o.Declencheur == TypeDeclencheur.ApresPassage))
                .ToListAsync(ct))
            .Where(o => o.EstEnCours(maintenant));

        foreach (var offre in offres)
        {
            var participation = await db.Participations.AsNoTracking()
                .SingleOrDefaultAsync(p => p.OffreId == offre.Id && p.ClientId == passage.ClientId, ct);
            var participants = await db.Participations.CountAsync(p => p.OffreId == offre.Id, ct);
            if (!ReglesOffres.PeutEntrer(offre, participants, participation is not null))
                continue;

            var avant = 0;
            if (participation is not null)
                avant = await db.Passages.CountAsync(p => p.ClientId == passage.ClientId && p.Id != passage.Id
                    && p.Etape == EtapePassage.Payee && p.Poste == offre.PosteDeclencheur && p.MontantTtc > 0
                    && p.PayeeLe >= participation.InscritLe && p.PayeeLe <= payeeLe, ct);
            else
                db.Participations.Add(new Participation { OffreId = offre.Id, ClientId = passage.ClientId, InscritLe = payeeLe });

            var bonsExistants = offre.Declencheur == TypeDeclencheur.CumulPassages
                ? await db.Bons.CountAsync(b => b.ClientId == passage.ClientId && b.OffreId == offre.Id && b.PassageOrigineId != null, ct)
                : await db.Bons.CountAsync(b => b.OffreId == offre.Id && b.PassageOrigineId == passage.Id, ct);
            var nombre = ReglesOffres.BonsACreer(offre, paye, avant, peutEntrer: true, maintenant, bonsExistants);
            for (var i = 0; i < nombre; i++)
                db.Bons.Add(NouveauBon(offre, passage.ClientId, maintenant, passage.Id));
        }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Paiement annulé ou corrigé : retire les bons non utilisés nés de ce passage. Vrai si un bon déjà utilisé reste.</summary>
    public async Task<bool> RetirerBonsNesDuPassageAsync(Guid passageId, CancellationToken ct)
    {
        await db.Bons.Where(b => b.PassageOrigineId == passageId && b.UtiliseLe == null).ExecuteDeleteAsync(ct);
        return await db.Bons.AnyAsync(b => b.PassageOrigineId == passageId, ct);
    }

    /// <summary>Correction d'une voiture payée (poste ou montant) : comme annuler puis payer de nouveau.</summary>
    public async Task ReevaluerAsync(Guid passageId, CancellationToken ct)
    {
        await RetirerBonsNesDuPassageAsync(passageId, ct);
        await AttribuerApresPaiementAsync(passageId, ct);
    }

    /// <summary>Cartes de fidélité (offres « tous les N passages ») en cours, avec les tampons du client.</summary>
    public async Task<List<CarteDto>> CartesAsync(Guid clientId, CancellationToken ct)
    {
        if (!await db.ModuleActifAsync(ModulesGarage.Offres, ct))
            return [];
        var maintenant = horloge.GetUtcNow();
        var cartes = (await db.Offres.AsNoTracking().Where(o => o.Etat == EtatOffre.Active && o.Declencheur == TypeDeclencheur.CumulPassages)
            .OrderBy(o => o.Id).ToListAsync(ct)).Where(o => o.EstEnCours(maintenant));
        var resultat = new List<CarteDto>();
        foreach (var carte in cartes)
        {
            var participation = await db.Participations.AsNoTracking()
                .SingleOrDefaultAsync(p => p.OffreId == carte.Id && p.ClientId == clientId, ct);
            var tampons = 0;
            if (participation is not null)
            {
                var passages = await db.Passages.AsNoTracking()
                    .Where(p => p.ClientId == clientId && p.Etape == EtapePassage.Payee && p.PayeeLe >= participation.InscritLe)
                    .Select(p => new PassageCompte(p.Id, p.Poste, p.MontantTtc ?? 0m, p.PayeeLe!.Value)).ToListAsync(ct);
                var bons = await db.Bons.CountAsync(b => b.ClientId == clientId && b.OffreId == carte.Id && b.PassageOrigineId != null, ct);
                tampons = ReglesOffres.Tampons(carte, passages, bons);
            }
            var participants = await db.Participations.CountAsync(p => p.OffreId == carte.Id, ct);
            resultat.Add(new CarteDto(carte.Id, carte.Nom, tampons, carte.NombrePassages ?? 0, participation is not null,
                participation is null && !ReglesOffres.PeutEntrer(carte, participants, false)));
        }
        return resultat;
    }

    /// <summary>Avantages disponibles du client, pour un poste donné ou tous.</summary>
    public async Task<List<AvantageDto>> AvantagesAsync(Guid clientId, TypePoste? poste, CancellationToken ct)
    {
        if (!await db.ModuleActifAsync(ModulesGarage.Offres, ct))
            return [];
        var maintenant = horloge.GetUtcNow();
        var bons = (await db.Bons.AsNoTracking().Include(b => b.Offre)
                .Where(b => b.ClientId == clientId && b.UtiliseLe == null).ToListAsync(ct))
            .Where(b => b.EstDisponible(maintenant) && b.Offre.Etat != EtatOffre.Terminee)
            .Select(b => new AvantageDto($"bon:{b.Id}", b.OffreId, b.Offre.Nom, b.Offre.Cadeau, b.Offre.Pourcentage, b.Offre.PosteCadeau, b.ExpireLe));

        var dejaUtilisees = await db.Bons.Where(b => b.ClientId == clientId && b.UtiliseLe != null).Select(b => b.OffreId).Distinct().ToListAsync(ct);
        var postesPayes = await db.Passages.Where(p => p.ClientId == clientId && p.Etape == EtapePassage.Payee)
            .Select(p => p.Poste).Distinct().ToListAsync(ct);
        var ouvertes = (await db.Offres.AsNoTracking()
                .Where(o => o.Etat == EtatOffre.Active
                    && (o.Declencheur == TypeDeclencheur.Campagne || o.Declencheur == TypeDeclencheur.PremierPassage)
                    && !dejaUtilisees.Contains(o.Id))
                .ToListAsync(ct))
            .Where(o => o.EstEnCours(maintenant))
            .Where(o => o.Declencheur == TypeDeclencheur.Campagne || !postesPayes.Contains(o.PosteDeclencheur!.Value))
            .Select(o => new AvantageDto($"offre:{o.Id}", o.Id, o.Nom, o.Cadeau, o.Pourcentage, o.PosteCadeau, o.FinLe));

        return bons.Concat(ouvertes)
            .Where(a => poste is null || a.Poste is null || a.Poste == poste)
            .OrderBy(a => a.ExpireLe ?? DateTimeOffset.MaxValue).ThenBy(a => a.Nom)
            .ToList();
    }

    /// <summary>Utilise un avantage sur une voiture reçue ou en cours dont le montant est connu. Un seul avantage par passage.</summary>
    public async Task<ResultatUtilisation> UtiliserAsync(Guid passageId, string reference, CancellationToken ct)
    {
        var passage = await db.Passages.AsNoTracking().SingleOrDefaultAsync(p => p.Id == passageId, ct);
        if (passage is null)
            return ResultatUtilisation.Introuvable;
        if (passage.BonId is not null)
            return ResultatUtilisation.DejaUnAvantage;
        if (passage.Etape is not (EtapePassage.Recue or EtapePassage.EnCours))
            return ResultatUtilisation.NonApplicable;
        // Sans prix connu, la remise est calculée quand le comptoir saisit le prix normal à « prête ».
        var montantAvant = passage.MontantTtc;
        var avantage = (await AvantagesAsync(passage.ClientId, passage.Poste, ct)).SingleOrDefault(a => a.Ref == reference);
        if (avantage is null)
            return ResultatUtilisation.NonApplicable;

        var maintenant = horloge.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        Guid bonId;
        if (reference.StartsWith("bon:", StringComparison.Ordinal))
        {
            bonId = Guid.Parse(reference["bon:".Length..]);
            int pris;
            try
            {
                pris = await db.Bons.Where(b => b.Id == bonId && b.UtiliseLe == null)
                    .ExecuteUpdateAsync(b => b.SetProperty(x => x.UtiliseLe, maintenant).SetProperty(x => x.PassageUtiliseId, passageId), ct);
            }
            catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                return ResultatUtilisation.DejaUnAvantage; // un autre bon vient d'être posé sur ce passage (index unique)
            }
            if (pris == 0)
                return ResultatUtilisation.DejaUnAvantage;
        }
        else
        {
            // Premier passage ou campagne : un bon de trace, déjà utilisé, empêche une seconde utilisation.
            var trace = new Bon
            {
                OffreId = avantage.OffreId, ClientId = passage.ClientId, CreeLe = maintenant, UtiliseLe = maintenant, PassageUtiliseId = passageId,
            };
            db.Bons.Add(trace);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                db.ChangeTracker.Clear();
                return ResultatUtilisation.DejaUnAvantage; // un autre avantage vient d'être posé sur ce passage
            }
            bonId = trace.Id;
        }

        decimal? montant = montantAvant is { } avant ? ReglesOffres.MontantApres(avantage.Cadeau, avantage.Pourcentage, avant) : null;
        var pose = await db.Passages
            .Where(p => p.Id == passageId && p.BonId == null && (p.Etape == EtapePassage.Recue || p.Etape == EtapePassage.EnCours))
            .ExecuteUpdateAsync(p => p
                .SetProperty(x => x.BonId, bonId)
                .SetProperty(x => x.MontantAvantRemise, montantAvant)
                .SetProperty(x => x.MontantTtc, montant), ct);
        if (pose == 0)
            return ResultatUtilisation.DejaUnAvantage; // la transaction non validée annule la prise du bon
        await transaction.CommitAsync(ct);
        return ResultatUtilisation.Ok;
    }

    /// <summary>Retire l'avantage d'une voiture pas encore annoncée « prête ». Faux si rien à retirer ou trop tard.</summary>
    public async Task<bool> RetirerAsync(Guid passageId, CancellationToken ct)
    {
        var passage = await db.Passages.AsNoTracking().SingleOrDefaultAsync(p => p.Id == passageId, ct);
        if (passage is not { BonId: { } bonId } || passage.Etape is not (EtapePassage.Recue or EtapePassage.EnCours))
            return false;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var libere = await db.Passages
            .Where(p => p.Id == passageId && p.BonId == bonId && (p.Etape == EtapePassage.Recue || p.Etape == EtapePassage.EnCours))
            .ExecuteUpdateAsync(p => p
                .SetProperty(x => x.BonId, (Guid?)null)
                .SetProperty(x => x.MontantAvantRemise, (decimal?)null)
                .SetProperty(x => x.MontantTtc, passage.MontantAvantRemise), ct);
        if (libere == 0)
            return false;
        var bon = await db.Bons.Include(b => b.Offre).SingleAsync(b => b.Id == bonId, ct);
        if (bon.Offre.Declencheur is TypeDeclencheur.Campagne or TypeDeclencheur.PremierPassage)
            db.Bons.Remove(bon); // bon de trace : l'avantage redevient disponible
        else
            (bon.UtiliseLe, bon.PassageUtiliseId) = (null, null);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    /// <summary>Nouveau montant (avant remise) d'une voiture qui porte un avantage : la remise est recalculée.</summary>
    public async Task<decimal> MontantApresAvantageAsync(Guid bonId, decimal montantAvant, CancellationToken ct)
    {
        var offre = await db.Bons.Where(b => b.Id == bonId).Select(b => b.Offre).SingleAsync(ct);
        return ReglesOffres.MontantApres(offre.Cadeau, offre.Pourcentage, montantAvant);
    }

    public Task<Offre?> OffreDuBonAsync(Guid bonId, CancellationToken ct) =>
        db.Bons.AsNoTracking().Where(b => b.Id == bonId).Select(b => b.Offre).SingleOrDefaultAsync(ct);

    /// <summary>
    /// Bon d'anniversaire de l'année en cours si le client est dans son mois de naissance (heure de Tunis) et que l'offre est en cours.
    /// Un seul par an (index unique). Vrai si un bon a été créé.
    /// </summary>
    public async Task<bool> CreerBonAnniversaireAsync(Guid clientId, CancellationToken ct)
    {
        if (!await db.ModuleActifAsync(ModulesGarage.Offres, ct))
            return false;
        var maintenant = horloge.GetUtcNow();
        var naissance = await db.Clients.Where(c => c.Id == clientId).Select(c => c.DateNaissance).SingleOrDefaultAsync(ct);
        var aujourdhui = Domain.RendezVous.HeureTunisie.Jour(maintenant);
        if (naissance is not { } date || date.Month != aujourdhui.Month)
            return false;
        var offre = (await db.Offres.AsNoTracking().Where(o => o.Etat == EtatOffre.Active && o.Declencheur == TypeDeclencheur.Anniversaire)
            .OrderBy(o => o.Id).ToListAsync(ct)).FirstOrDefault(o => o.EstEnCours(maintenant));
        if (offre is null || await db.Bons.AnyAsync(b => b.OffreId == offre.Id && b.ClientId == clientId && b.AnneeAnniversaire == aujourdhui.Year, ct))
            return false;
        var (_, fin) = ReglesOffres.MoisAnniversaire(date, aujourdhui.Year);
        db.Bons.Add(new Bon { OffreId = offre.Id, ClientId = clientId, CreeLe = maintenant, ExpireLe = fin.ToUniversalTime(), AnneeAnniversaire = aujourdhui.Year });
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear(); // créé au même moment par la tâche du matin
            return false;
        }
    }

    private static Bon NouveauBon(Offre offre, Guid clientId, DateTimeOffset maintenant, Guid? passageOrigine) => new()
    {
        OffreId = offre.Id, ClientId = clientId, CreeLe = maintenant, PassageOrigineId = passageOrigine,
        ExpireLe = offre.ValiditeJours is { } jours ? maintenant.AddDays(jours) : null,
    };
}
