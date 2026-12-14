using AounAuto.Domain.Atelier;
using AounAuto.Domain.Caisse;
using AounAuto.Domain.Garage;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Caisse;

/// <param name="Avantage">Nom de l'offre utilisée sur ce passage ; <paramref name="MontantAvantRemise"/> est le prix avant cet avantage.</param>
public sealed record RecetteDto(Guid PassageId, string Immatriculation, string? Client, TypePoste Poste, decimal Montant, DateTimeOffset PayeeLe,
    string? Avantage = null, decimal? MontantAvantRemise = null);

public sealed record DepenseDto(Guid Id, string Libelle, decimal Montant, ColonneDepense Colonne, Guid? AchatId = null);

public sealed record AEncaisserDto(Guid PassageId, string Immatriculation, string? Client, string Telephone, decimal Montant, DateTimeOffset? PreteLe);

/// <param name="Resume">Toujours les chiffres réels du jour.</param>
/// <param name="ALaFermeture">Les totaux enregistrés à la fermeture (null si la caisse est ouverte).</param>
/// <param name="EcartDepuisFermeture">Bénéfice réel − bénéfice à la fermeture : paiement tardif ou correction.</param>
/// <param name="ModifieApresFermeture">Un chiffre a changé depuis la fermeture, même si le bénéfice est resté le même
/// (paiement et dépense égaux, voiture changée de poste).</param>
/// <param name="Demandes">Demandes de correction de ce jour : toutes pour l'admin, les siennes pour le comptoir.</param>
public sealed record CaisseJourDto(DateOnly Jour, bool Fermee, DateTimeOffset? FermeeLe, string? FermeePar, ResumeCaisse Resume,
    ResumeCaisse? ALaFermeture, decimal? EcartDepuisFermeture, bool ModifieApresFermeture, List<RecetteDto> Recettes,
    List<DepenseDto> Depenses, List<AEncaisserDto> AEncaisser, bool ModifiableParComptoir, List<DemandeDto> Demandes, decimal TotalRemises);

/// <summary>Lecture de la caisse d'un jour : recettes recalculées depuis l'atelier, dépenses, clôture éventuelle.</summary>
public static class LectureCaisse
{
    /// <param name="auteur">null pour l'admin (toutes les demandes) ; l'id du comptoir pour ne montrer que les siennes.</param>
    public static async Task<CaisseJourDto> LireAsync(AounAutoDbContext db, DateOnly jour, DateTimeOffset maintenant, Guid? auteur,
        CancellationToken ct)
    {
        var demandes = db.DemandesCorrection.AsNoTracking().Where(d => d.Jour == jour);
        if (auteur is { } a)
            demandes = demandes.Where(d => d.DemandeePar == a);
        var demandesDto = await CorrectionsEndpoints.VersDtoAsync(db, await demandes.OrderByDescending(d => d.DemandeeLe).ToListAsync(ct), ct);
        var tva = await db.Reglages.AsNoTracking().Select(r => r.TauxTva).SingleAsync(ct);
        var recettes = await RecettesAsync(db, jour, ct);
        var depenses = await db.Depenses.AsNoTracking().Where(d => d.Jour == jour).OrderBy(d => d.CreeLe).ToListAsync(ct);
        var cloture = await db.CloturesCaisse.AsNoTracking().SingleOrDefaultAsync(c => c.Jour == jour, ct);
        var aEncaisser = await db.Passages.AsNoTracking().Include(p => p.Client).Include(p => p.Vehicule)
            .Where(p => p.Etape == EtapePassage.Prete).OrderBy(p => p.PreteLe).ToListAsync(ct);

        var resume = CalculCaisse.Calculer(recettes.Select(r => (r.Poste, r.Montant)), depenses.Select(d => (d.Colonne, d.Montant)), tva);
        var aLaFermeture = cloture is null ? null : CalculCaisse.Depuis(cloture, tva);
        string? fermeePar = null;
        if (cloture is not null)
            fermeePar = await db.Users.AsNoTracking().Where(u => u.Id == cloture.FermeePar).Select(u => u.NomAffiche).SingleOrDefaultAsync(ct);

        return new CaisseJourDto(jour, cloture is not null, cloture?.FermeeLe, fermeePar, resume, aLaFermeture,
            aLaFermeture is null ? null : resume.Benefice - aLaFermeture.Benefice,
            // Les records se comparent champ par champ : toute colonne ou le nombre de voitures qui bouge est signalé.
            aLaFermeture is not null && aLaFermeture != resume,
            recettes,
            depenses.Select(d => new DepenseDto(d.Id, d.Libelle, d.Montant, d.Colonne, d.AchatId)).ToList(),
            aEncaisser.Select(p => new AEncaisserDto(p.Id, p.Vehicule.Immatriculation, p.Client.Nom, p.Client.Telephone, p.MontantTtc ?? 0m, p.PreteLe)).ToList(),
            ModifiableParComptoir(jour, cloture is not null, maintenant),
            demandesDto,
            // Ce que les offres ont coûté ce jour-là (le bénéfice compte déjà les montants réellement payés).
            recettes.Sum(r => r.MontantAvantRemise is { } avant ? avant - r.Montant : 0m));
    }

    /// <summary>Voitures payées ce jour-là (heure de Tunis).</summary>
    public static async Task<List<RecetteDto>> RecettesAsync(AounAutoDbContext db, DateOnly jour, CancellationToken ct)
    {
        var debut = HeureTunisie.DebutJourUtc(jour);
        var fin = HeureTunisie.DebutJourUtc(jour.AddDays(1));
        return await db.Passages.AsNoTracking()
            .Where(p => p.Etape == EtapePassage.Payee && p.PayeeLe >= debut && p.PayeeLe < fin)
            .OrderBy(p => p.PayeeLe)
            .Select(p => new RecetteDto(p.Id, p.Vehicule.Immatriculation, p.Client.Nom, p.Poste, p.MontantTtc ?? 0m, p.PayeeLe!.Value,
                db.Bons.Where(b => b.Id == p.BonId).Select(b => b.Offre.Nom).FirstOrDefault(), p.MontantAvantRemise))
            .ToListAsync(ct);
    }

    /// <summary>Le comptoir modifie seulement les dépenses du jour, tant que la caisse n'est pas fermée.</summary>
    public static bool ModifiableParComptoir(DateOnly jour, bool fermee, DateTimeOffset maintenant) =>
        jour == HeureTunisie.Jour(maintenant) && !fermee;
}
