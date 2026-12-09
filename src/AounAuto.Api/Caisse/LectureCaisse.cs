using AounAuto.Domain.Atelier;
using AounAuto.Domain.Caisse;
using AounAuto.Domain.Garage;
using AounAuto.Domain.RendezVous;
using AounAuto.Infrastructure.Donnees;
using Microsoft.EntityFrameworkCore;

namespace AounAuto.Api.Caisse;

public sealed record RecetteDto(Guid PassageId, string Immatriculation, string? Client, TypePoste Poste, decimal Montant, DateTimeOffset PayeeLe);

public sealed record DepenseDto(Guid Id, string Libelle, decimal Montant, ColonneDepense Colonne);

public sealed record AEncaisserDto(Guid PassageId, string Immatriculation, string? Client, string Telephone, decimal Montant, DateTimeOffset? PreteLe);

/// <param name="Resume">Toujours les chiffres réels du jour.</param>
/// <param name="ALaFermeture">Les totaux enregistrés à la fermeture (null si la caisse est ouverte).</param>
/// <param name="EcartDepuisFermeture">Bénéfice réel − bénéfice à la fermeture : paiement tardif ou correction.</param>
public sealed record CaisseJourDto(DateOnly Jour, bool Fermee, DateTimeOffset? FermeeLe, string? FermeePar, ResumeCaisse Resume,
    ResumeCaisse? ALaFermeture, decimal? EcartDepuisFermeture, List<RecetteDto> Recettes, List<DepenseDto> Depenses,
    List<AEncaisserDto> AEncaisser, bool ModifiableParComptoir);

/// <summary>Lecture de la caisse d'un jour : recettes recalculées depuis l'atelier, dépenses, clôture éventuelle.</summary>
public static class LectureCaisse
{
    public static async Task<CaisseJourDto> LireAsync(AounAutoDbContext db, DateOnly jour, DateTimeOffset maintenant, CancellationToken ct)
    {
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
            recettes,
            depenses.Select(d => new DepenseDto(d.Id, d.Libelle, d.Montant, d.Colonne)).ToList(),
            aEncaisser.Select(p => new AEncaisserDto(p.Id, p.Vehicule.Immatriculation, p.Client.Nom, p.Client.Telephone, p.MontantTtc ?? 0m, p.PreteLe)).ToList(),
            ModifiableParComptoir(jour, cloture is not null, maintenant));
    }

    /// <summary>Voitures payées ce jour-là (heure de Tunis).</summary>
    public static async Task<List<RecetteDto>> RecettesAsync(AounAutoDbContext db, DateOnly jour, CancellationToken ct)
    {
        var debut = HeureTunisie.DebutJourUtc(jour);
        var fin = HeureTunisie.DebutJourUtc(jour.AddDays(1));
        return await db.Passages.AsNoTracking()
            .Where(p => p.Etape == EtapePassage.Payee && p.PayeeLe >= debut && p.PayeeLe < fin)
            .OrderBy(p => p.PayeeLe)
            .Select(p => new RecetteDto(p.Id, p.Vehicule.Immatriculation, p.Client.Nom, p.Poste, p.MontantTtc ?? 0m, p.PayeeLe!.Value))
            .ToListAsync(ct);
    }

    /// <summary>Le comptoir modifie seulement les dépenses du jour, tant que la caisse n'est pas fermée.</summary>
    public static bool ModifiableParComptoir(DateOnly jour, bool fermee, DateTimeOffset maintenant) =>
        jour == HeureTunisie.Jour(maintenant) && !fermee;
}
